import { useEffect, useRef, useState } from "react";
import {
  Button,
  Center,
  Group,
  Loader,
  Stack,
  Text,
  Title,
} from "@mantine/core";
import { useQueryClient } from "@tanstack/react-query";
import {
  closestCenter,
  DndContext,
  type DragEndEvent,
  KeyboardSensor,
  PointerSensor,
  useSensor,
  useSensors,
} from "@dnd-kit/core";
import {
  arrayMove,
  SortableContext,
  sortableKeyboardCoordinates,
  verticalListSortingStrategy,
} from "@dnd-kit/sortable";
import { ArrowLeft, Plus } from "@phosphor-icons/react";
import { Link, useParams } from "react-router";

import { SILENT_MUTATION } from "@/shared/api/errors/mutationMeta";
import { toErrorView } from "@/shared/api/errors/errorView";
import { ELEMENT_STALE_VERSION_CODE } from "@/shared/api/errors/restCodes";
import { notifyError } from "@/shared/api/errors/notifyError";
import { ErrorState } from "@/shared/ui/ErrorState";
import { notifyInfo } from "@/shared/ui/notifyInfo";
import { RequireSession } from "@/features/session/ui/RequireSession";
import { useSet } from "@/features/sets/api/useSet";
import { useElements } from "@/features/sets/api/useElements";
import {
  useCreateElement,
  useDeleteElement,
  useMoveElement,
  useUpdateElement,
} from "@/features/sets/api/useElementMutations";
import { listAllElements } from "@/features/sets/api/elements";
import { elementsKeys } from "@/features/sets/api/elementsKeys";
import {
  ElementCard,
  type EditorCard,
  type SavedEditorCard,
} from "@/features/sets/ui/ElementCard";
import { AddElementModal } from "@/features/sets/ui/AddElementModal";
import { flashcard } from "@/features/sets/ui/flashcard";
import { textInput } from "@/features/sets/ui/textInput";
import { useMediaLinks } from "@/features/media/api/useMediaLinks";
import type {
  CreateElementInput,
  Element,
  ElementType,
} from "@/features/sets/model/types";

/** Время задержки автосохранения после ввода (мс). */
const AUTOSAVE_DELAY = 600;

/** Тост глобального слоя не нужен: баннер конфликта на карточке - единственная реакция редактора. */
const STALE_VERSION_META = { [SILENT_MUTATION]: [ELEMENT_STALE_VERSION_CODE] };

// Dispatch-точки по типу элемента. Новый тип = добавить ветку (switch исчерпывающий, TS заставит).
function toEditorCard(element: Element): EditorCard {
  switch (element.type) {
    case "flashcard":
      return {
        id: element.id,
        isDraft: false,
        type: "flashcard",
        payload: flashcard.toDraft(element.payload, element.images),
        updatedAt: element.updatedAt,
      };
    case "TextInput":
      return {
        id: element.id,
        isDraft: false,
        type: "TextInput",
        payload: textInput.toDraft(element.payload),
        updatedAt: element.updatedAt,
      };
  }
}

/** Содержимое карточки как тело создания: тип + payload своего типа. */
function toCreateInput(card: EditorCard): CreateElementInput {
  switch (card.type) {
    case "flashcard":
      return {
        type: "flashcard",
        payload: flashcard.toApiPayload(card.payload),
      };
    case "TextInput":
      return {
        type: "TextInput",
        payload: textInput.toApiPayload(card.payload),
      };
  }
}

function isComplete(card: EditorCard): boolean {
  switch (card.type) {
    case "flashcard":
      return flashcard.isComplete(card.payload);
    case "TextInput":
      return textInput.isComplete(card.payload);
  }
}

/** Файлы, на которые ссылаются карточки: по ним переподписываются ссылки редактора. */
function cardMediaIds(card: EditorCard): string[] {
  switch (card.type) {
    case "flashcard": {
      const { frontImage, backImage } = card.payload;
      return [frontImage?.mediaId, backImage?.mediaId].filter(
        (mediaId): mediaId is string => Boolean(mediaId),
      );
    }
    case "TextInput":
      return [];
  }
}

/** Конфликт версий: сервер ответил 409 Element.StaleVersion. */
function isStaleVersion(error: unknown): boolean {
  return toErrorView(error).code === ELEMENT_STALE_VERSION_CODE;
}

/** Страница редактора набора. */
export function EditSetPage() {
  const { id } = useParams();
  if (!id) return null;
  return (
    <RequireSession>
      <EditSetContent setId={id} />
    </RequireSession>
  );
}

/** Загружает набор и элементы, отдаёт дальше в EditorBoard (монтируется по key=setId). */
function EditSetContent({ setId }: { setId: string }) {
  const { data: set } = useSet(setId);
  const { data: elements, isPending, error, refetch } = useElements(setId);

  if (isPending) {
    return (
      <Center h="50vh">
        <Loader />
      </Center>
    );
  }

  if (!elements) {
    return (
      <ErrorState
        title="Не удалось загрузить набор"
        view={toErrorView(error)}
        onRetry={refetch}
      />
    );
  }

  return (
    <EditorBoard
      key={setId}
      setId={setId}
      title={set?.title}
      initialElements={elements}
    />
  );
}

/**
 * Редактирование: локальный список карточек - источник истины, автозапись debounce+blur.
 * Каждое сохранение несёт версию сервера (updatedAt): правка поверх чужой отвергается (409),
 * и карточка ждёт выбора - версия сервера или перезапись.
 */
function EditorBoard({
  setId,
  title,
  initialElements,
}: {
  setId: string;
  title: string | undefined;
  initialElements: Element[];
}) {
  const queryClient = useQueryClient();
  const [cards, setCards] = useState<EditorCard[]>(() =>
    initialElements.map(toEditorCard),
  );
  const [addOpened, setAddOpened] = useState(false);
  // Способ разрешения конфликта по карточке: пока идёт, кнопки баннера заблокированы.
  const [resolving, setResolving] = useState<
    Record<string, "taking" | "overwriting">
  >({});

  const create = useCreateElement(setId);
  // Конфликт версий редактор показывает баннером на карточке - глобальный тост для него заглушен.
  const update = useUpdateElement(setId, { meta: STALE_VERSION_META });
  const remove = useDeleteElement(setId, { meta: STALE_VERSION_META });
  const move = useMoveElement(setId);

  // Один батч-запрос на все картинки набора: ссылки живут 15 минут и продлеваются фоном.
  useMediaLinks(cards.flatMap(cardMediaIds));

  const saveTimers = useRef(new Map<string, number>());
  // Последнее содержимое, отправленное на сервер по элементу. То же самое повторно не шлём:
  // иначе каждый blur поля карточки даёт новый запрос, а с ним - повторный тост об ошибке.
  const lastSent = useRef(new Map<string, string>());
  const creatingDrafts = useRef(new Set<string>());
  const draftCounter = useRef(0);

  const sensors = useSensors(
    // distance 8: drag стартует после сдвига на 8px - клики/скролл не перехватываются.
    useSensor(PointerSensor, { activationConstraint: { distance: 8 } }),
    useSensor(KeyboardSensor, {
      coordinateGetter: sortableKeyboardCoordinates,
    }),
  );

  const setResolvingFor = (
    id: string,
    kind: "taking" | "overwriting" | null,
  ) => {
    setResolving((prev) => {
      if (kind !== null) return { ...prev, [id]: kind };
      if (!(id in prev)) return prev;
      const next = { ...prev };
      delete next[id];
      return next;
    });
  };

  // Загруженные элементы уже лежат на сервере в таком виде - считать их отправленными.
  useEffect(() => {
    for (const element of initialElements) {
      lastSent.current.set(
        element.id,
        JSON.stringify(toCreateInput(toEditorCard(element)).payload),
      );
    }
    // Массив приходит один раз: доска смонтирована по key=setId.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // Не даём отложенным сохранениям выстрелить после размонтирования (иначе onError сработает на мёртвом компоненте).
  useEffect(() => {
    const timers = saveTimers.current;
    return () => {
      for (const timer of timers.values()) clearTimeout(timer);
    };
  }, []);

  // Ошибки мутации показывает глобальный слой (тост из MutationCache), кроме конфликта версий:
  // на него карточка отвечает баннером, поэтому для этого кода тост заглушен.
  const saveCard = (card: EditorCard) => {
    if (card.isDraft || card.conflicted) return;

    const input = toCreateInput(card);
    const key = JSON.stringify(input.payload);
    if (lastSent.current.get(card.id) === key) return;
    lastSent.current.set(card.id, key);

    update.mutate(
      { elementId: card.id, input: { ...input, updatedAt: card.updatedAt } },
      {
        onSuccess: (element) => {
          // Новая версия сервера: следующее сохранение сверяется уже с ней.
          setCards((prev) =>
            prev.map((c) =>
              !c.isDraft && c.id === element.id
                ? { ...c, updatedAt: element.updatedAt }
                : c,
            ),
          );
        },
        onError: (error) => {
          if (isStaleVersion(error)) {
            setCards((prev) =>
              prev.map((c) =>
                !c.isDraft && c.id === card.id ? { ...c, conflicted: true } : c,
              ),
            );
            return;
          }
          // Повторяемая ошибка (сеть, 5xx): следующая попытка после blur должна пройти.
          if (toErrorView(error).retryable) lastSent.current.delete(card.id);
        },
      },
    );
  };

  const scheduleSave = (card: EditorCard) => {
    if (card.isDraft || card.conflicted) return;
    const existing = saveTimers.current.get(card.id);
    if (existing) clearTimeout(existing);
    saveTimers.current.set(
      card.id,
      window.setTimeout(() => {
        saveTimers.current.delete(card.id);
        saveCard(card);
      }, AUTOSAVE_DELAY),
    );
  };

  const flushSave = (id: string) => {
    const existing = saveTimers.current.get(id);
    if (existing) {
      clearTimeout(existing);
      saveTimers.current.delete(id);
    }
    const card = cards.find((c) => c.id === id);
    if (card) saveCard(card);
  };

  /** «Взять версию сервера»: карточка заменяется тем, что лежит на сервере сейчас. */
  const takeServerVersion = async (id: string) => {
    setResolvingFor(id, "taking");
    try {
      // Отдельного маршрута у элемента нет: берём список набора - тот же запрос, что загрузил редактор.
      const elements = await queryClient.fetchQuery({
        queryKey: elementsKeys.list(setId),
        queryFn: ({ signal }) => listAllElements(setId, signal),
        staleTime: 0,
      });
      const element = elements.find((candidate) => candidate.id === id);

      if (!element) notifyInfo("Элемент удалён в другом окне.");
      else {
        lastSent.current.set(
          id,
          JSON.stringify(toCreateInput(toEditorCard(element)).payload),
        );
      }
      setCards((prev) =>
        element
          ? prev.map((c) => (c.id === id ? toEditorCard(element) : c))
          : prev.filter((c) => c.id !== id),
      );
    } catch (error) {
      notifyError(error);
    } finally {
      setResolvingFor(id, null);
    }
  };

  /** «Перезаписать»: локальный текст уходит без версии - сервер не сверяет и записывает его. */
  const overwrite = (card: SavedEditorCard) => {
    const input = toCreateInput(card);
    setResolvingFor(card.id, "overwriting");
    update.mutate(
      { elementId: card.id, input },
      {
        onSuccess: (element) => {
          lastSent.current.set(card.id, JSON.stringify(input.payload));
          setCards((prev) =>
            prev.map((c) =>
              !c.isDraft && c.id === element.id
                ? { ...c, updatedAt: element.updatedAt, conflicted: false }
                : c,
            ),
          );
        },
        // Другая ошибка (сеть): конфликт остаётся, тост покажет глобальный слой, можно повторить.
        onSettled: () => setResolvingFor(card.id, null),
      },
    );
  };

  // Локальный черновик есть только у флеш-карточки: она уходит на сервер, когда оба поля заполнены.
  // Ввод текстового ответа создаётся на сервере заглушкой сразу (пустые вопрос и эталон допустимы).
  const maybeCreate = (card: EditorCard) => {
    if (creatingDrafts.current.has(card.id)) return;
    if (!isComplete(card)) return;

    creatingDrafts.current.add(card.id);
    create.mutate(toCreateInput(card), {
      onSuccess: (element) => {
        creatingDrafts.current.delete(card.id);
        lastSent.current.set(
          element.id,
          JSON.stringify(toCreateInput(toEditorCard(element)).payload),
        );
        setCards((prev) =>
          prev.map((c) => (c.id === card.id ? toEditorCard(element) : c)),
        );
      },
      // Тост покажет глобальный слой; здесь только снимаем блокировку повторной отправки.
      onError: () => creatingDrafts.current.delete(card.id),
    });
  };

  const changeCard = (updated: EditorCard) => {
    setCards((prev) => prev.map((c) => (c.id === updated.id ? updated : c)));
    if (updated.isDraft) maybeCreate(updated);
    else scheduleSave(updated);
  };

  const addCard = (type: ElementType) => {
    if (type === "TextInput") {
      create.mutate(
        { type, payload: textInput.stubPayload() },
        {
          onSuccess: (element) => {
            lastSent.current.set(
              element.id,
              JSON.stringify(toCreateInput(toEditorCard(element)).payload),
            );
            setCards((prev) => [...prev, toEditorCard(element)]);
          },
        },
      );
      return;
    }

    const localId = `local-${draftCounter.current++}`;
    setCards((prev) => [
      ...prev,
      {
        id: localId,
        isDraft: true,
        type: "flashcard",
        payload: flashcard.defaultDraft(),
      },
    ]);
  };

  const removeCard = (id: string) => {
    const timer = saveTimers.current.get(id);
    if (timer) {
      clearTimeout(timer);
      saveTimers.current.delete(id);
    }
    lastSent.current.delete(id);

    const index = cards.findIndex((c) => c.id === id);
    const card = cards[index];
    setCards((prev) => prev.filter((c) => c.id !== id));
    if (!card || card.isDraft) return;

    remove.mutate(
      { elementId: id, updatedAt: card.updatedAt },
      {
        // Другое окно изменило элемент: удаление отменяется, карточка возвращается на место с конфликтом.
        onError: (error) => {
          if (!isStaleVersion(error)) return;
          lastSent.current.set(id, JSON.stringify(toCreateInput(card).payload));
          setCards((prev) => {
            if (prev.some((c) => c.id === id)) return prev;
            const next = [...prev];
            next.splice(Math.min(index, next.length), 0, {
              ...card,
              conflicted: true,
            });
            return next;
          });
        },
      },
    );
  };

  const persistOrder = (next: EditorCard[], movedId: string) => {
    setCards(next);

    const moved = next.find((card) => card.id === movedId);
    // Черновик живёт только на клиенте: переставлять на сервере нечего.
    if (!moved || moved.isDraft) return;

    const index = next.findIndex((card) => card.id === movedId);
    const previousId = neighbourId(next, index, -1);
    const nextId = neighbourId(next, index, 1);
    // Единственный элемент в наборе: соседей нет, менять нечего.
    if (!previousId && !nextId) return;

    move.mutate({ elementId: movedId, previousId, nextId });
  };

  // Ближайший сохранённый сосед в направлении dir: черновики пропускаются.
  const neighbourId = (
    list: EditorCard[],
    index: number,
    dir: -1 | 1,
  ): string | null => {
    for (let i = index + dir; i >= 0 && i < list.length; i += dir) {
      if (!list[i].isDraft) return list[i].id;
    }
    return null;
  };

  const moveCard = (id: string, dir: -1 | 1) => {
    const idx = cards.findIndex((c) => c.id === id);
    const target = idx + dir;
    if (idx < 0 || target < 0 || target >= cards.length) return;
    persistOrder(arrayMove(cards, idx, target), id);
  };

  // DnD: commit нового порядка по факту drop (active -> позиция over).
  const handleDragEnd = (event: DragEndEvent) => {
    const { active, over } = event;
    if (!over || active.id === over.id) return;
    const oldIndex = cards.findIndex((c) => c.id === active.id);
    const newIndex = cards.findIndex((c) => c.id === over.id);
    if (oldIndex < 0 || newIndex < 0) return;
    persistOrder(arrayMove(cards, oldIndex, newIndex), String(active.id));
  };

  return (
    <Stack gap="md">
      <Group justify="space-between" align="center">
        <Title order={2}>{title ?? "Набор"}</Title>
        <Group gap="xs" align="center">
          {move.isPending && <Loader size="xs" />}
          <Button
            variant="default"
            component={Link}
            to="/sets"
            leftSection={<ArrowLeft size={16} />}
          >
            Назад
          </Button>
        </Group>
      </Group>

      {cards.length === 0 ? (
        <Center py="xl">
          <Stack gap="xs" align="center">
            <Text c="dimmed">Набор пуст.</Text>
            <Text c="dimmed" size="sm">
              Добавьте первый элемент.
            </Text>
          </Stack>
        </Center>
      ) : (
        <DndContext
          sensors={sensors}
          collisionDetection={closestCenter}
          onDragEnd={handleDragEnd}
        >
          <div
            style={
              move.isPending
                ? { pointerEvents: "none", opacity: 0.6 }
                : undefined
            }
          >
            <SortableContext
              items={cards.map((c) => c.id)}
              strategy={verticalListSortingStrategy}
            >
              {cards.map((card, index) => (
                <ElementCard
                  key={card.id}
                  card={card}
                  index={index}
                  total={cards.length}
                  onCardChange={changeCard}
                  onBlur={() => flushSave(card.id)}
                  onDelete={() => removeCard(card.id)}
                  onMoveUp={() => moveCard(card.id, -1)}
                  onMoveDown={() => moveCard(card.id, 1)}
                  conflict={
                    !card.isDraft && card.conflicted === true
                      ? {
                          resolving: resolving[card.id] ?? null,
                          onTakeServer: () => void takeServerVersion(card.id),
                          onOverwrite: () => {
                            if (!card.isDraft) overwrite(card);
                          },
                        }
                      : undefined
                  }
                />
              ))}
            </SortableContext>
          </div>
        </DndContext>
      )}

      <Button
        variant="light"
        leftSection={<Plus size={16} />}
        loading={create.isPending}
        onClick={() => setAddOpened(true)}
      >
        Добавить
      </Button>

      <AddElementModal
        opened={addOpened}
        onClose={() => setAddOpened(false)}
        onChoose={(type) => {
          setAddOpened(false);
          addCard(type);
        }}
      />
    </Stack>
  );
}
