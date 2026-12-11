import { Modal, NavLink, Stack } from "@mantine/core";

import type { ElementType } from "@/features/sets/model/types";

/** Типы для списка «Добавить». Новый тип элемента = добавить запись сюда. */
const ELEMENT_TYPES = {
  flashcard: {
    title: "Флеш-карточка",
    description: "Термин и определение",
  },
  TextInput: {
    title: "Ввод текстового ответа",
    description: "Вопрос и эталоны с правилом сравнения",
  },
  NumberInput: {
    title: "Ввод числа",
    description: "Вопрос, эталонное число и допуск",
  },
} satisfies Record<ElementType, { title: string; description: string }>;

const elementTypes = Object.entries(ELEMENT_TYPES) as [
  ElementType,
  (typeof ELEMENT_TYPES)[ElementType],
][];

interface AddElementModalProps {
  opened: boolean;
  onClose: () => void;
  onChoose: (type: ElementType) => void;
}

/** Модалка выбора типа нового элемента; закрытие - крестиком или клавишей Esc. */
export function AddElementModal({
  opened,
  onClose,
  onChoose,
}: AddElementModalProps) {
  return (
    <Modal opened={opened} onClose={onClose} title="Добавить элемент" centered>
      <Stack gap={4}>
        {elementTypes.map(([type, { title, description }]) => (
          <NavLink
            key={type}
            label={title}
            description={description}
            onClick={() => onChoose(type)}
          />
        ))}
      </Stack>
    </Modal>
  );
}
