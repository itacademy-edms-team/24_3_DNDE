import type {
  TextInputMatchingRule,
  TextInputPayload,
  TextInputPayloadInput,
} from "@/features/sets/model/types";

/** Лимиты - зеркало ElementConstraints (домен Sets), для валидации до отправки. */
export const TEXT_INPUT_LIMITS = {
  questionMaxLength: 999,
  answerMaxLength: 49,
  minAnswers: 1,
  maxAnswers: 9,
} as const;

/** Заполнители в редакторе: в элементе хранятся пустые строки, в полях - эти тексты. */
export const EMPTY_QUESTION_PLACEHOLDER = "Новый вопрос";
export const EMPTY_ANSWER_PLACEHOLDER = "Новый эталон";

/** Фоллбеки в предпросмотре: чтение без полей ввода, поэтому другие тексты. */
export const NO_QUESTION_TEXT = "Вопрос не задан";
export const NO_ANSWER_TEXT = "Эталон не задан";

/** Черновик ввода ответа в редакторе (вопрос + список эталонов + правило сверки). */
export interface TextInputDraft {
  question: string;
  acceptedAnswers: string[];
  matchingRule: TextInputMatchingRule;
}

/**
 * Всё специфичное для ввода ответа: черновик, преобразования в/из payload,
 * признак «полноты» (готовности к сохранению), тексты для показа.
 * Тот же набор экспортов, что у flashcard: новый тип элемента получает свой модуль.
 */
export const textInput = {
  /** Черновик нового элемента: пустой вопрос и один пустой эталон (заглушка допустима сервером). */
  defaultDraft(): TextInputDraft {
    return { question: "", acceptedAnswers: [""], matchingRule: "ignoreCase" };
  },

  /** Тело заглушки для немедленного создания элемента на сервере. */
  stubPayload(): TextInputPayloadInput {
    return { question: "", acceptedAnswers: [""] };
  },

  toDraft(payload: TextInputPayload): TextInputDraft {
    return {
      question: payload.question,
      acceptedAnswers: [...payload.acceptedAnswers],
      matchingRule: payload.matchingRule,
    };
  },

  toApiPayload(draft: TextInputDraft): TextInputPayloadInput {
    return {
      question: draft.question,
      acceptedAnswers: [...draft.acceptedAnswers],
      matchingRule: draft.matchingRule,
    };
  },

  // Элемент «полон», когда остался хотя бы один эталон: пустые значения сервер принимает.
  isComplete(draft: TextInputDraft): boolean {
    return draft.acceptedAnswers.length >= TEXT_INPUT_LIMITS.minAnswers;
  },

  /** Текст вопроса для показа: пустой вопрос заменяется фоллбеком. */
  faceText(question: string): string {
    return question.trim() !== "" ? question : NO_QUESTION_TEXT;
  },

  /**
   * Оборот для показа: непустые эталоны через « / ».
   * Если эталонов нет (все пустые) - «Эталон не задан».
   */
  disclosureText(acceptedAnswers: readonly string[]): string {
    const filled = acceptedAnswers
      .map((answer) => answer.trim())
      .filter((answer) => answer !== "");
    return filled.length > 0 ? filled.join(" / ") : NO_ANSWER_TEXT;
  },
};
