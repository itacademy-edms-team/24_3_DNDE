import { hasFieldErrors, type ErrorView } from "@/shared/api/errors/errorView";
import { ELEMENT_ANSWER_INVALID_CODE } from "@/shared/api/errors/restCodes";
import type { ElementVerdict } from "@/features/sets/model/types";

/** Тексты карточки: кнопки и подсказки полей. */
export const ANSWER_CHECK_TEXTS = {
  check: "Проверить",
  again: "Проверить ещё раз",
  textPlaceholder: "Ваш ответ",
  numberPlaceholder: "Введите число",
} as const;

/** Подписи и фоллбек вердикта: один источник для показа и тестов. */
export const ANSWER_VERDICT_TEXTS = {
  referenceLabel: "Эталон",
  deviationLabel: "Отклонение",
  noReference: "Эталон не задан. Заполните элемент в редакторе.",
} as const;

export type VerdictTone = "passed" | "rejected" | "neutral";

/** Представление вердикта для показа: исход и строки пояснения с подписями. */
export interface VerdictView {
  tone: VerdictTone;
  /** Заголовок исхода; `null` — исход не показывается, потому что сравнивать не с чем. */
  title: string | null;
  details: string[];
}

/**
 * Переводит вердикт сервера в представление для показа.
 * `Rejected` — «Неверно», остальное — «Верно»; разница `Accepted` / `Exact` пока не показывается.
 * Эталона нет (заглушка) — нейтральное пояснение вместо исхода.
 */
export function toVerdictView(verdict: ElementVerdict): VerdictView {
  if (verdict.reference === null) {
    return { tone: "neutral", title: null, details: [ANSWER_VERDICT_TEXTS.noReference] };
  }

  const details = [`${ANSWER_VERDICT_TEXTS.referenceLabel}: ${verdict.reference}`];
  if (verdict.deviation !== null) {
    details.push(`${ANSWER_VERDICT_TEXTS.deviationLabel}: ${verdict.deviation}`);
  }

  const rejected = verdict.match === "Rejected";
  return {
    tone: rejected ? "rejected" : "passed",
    title: rejected ? "Неверно" : "Верно",
    details,
  };
}

/**
 * Ошибку показывает карточка у поля, а не глобальный тост: сервер не принял сам ответ
 * (`Element.AnswerInvalid`) или вернул ошибки полей.
 */
export function isAnswerInvalid(view: ErrorView): boolean {
  return view.code === ELEMENT_ANSWER_INVALID_CODE || hasFieldErrors(view);
}
