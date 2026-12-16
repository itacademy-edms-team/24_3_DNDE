import type {
  ElementImages,
  ElementSideImages,
  FlashcardPayload,
  FlashcardPayloadInput,
} from "@/features/sets/model/types";

/** Изображение стороны карточки: id файла + превью (thumb) для отображения в редакторе. */
export interface FlashcardSideImage {
  mediaId: string;
  thumbUrl: string;
}

/** Флеш-карточка в редакторе (текст + изображения сторон). */
export interface FlashcardDraft {
  term: string;
  definition: string;
  frontImage: FlashcardSideImage | null;
  backImage: FlashcardSideImage | null;
}

/** Текст-заполнитель в редакторе, пока поле пустое. */
export const EMPTY_TERM_PLACEHOLDER = "Новый термин";
export const EMPTY_DEFINITION_PLACEHOLDER = "Новое определение";

/** Текст в предпросмотре вместо пустого поля. */
export const NO_TERM_TEXT = "Термин не задан";
export const NO_DEFINITION_TEXT = "Определение не задано";

function toSideImage(
  mediaId: string | null,
  side: ElementSideImages | undefined,
): FlashcardSideImage | null {
  if (!mediaId || !side?.thumb) return null;
  return { mediaId, thumbUrl: side.thumb.url };
}

function textOr(text: string, fallback: string): string {
  return text.trim() !== "" ? text : fallback;
}

/**
 * Всё специфичное для флеш-карточки: заглушка, преобразования в/из payload,
 * тексты пустых полей.
 * Новый тип элемента получает свой модуль с тем же набором экспортов.
 */
export const flashcard = {
  /** Тело создания: пустые значения - заглушка, её автор заполнит в редакторе. */
  stubPayload(): FlashcardPayloadInput {
    return {
      term: "",
      definition: "",
      frontImageId: null,
      backImageId: null,
    };
  },

  toDraft(
    payload: FlashcardPayload,
    images: ElementImages | null,
  ): FlashcardDraft {
    return {
      term: payload.term,
      definition: payload.definition,
      frontImage: toSideImage(payload.frontImageId, images?.front),
      backImage: toSideImage(payload.backImageId, images?.back),
    };
  },

  toApiPayload(draft: FlashcardDraft): FlashcardPayloadInput {
    return {
      term: draft.term,
      definition: draft.definition,
      frontImageId: draft.frontImage?.mediaId ?? null,
      backImageId: draft.backImage?.mediaId ?? null,
    };
  },

  /** Лицевая сторона в предпросмотре: термин или текст-заполнитель. */
  faceText(term: string): string {
    return textOr(term, NO_TERM_TEXT);
  },

  /** Оборотная сторона в предпросмотре: определение или текст-заполнитель. */
  disclosureText(definition: string): string {
    return textOr(definition, NO_DEFINITION_TEXT);
  },
};
