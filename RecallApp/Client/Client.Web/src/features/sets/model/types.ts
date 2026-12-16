/**
 * Набор в списке «Мои наборы» (контракт GET /api/sets).
 * POST /api/sets и PUT /api/sets/{id} возвращают те же поля.
 */
export interface SetSummary {
  id: string;
  title: string;
  description: string;
  createdAt: string;
  updatedAt: string;
}

/** Набор по id (GET /api/sets/{id}): как SetSummary + число элементов (для предпросмотра). */
export interface SetDetail extends SetSummary {
  elementCount: number;
}

/** Страница списка наборов: элементы и курсор следующей страницы (keyset, ADR 0039). */
export interface SetsPage {
  items: SetSummary[];
  nextCursor: string | null;
}

/**
 * Тело POST /api/sets. `title: null` допустим — домен подставит имя по умолчанию
 * (используется быстрой карточкой, US-5). В форме создания название обязательно.
 */
export interface CreateSetInput {
  title: string | null;
  description: string | null;
}

/**
 * Тело PUT /api/sets/{id}: полная замена названия и описания.
 * `updatedAt` - версия набора, с которой работал клиент: если сервер уже знает более позднюю,
 * ответит 409 Set.StaleVersion. Без поля версия не сверяется.
 */
export interface UpdateSetInput {
  title: string | null;
  description: string | null;
  updatedAt?: string;
}

/** Тело DELETE /api/sets/{id}: необязательная версия набора (та же проверка, что в UpdateSetInput). */
export interface DeleteSetInput {
  updatedAt?: string;
}

// ===== Элементы =====

/** Ссылка на вариант изображения (MediaImageLink): подписанный URL и размеры. */
export interface ElementImageLink {
  url: string;
  width: number;
  height: number;
}

/** Сторона карточки: варианты thumb/display. */
export interface ElementSideImages {
  thumb: ElementImageLink;
  display: ElementImageLink;
}

/** Изображения элемента: сторона -> варианты. null — изображений нет. */
export interface ElementImages {
  front?: ElementSideImages;
  back?: ElementSideImages;
}

/** Известные типы элементов. Новый тип = добавить значение, вариант в Element и сегмент адреса в api/elements.ts. */
export type ElementType = "flashcard" | "TextInput" | "NumberInput";

/** Правило сверки текстового ответа с эталонами (TextInputPayload.matchingRule). */
export type TextInputMatchingRule = "ignoreCase" | "exact";

/** Вид допуска числового ответа (NumberInputPayload.tolerance.type). */
export type ToleranceType = "Absolute" | "Percent";

/** Допуск: окно вокруг эталона, внутри которого ответ считается верным (граница включительна). */
export interface Tolerance {
  type: ToleranceType;
  value: number;
}

/** Общие поля элемента, одинаковые для всех типов. */
interface ElementBase {
  id: string;
  /** Версия элемента: уходит с изменением и удалением для проверки версии (409 Element.StaleVersion). */
  updatedAt: string;
  createdAt: string;
}

/** Payload флеш-карточки в ответе API (frontImageId/backImageId всегда присутствуют). */
export interface FlashcardPayload {
  term: string;
  definition: string;
  frontImageId: string | null;
  backImageId: string | null;
}

/** Элемент-флеш-карточка: единственный тип с изображениями (null - изображений нет). */
export interface FlashcardElement extends ElementBase {
  type: "flashcard";
  payload: FlashcardPayload;
  images: ElementImages | null;
}

/** Payload элемента «ввод текстового ответа»: вопрос, эталоны (1–9, могут быть пустыми) и правило сверки. */
export interface TextInputPayload {
  question: string;
  acceptedAnswers: string[];
  matchingRule: TextInputMatchingRule;
}

/** Элемент «ввод текстового ответа»: ответ пользователь вспоминает сам, сверку делает сервер. */
export interface TextInputElement extends ElementBase {
  type: "TextInput";
  payload: TextInputPayload;
}

/** Payload элемента «ввод числа»: вопрос, эталонное число (null - заглушка) и допуск. */
export interface NumberInputPayload {
  question: string;
  value: number | null;
  tolerance: Tolerance;
}

/** Элемент «ввод числа»: ответ сверяется с эталоном в пределах допуска, сверку делает сервер. */
export interface NumberInputElement extends ElementBase {
  type: "NumberInput";
  payload: NumberInputPayload;
}

/**
 * Элемент набора в ответе API — размеченное объединение по `type`.
 * Потребитель сужает по `element.type`; новый тип = новый вариант + ветки в dispatch-точках.
 */
export type Element = FlashcardElement | TextInputElement | NumberInputElement;

/** Страница элементов (keyset-пагинация). */
export interface ElementsPage {
  items: Element[];
  nextCursor: string | null;
}

/** Степень совпадения ответа с эталоном (ElementVerdict.match): в JSON — строка. */
export type AnswerMatch = "Rejected" | "Accepted" | "Exact";

/**
 * Итог проверки ответа (POST .../elements/{elementId}/check).
 * Эталон приходит всегда; показывать ли его, решает потребитель.
 */
export interface ElementVerdict {
  match: AnswerMatch;
  /** `true` для всего, кроме `Rejected`. */
  isPassed: boolean;
  /** Эталон для показа после ответа; `null` — эталона нет (заглушка). */
  reference: string | null;
  /** Отклонение от эталонного числа; `null` — не считается. */
  deviation: string | null;
}

/** Payload флеш-карточки в теле запроса: изображения необязательны. */
export interface FlashcardPayloadInput {
  term: string;
  definition: string;
  frontImageId?: string | null;
  backImageId?: string | null;
}

/** Payload элемента «ввод текстового ответа» в теле запроса: правило сверки необязательно (сервер подставит ignoreCase). */
export interface TextInputPayloadInput {
  question: string;
  acceptedAnswers: string[];
  matchingRule?: TextInputMatchingRule;
}

/** Payload элемента «ввод числа» в теле запроса: value - JSON-число или null (заглушка), допуск обязателен. */
export interface NumberInputPayloadInput {
  question: string;
  value: number | null;
  tolerance: Tolerance;
}

/** Тело запроса элемента - размеченное объединение по типу.
 * POST и PUT идут на маршрут своего типа (.../elements/flashcards, .../elements/text-inputs):
 * тип задаётся сегментом адреса, в теле только содержимое.
 * Новый тип = добавить значение + вариант сюда. */
export type CreateElementInput =
  | { type: "flashcard"; payload: FlashcardPayloadInput }
  | { type: "TextInput"; payload: TextInputPayloadInput }
  | { type: "NumberInput"; payload: NumberInputPayloadInput };

/**
 * Тело PUT .../elements/{тип}/{elementId} и DELETE .../elements/{elementId}.
 * `updatedAt` - версия элемента, с которой работал клиент: более поздняя версия на сервере
 * даёт 409 Element.StaleVersion. Без поля версия не сверяется (перезапись поверх чужой правки).
 */
export type UpdateElementInput =
  | { type: "flashcard"; payload: FlashcardPayloadInput; updatedAt?: string }
  | { type: "TextInput"; payload: TextInputPayloadInput; updatedAt?: string }
  | {
      type: "NumberInput";
      payload: NumberInputPayloadInput;
      updatedAt?: string;
    };
