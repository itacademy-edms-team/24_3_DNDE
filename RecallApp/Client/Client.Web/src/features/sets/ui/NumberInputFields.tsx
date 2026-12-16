import {
  Divider,
  Group,
  SegmentedControl,
  Text,
  Textarea,
  TextInput,
} from "@mantine/core";

import type { ToleranceType } from "@/features/sets/model/types";
import {
  EMPTY_QUESTION_PLACEHOLDER,
  EMPTY_VALUE_PLACEHOLDER,
  NUMBER_INPUT_LIMITS,
  numberInput,
  type NumberInputDraft,
} from "./numberInput";

const TOLERANCE_TYPE_OPTIONS = [
  { label: "Единицы", value: "Absolute" },
  { label: "%", value: "Percent" },
];

/**
 * Поля ввода числа: вопрос / эталонное число / допуск (вид + значение).
 * Числовые поля проверяются до отправки (ошибка под полем); сервер проверяет то же самое.
 */
export function NumberInputFields({
  draft,
  onChange,
  onBlur,
}: {
  draft: NumberInputDraft;
  onChange: (draft: NumberInputDraft) => void;
  onBlur: () => void;
}) {
  const errors = numberInput.fieldErrors(draft);

  return (
    <>
      <Text size="xs" c="dimmed" tt="uppercase" fw={700} mb="xs">
        Вопрос
      </Text>
      <Textarea
        placeholder={EMPTY_QUESTION_PLACEHOLDER}
        value={draft.question}
        onChange={(event) =>
          onChange({ ...draft, question: event.currentTarget.value })
        }
        onBlur={onBlur}
        // +1 к лимиту: лишний символ виден, пока не сотрёшь - иначе maxlength режет молча.
        maxLength={NUMBER_INPUT_LIMITS.questionMaxLength + 1}
        autosize
        minRows={3}
        maxRows={5}
      />

      <Divider my="md" />

      <Text size="xs" c="dimmed" tt="uppercase" fw={700} mb="xs">
        Эталон
      </Text>
      <TextInput
        placeholder={EMPTY_VALUE_PLACEHOLDER}
        inputMode="decimal"
        value={draft.value}
        error={errors.value}
        onChange={(event) =>
          onChange({ ...draft, value: event.currentTarget.value })
        }
        onBlur={onBlur}
      />

      <Divider my="md" />

      <Text size="xs" c="dimmed" tt="uppercase" fw={700} mb="xs">
        Допуск
      </Text>
      <Group gap="xs" wrap="nowrap" align="flex-start">
        <SegmentedControl
          value={draft.toleranceType}
          onChange={(value) =>
            onChange({
              ...draft,
              toleranceType: value as ToleranceType,
            })
          }
          data={TOLERANCE_TYPE_OPTIONS}
          fullWidth
        />
        <TextInput
          aria-label="Значение допуска"
          placeholder="0"
          inputMode="decimal"
          value={draft.toleranceValue}
          error={errors.toleranceValue}
          onChange={(event) =>
            onChange({ ...draft, toleranceValue: event.currentTarget.value })
          }
          onBlur={onBlur}
        />
      </Group>
    </>
  );
}
