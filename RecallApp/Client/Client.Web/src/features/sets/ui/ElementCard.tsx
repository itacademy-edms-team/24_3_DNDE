import {
  ActionIcon,
  Box,
  Button,
  Card,
  Group,
  Menu,
  Text,
} from "@mantine/core";
import { useSortable } from "@dnd-kit/sortable";
import {
  ArrowDownIcon,
  ArrowUpIcon,
  DotsSixVerticalIcon,
  GearSixIcon,
  TrashIcon,
} from "@phosphor-icons/react";

import { FlashcardFields } from "./FlashcardFields";
import { NumberInputFields } from "./NumberInputFields";
import { TextInputFields } from "./TextInputFields";
import type { FlashcardDraft } from "./flashcard";
import type { NumberInputDraft } from "./numberInput";
import type { TextInputDraft } from "./textInput";

/**
 * Состояние элемента, который уже есть на сервере.
 * `updatedAt` - версия сервера: уходит с каждым изменением и удалением, чтобы сервер отверг
 * правку поверх чужой (409 Element.StaleVersion).
 */
interface SavedCardState {
  updatedAt: string;
  /**
   * Сервер ответил 409 StaleVersion: автосохранение остановлено, текст остаётся локальным,
   * пока пользователь не выберет версию сервера или перезапись.
   */
  conflicted?: boolean;
}

/**
 * Карточка в редакторе - размеченное объединение по `type`. Каждая карточка уже есть на сервере:
 * элемент любого типа создаётся заглушкой и дальше правится автосохранением.
 * Новый тип = добавить вариант сюда + ветку в dispatch ниже + модуль полей типа.
 */
export type EditorCard =
  | ({
      id: string;
      type: "flashcard";
      payload: FlashcardDraft;
    } & SavedCardState)
  | ({
      id: string;
      type: "TextInput";
      payload: TextInputDraft;
    } & SavedCardState)
  | ({
      id: string;
      type: "NumberInput";
      payload: NumberInputDraft;
    } & SavedCardState);

/** Действия по конфликту версий; обе кнопки блокируются, пока одна из них выполняется. */
export interface ElementConflictActions {
  resolving: "taking" | "overwriting" | null;
  /** Заменить локальный текст версией сервера. */
  onTakeServer: () => void;
  /** Записать локальный текст поверх версии сервера (без проверки версии). */
  onOverwrite: () => void;
}

interface ElementCardProps {
  card: EditorCard;
  index: number;
  total: number;
  /** Замена карточки целиком: поля конкретного типа собирают новый payload. */
  onCardChange: (card: EditorCard) => void;
  onBlur: () => void;
  onDelete: () => void;
  onMoveUp: () => void;
  onMoveDown: () => void;
  /** Передаётся только для карточки с конфликтом версий: показывает баннер выбора. */
  conflict?: ElementConflictActions;
}

/**
 * Оболочка карточки: общая «рама» (ручка DnD + меню действий) + поля конкретного типа.
 * Перестановка - через @dnd-kit/sortable (Pointer/Keyboard-сенсоры), работает мышью и пальцем.
 */
export function ElementCard({
  card,
  index,
  total,
  onCardChange,
  onBlur,
  onDelete,
  onMoveUp,
  onMoveDown,
  conflict,
}: ElementCardProps) {
  const {
    attributes,
    listeners,
    setNodeRef,
    transform,
    transition,
    isDragging,
  } = useSortable({ id: card.id });

  const canUp = index > 0;
  const canDown = index < total - 1;

  return (
    <Card
      ref={setNodeRef}
      withBorder
      radius="md"
      padding="md"
      style={{
        transform: transform
          ? `translate3d(${transform.x}px, ${transform.y}px, 0)`
          : undefined,
        transition,
        opacity: isDragging ? 0.6 : undefined,
        position: "relative",
        zIndex: isDragging ? 1 : undefined,
      }}
    >
      <Group justify="space-between" align="center" mb="xs">
        <Box
          {...attributes}
          {...listeners}
          title="Перетащите, чтобы изменить порядок"
          c="dimmed"
          style={{
            cursor: "grab",
            display: "flex",
            padding: 4,
            // Без touch-action браузер перехватывает жест под скролл - DnD на таче не стартует.
            touchAction: "none",
          }}
        >
          <DotsSixVerticalIcon size={20} />
        </Box>

        <Menu shadow="md" position="bottom-end" width={200}>
          <Menu.Target>
            <ActionIcon
              variant="subtle"
              color="gray"
              aria-label="Действия с элементом"
            >
              <GearSixIcon size={20} />
            </ActionIcon>
          </Menu.Target>
          <Menu.Dropdown>
            <Menu.Item
              leftSection={<ArrowUpIcon size={16} />}
              disabled={!canUp}
              onClick={onMoveUp}
            >
              Вверх
            </Menu.Item>
            <Menu.Item
              leftSection={<ArrowDownIcon size={16} />}
              disabled={!canDown}
              onClick={onMoveDown}
            >
              Вниз
            </Menu.Item>
            <Menu.Item
              leftSection={<TrashIcon size={16} />}
              color="red"
              onClick={onDelete}
            >
              Удалить
            </Menu.Item>
          </Menu.Dropdown>
        </Menu>
      </Group>

      {conflict && (
        <Card withBorder color="yellow" padding="sm" mb="sm">
          <Text fw={500} size="sm">
            Изменён в другом окне
          </Text>
          <Text c="dimmed" size="sm" mt={4}>
            На сервере другая версия. Содержимое доступно до перезагрузки
            страницы - выберите, какую версию оставить.
          </Text>
          <Group gap="xs" mt="sm">
            <Button
              variant="default"
              size="compact-sm"
              loading={conflict.resolving === "taking"}
              disabled={conflict.resolving !== null}
              onClick={conflict.onTakeServer}
            >
              Взять версию сервера
            </Button>
            <Button
              size="compact-sm"
              loading={conflict.resolving === "overwriting"}
              disabled={conflict.resolving !== null}
              onClick={conflict.onOverwrite}
            >
              Перезаписать
            </Button>
          </Group>
        </Card>
      )}

      {card.type === "flashcard" ? (
        <FlashcardFields
          draft={card.payload}
          onChange={(draft) => onCardChange({ ...card, payload: draft })}
          onBlur={onBlur}
        />
      ) : card.type === "TextInput" ? (
        <TextInputFields
          draft={card.payload}
          onChange={(draft) => onCardChange({ ...card, payload: draft })}
          onBlur={onBlur}
        />
      ) : (
        <NumberInputFields
          draft={card.payload}
          onChange={(draft) => onCardChange({ ...card, payload: draft })}
          onBlur={onBlur}
        />
      )}
    </Card>
  );
}
