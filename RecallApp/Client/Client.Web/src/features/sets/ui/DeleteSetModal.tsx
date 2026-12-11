import { Button, Group, Modal, Stack, Text } from "@mantine/core";

import { useDeleteSet } from "@/features/sets/api/useSetMutations";
import type { SetSummary } from "@/features/sets/model/types";

interface DeleteSetModalProps {
  set: SetSummary;
  onClose: () => void;
}

/**
 * Подтверждение удаления набора. Монтируется только когда открыта.
 * Ошибку удаления показывает глобальный тост (MutationCache) - модалку не закрываем, можно повторить.
 * Удаление сверяет версию набора: набор изменился в другом окне - 409, список обновится, повтор пройдёт.
 */
export function DeleteSetModal({ set, onClose }: DeleteSetModalProps) {
  const del = useDeleteSet();

  return (
    <Modal opened onClose={onClose} title="Удалить набор?" centered>
      <Stack gap="md">
        <Text size="sm">
          Набор «{set.title}» и все его элементы будут удалены. Это действие
          нельзя отменить.
        </Text>
        <Group justify="flex-end">
          <Button variant="default" onClick={onClose}>
            Отмена
          </Button>
          <Button
            color="red"
            loading={del.isPending}
            onClick={() =>
              del.mutate(
                { id: set.id, updatedAt: set.updatedAt },
                { onSuccess: onClose },
              )
            }
          >
            Удалить
          </Button>
        </Group>
      </Stack>
    </Modal>
  );
}
