import { useEffect, useState } from "react";
import {
  Button,
  Center,
  Group,
  Loader,
  Stack,
  Text,
  Title,
} from "@mantine/core";
import { useIntersection } from "@mantine/hooks";
import { Lightning, Plus } from "@phosphor-icons/react";

import { toErrorView } from "@/shared/api/errors/errorView";
import { ErrorState } from "@/shared/ui/ErrorState";
import { RequireSession } from "@/features/session/ui/RequireSession";
import { useSets } from "@/features/sets/api/useSets";
import { DeleteSetModal } from "@/features/sets/ui/DeleteSetModal";
import { SetCard } from "@/features/sets/ui/SetCard";
import { QuickCardModal } from "@/features/sets/ui/QuickCardModal";
import { SetFormModal } from "@/features/sets/ui/SetFormModal";
import type { SetSummary } from "@/features/sets/model/types";

/** Модалка набора: закрыта, создание или редактирование конкретного набора. */
type SetModalState =
  | { kind: "closed" }
  | { kind: "create" }
  | { kind: "edit"; set: SetSummary };

/** Страница «Мои наборы»: бесконечный список + создание/редактирование/удаление. */
export function SetsPage() {
  return (
    <RequireSession>
      <SetsContent />
    </RequireSession>
  );
}

function SetsContent() {
  const {
    data,
    isPending,
    isError,
    error,
    refetch,
    hasNextPage,
    isFetchingNextPage,
    fetchNextPage,
  } = useSets();

  const [modal, setModal] = useState<SetModalState>({ kind: "closed" });
  const [deleting, setDeleting] = useState<SetSummary | null>(null);
  const [quickOpen, setQuickOpen] = useState(false);

  const { ref: sentinelRef, entry } = useIntersection({ threshold: 0.1 });

  useEffect(() => {
    if (entry?.isIntersecting && hasNextPage && !isFetchingNextPage) {
      void fetchNextPage();
    }
  }, [entry?.isIntersecting, hasNextPage, isFetchingNextPage, fetchNextPage]);

  const items = data?.pages.flatMap((page) => page.items) ?? [];

  // Модалки берут набор из списка по id, а не снимок на момент открытия: после конфликта версии
  // (409 Set.StaleVersion) список обновляется, и повторное действие уходит уже с новой версией.
  const currentSet = (snapshot: SetSummary): SetSummary | null =>
    items.find((set) => set.id === snapshot.id) ?? null;
  const editingSet = modal.kind === "edit" ? currentSet(modal.set) : null;
  const deletingSet = deleting ? currentSet(deleting) : null;

  if (isPending) {
    return (
      <Center h="50vh">
        <Loader />
      </Center>
    );
  }

  if (isError) {
    return (
      <ErrorState
        title="Не удалось загрузить наборы"
        view={toErrorView(error)}
        onRetry={refetch}
      />
    );
  }

  return (
    <Stack gap="md">
      <Group justify="space-between" align="center" wrap="wrap" gap="sm">
        <Title order={2}>Мои наборы</Title>
        <Group gap="xs">
          <Button
            variant="light"
            leftSection={<Lightning size={16} />}
            onClick={() => setQuickOpen(true)}
          >
            Быстрая карточка
          </Button>
          <Button
            leftSection={<Plus size={16} />}
            onClick={() => setModal({ kind: "create" })}
          >
            Создать набор
          </Button>
        </Group>
      </Group>

      {items.length === 0 ? (
        <Center py="xl">
          <Text c="dimmed">Наборов пока нет — создайте первый.</Text>
        </Center>
      ) : (
        <Stack gap="sm">
          {items.map((set) => (
            <SetCard
              key={set.id}
              set={set}
              onRename={(s) => setModal({ kind: "edit", set: s })}
              onDelete={setDeleting}
            />
          ))}
        </Stack>
      )}

      {/* Сентинел догрузки: когда виден и есть следующая страница  fetchNextPage. */}
      <div ref={sentinelRef} style={{ height: 1 }} />

      {isFetchingNextPage && (
        <Center py="sm">
          <Loader size="sm" />
        </Center>
      )}

      {(modal.kind === "create" || editingSet) && (
        <SetFormModal
          set={editingSet}
          onClose={() => setModal({ kind: "closed" })}
        />
      )}
      {quickOpen && <QuickCardModal onClose={() => setQuickOpen(false)} />}
      {deletingSet && (
        <DeleteSetModal set={deletingSet} onClose={() => setDeleting(null)} />
      )}
    </Stack>
  );
}
