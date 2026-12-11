import {
  ActionIcon,
  Button,
  Divider,
  Group,
  SegmentedControl,
  Stack,
  Text,
  Textarea,
  TextInput,
} from "@mantine/core";
import { PlusIcon, XIcon } from "@phosphor-icons/react";

import type { TextInputMatchingRule } from "@/features/sets/model/types";
import {
  EMPTY_ANSWER_PLACEHOLDER,
  EMPTY_QUESTION_PLACEHOLDER,
  TEXT_INPUT_LIMITS,
  type TextInputDraft,
} from "./textInput";

const MATCHING_RULE_OPTIONS = [
  { label: "Регистр не важен", value: "ignoreCase" },
  { label: "Точно", value: "exact" },
];

/** Поля ввода ответа: вопрос / эталоны (от 1 до 9) / переключатель правила сверки. */
export function TextInputFields({
  draft,
  onChange,
  onBlur,
}: {
  draft: TextInputDraft;
  onChange: (draft: TextInputDraft) => void;
  onBlur: () => void;
}) {
  const canRemove = draft.acceptedAnswers.length > TEXT_INPUT_LIMITS.minAnswers;
  const canAdd = draft.acceptedAnswers.length < TEXT_INPUT_LIMITS.maxAnswers;

  const setAnswer = (index: number, value: string) =>
    onChange({
      ...draft,
      acceptedAnswers: draft.acceptedAnswers.map((answer, i) =>
        i === index ? value : answer,
      ),
    });

  const addAnswer = () =>
    onChange({ ...draft, acceptedAnswers: [...draft.acceptedAnswers, ""] });

  const removeAnswer = (index: number) =>
    onChange({
      ...draft,
      acceptedAnswers: draft.acceptedAnswers.filter((_, i) => i !== index),
    });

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
        maxLength={TEXT_INPUT_LIMITS.questionMaxLength + 1}
        autosize
        minRows={3}
        maxRows={5}
      />

      <Divider my="md" />

      <Text size="xs" c="dimmed" tt="uppercase" fw={700} mb="xs">
        Эталоны
      </Text>
      <Stack gap="xs">
        {draft.acceptedAnswers.map((answer, index) => (
          <Group key={index} gap="xs" wrap="nowrap">
            <TextInput
              placeholder={EMPTY_ANSWER_PLACEHOLDER}
              value={answer}
              onChange={(event) => setAnswer(index, event.currentTarget.value)}
              onBlur={onBlur}
              maxLength={TEXT_INPUT_LIMITS.answerMaxLength + 1}
              style={{ flex: 1 }}
            />
            <ActionIcon
              variant="subtle"
              color="gray"
              aria-label="Удалить эталон"
              disabled={!canRemove}
              onClick={() => removeAnswer(index)}
            >
              <XIcon size={16} />
            </ActionIcon>
          </Group>
        ))}
      </Stack>
      <Button
        variant="subtle"
        size="xs"
        leftSection={<PlusIcon size={14} />}
        disabled={!canAdd}
        onClick={addAnswer}
        mt="xs"
      >
        Добавить эталон
      </Button>

      <Divider my="md" />

      <SegmentedControl
        value={draft.matchingRule}
        onChange={(value) =>
          onChange({
            ...draft,
            matchingRule: value as TextInputMatchingRule,
          })
        }
        data={MATCHING_RULE_OPTIONS}
        fullWidth
      />
    </>
  );
}
