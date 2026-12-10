import type {
  NumberInputPayload,
  NumberInputPayloadInput,
  ToleranceType,
} from "@/features/sets/model/types";

import { EMPTY_QUESTION_PLACEHOLDER, NO_QUESTION_TEXT } from "./textInput";

// Вопрос общий для текстового и числового ввода: заполнитель и фоллбек - те же, что у textInput.
export { EMPTY_QUESTION_PLACEHOLDER, NO_QUESTION_TEXT };

/**
 * Лимиты числа - зеркало ElementConstraints (домен Sets): до 9 цифр целой части,
 * до 4 знаков после запятой; сервер проверяет то же самое.
 */
export const NUMBER_INPUT_LIMITS = {
  questionMaxLength: 999,
  integerDigitsMax: 9,
  fractionDigitsMax: 4,
  percentMax: 100,
} as const;

/** Заполнитель эталона в редакторе: в элементе хранится null, в поле - этот текст. */
export const EMPTY_VALUE_PLACEHOLDER = "Новый эталон";

/** Фоллбек эталона в предпросмотре. */
export const NO_VALUE_TEXT = "Эталон не задан";

export const VALUE_INVALID_MESSAGE =
  "Введите число: до 9 цифр до запятой и до 4 после.";
export const TOLERANCE_INVALID_MESSAGE =
  "Допуск - неотрицательное число, до 100 для процентов.";

/** Черновик ввода числа в редакторе: числа хранятся строками, как их ввёл автор. */
export interface NumberInputDraft {
  question: string;
  value: string;
  toleranceType: ToleranceType;
  toleranceValue: string;
}

function countDigits(text: string): { integer: number; fraction: number } {
  const [integerPart = "", fractionPart = ""] = text.split(".");
  const integer = integerPart.replace(/^[+-]?0*/, "").length;
  return { integer: Math.max(integer, 1), fraction: fractionPart.length };
}

/**
 * Разбирает числовую строку: пустая строка - `null` (значения нет, заглушка);
 * запятая и точка равнозначны, ведущий "+" допустим.
 * `undefined` - не число или число за пределами лимитов; `max` - верхняя граница включительно.
 */
export function parseNumber(
  raw: string,
  max: number = Number.POSITIVE_INFINITY,
): number | null | undefined {
  const text = raw.trim().replace(",", ".");
  if (text === "") return null;
  if (!/^[+-]?(?:\d+\.?\d*|\.\d+)$/.test(text)) return undefined;

  const digits = countDigits(text);
  if (
    digits.integer > NUMBER_INPUT_LIMITS.integerDigitsMax ||
    digits.fraction > NUMBER_INPUT_LIMITS.fractionDigitsMax
  )
    return undefined;

  const value = Number(text);
  if (!Number.isFinite(value) || Math.abs(value) > max) return undefined;
  return value;
}

/** Число для показа: запятая как разделитель, без лишних нулей. */
function formatNumber(value: number): string {
  return value.toLocaleString("ru-RU", {
    useGrouping: false,
    maximumFractionDigits: NUMBER_INPUT_LIMITS.fractionDigitsMax,
  });
}

/**
 * Всё специфичное для ввода числа: заглушка, преобразования в/из payload,
 * разбор строк полей, тексты для показа.
 * Тот же набор экспортов, что у flashcard и textInput: новый тип элемента получает свой модуль.
 */
export const numberInput = {
  /** Тело заглушки для немедленного создания элемента на сервере: эталона нет, допуск 0. */
  stubPayload(): NumberInputPayloadInput {
    return {
      question: "",
      value: null,
      tolerance: { type: "Absolute", value: 0 },
    };
  },

  toDraft(payload: NumberInputPayload): NumberInputDraft {
    return {
      question: payload.question,
      value: payload.value === null ? "" : String(payload.value),
      toleranceType: payload.tolerance.type,
      toleranceValue: String(payload.tolerance.value),
    };
  },

  /**
   * Тело для сохранения или `null`, пока в числовых полях не число:
   * сохранение пропускается, поле показывает ошибку.
   */
  toApiPayload(draft: NumberInputDraft): NumberInputPayloadInput | null {
    const value = parseNumber(draft.value);
    const toleranceValue = parseNumber(
      draft.toleranceValue,
      draft.toleranceType === "Percent"
        ? NUMBER_INPUT_LIMITS.percentMax
        : Number.POSITIVE_INFINITY,
    );
    if (
      value === undefined ||
      toleranceValue === undefined ||
      (toleranceValue !== null && toleranceValue < 0)
    )
      return null;

    return {
      question: draft.question,
      value,
      tolerance: { type: draft.toleranceType, value: toleranceValue ?? 0 },
    };
  },

  /** Ошибки числовых полей: пустой объект, когда всё разобралось. */
  fieldErrors(draft: NumberInputDraft): {
    value?: string;
    toleranceValue?: string;
  } {
    const errors: { value?: string; toleranceValue?: string } = {};
    if (parseNumber(draft.value) === undefined)
      errors.value = VALUE_INVALID_MESSAGE;

    const tolerance = parseNumber(
      draft.toleranceValue,
      draft.toleranceType === "Percent"
        ? NUMBER_INPUT_LIMITS.percentMax
        : Number.POSITIVE_INFINITY,
    );
    if (tolerance === undefined || (tolerance !== null && tolerance < 0))
      errors.toleranceValue = TOLERANCE_INVALID_MESSAGE;

    return errors;
  },

  /** Текст вопроса для показа: пустой вопрос заменяется фоллбеком. */
  faceText(question: string): string {
    return question.trim() !== "" ? question : NO_QUESTION_TEXT;
  },

  /**
   * Оборот для показа: «эталон ± допуск» («3,14 ± 0,02», «200 ± 1 %»).
   * Эталона нет (заглушка) - «Эталон не задан».
   */
  disclosureText(payload: NumberInputPayload): string {
    if (payload.value === null) return NO_VALUE_TEXT;

    const suffix = payload.tolerance.type === "Percent" ? " %" : "";
    return `${formatNumber(payload.value)} ± ${formatNumber(payload.tolerance.value)}${suffix}`;
  },
};
