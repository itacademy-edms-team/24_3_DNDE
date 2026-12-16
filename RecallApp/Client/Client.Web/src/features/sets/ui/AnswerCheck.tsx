import { useState } from "react";
import { Button, Divider, Stack, Text, TextInput } from "@mantine/core";
import { useMutation } from "@tanstack/react-query";

import { toErrorView } from "@/shared/api/errors/errorView";
import { SILENT_MUTATION } from "@/shared/api/errors/mutationMeta";
import { ELEMENT_ANSWER_INVALID_CODE } from "@/shared/api/errors/restCodes";
import type { ElementVerdict } from "@/features/sets/model/types";

import {
  ANSWER_CHECK_TEXTS,
  isAnswerInvalid,
  toVerdictView,
} from "./answerVerdict";

/** Вид поля ответа: задаёт подсказку и клавиатуру на телефоне. */
export type AnswerKind = "text" | "number";

/** Ошибка ответа показывается у поля, поэтому глобальный тост для неё заглушён. */
const SILENT_META = { [SILENT_MUTATION]: [ELEMENT_ANSWER_INVALID_CODE] };

export interface AnswerCheckProps {
  /** Вопрос: показывается целиком, без лимита высоты. */
  question: string;
  kind: AnswerKind;
  /** Проверяет ответ и возвращает вердикт; куда уходит запрос, решает вызывающий код. */
  onCheck: (answer: string) => Promise<ElementVerdict>;
}

/**
 * Проверяемый элемент: вопрос, поле ответа и «Проверить»; после ответа — вердикт.
 *
 * Один и тот же компонент работает в предпросмотре и в прохождении: навигацию и способ
 * проверки задаёт вызывающий код. Эталон не показывается, пока ответ не отправлен.
 */
export function AnswerCheck({ question, kind, onCheck }: AnswerCheckProps) {
  const [answer, setAnswer] = useState("");
  // После «Проверить ещё раз» поле получает фокус: пользователь собрался вводить заново.
  const [refocus, setRefocus] = useState(false);

  const check = useMutation({
    mutationFn: ({ value }: { value: string }) => onCheck(value),
    meta: SILENT_META,
  });

  const errorView = check.error ? toErrorView(check.error) : null;
  const answerError =
    errorView !== null && isAnswerInvalid(errorView) ? errorView.message : null;
  const canCheck = answer.trim() !== "" && !check.isPending;

  const submit = () => {
    if (canCheck) check.mutate({ value: answer });
  };

  const again = () => {
    check.reset();
    setAnswer("");
    setRefocus(true);
  };

  return (
    <Stack gap="md">
      <Text
        fw={600}
        size="lg"
        ta="center"
        style={{ whiteSpace: "pre-wrap", wordBreak: "break-word" }}
      >
        {question}
      </Text>
      <Divider />

      {check.data ? (
        <>
          <AnswerVerdictPanel verdict={check.data} />
          <Button
            variant="subtle"
            size="compact-sm"
            style={{ alignSelf: "flex-start" }}
            onClick={again}
          >
            {ANSWER_CHECK_TEXTS.again}
          </Button>
        </>
      ) : (
        <>
          <TextInput
            autoFocus={refocus}
            aria-label="Ответ"
            placeholder={
              kind === "number"
                ? ANSWER_CHECK_TEXTS.numberPlaceholder
                : ANSWER_CHECK_TEXTS.textPlaceholder
            }
            inputMode={kind === "number" ? "decimal" : undefined}
            // На телефоне Enter на клавиатуре подписан «Готово» и отправляет ответ.
            enterKeyHint="done"
            value={answer}
            error={answerError}
            onChange={(event) => setAnswer(event.currentTarget.value)}
            onKeyDown={(event) => {
              if (event.key !== "Enter") return;
              event.preventDefault();
              submit();
            }}
          />
          <Button onClick={submit} disabled={!canCheck} loading={check.isPending}>
            {ANSWER_CHECK_TEXTS.check}
          </Button>
        </>
      )}
    </Stack>
  );
}

/** Вердикт после ответа: исход, эталон и отклонение. Появление результата слышат скринридеры. */
function AnswerVerdictPanel({ verdict }: { verdict: ElementVerdict }) {
  const view = toVerdictView(verdict);

  return (
    <Stack gap={4} role="status">
      {view.title !== null && (
        <Text fw={600} c={view.tone === "passed" ? "teal" : "red"}>
          {view.title}
        </Text>
      )}
      {view.details.map((line) => (
        <Text
          key={line}
          size="sm"
          c={view.tone === "neutral" ? "dimmed" : undefined}
        >
          {line}
        </Text>
      ))}
    </Stack>
  );
}
