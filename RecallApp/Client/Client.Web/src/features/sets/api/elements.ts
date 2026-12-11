import { apiClient } from "@/shared/api/clients/apiClient";
import type {
  CreateElementInput,
  Element,
  ElementType,
  ElementsPage,
  ElementVerdict,
  UpdateElementInput,
} from "@/features/sets/model/types";

/** Страница элементов набора (GET /api/sets/{setId}/elements, keyset-пагинация). */
export async function listElements(
  setId: string,
  cursor: string | null,
  pageSize: number,
  signal?: AbortSignal,
): Promise<ElementsPage> {
  const { data } = await apiClient.get<ElementsPage>(
    `/sets/${setId}/elements`,
    {
      params: { cursor: cursor ?? undefined, pageSize },
      signal,
    },
  );
  return data;
}

/**
 * Все элементы набора — прокручивает курсор до конца.
 * Редактору нужен полный список: перестановка считается по соседям из него.
 */
export async function listAllElements(
  setId: string,
  signal?: AbortSignal,
): Promise<Element[]> {
  const items: Element[] = [];
  let cursor: string | null = null;
  do {
    const page = await listElements(setId, cursor, 100, signal);
    items.push(...page.items);
    cursor = page.nextCursor;
  } while (cursor);
  return items;
}

/**
 * Проверка ответа без сессии (POST .../elements/{elementId}/check): предпросмотр владельца.
 * Маршрут общий для проверяемых типов; ответ уходит сырой строкой, как его ввёл пользователь.
 */
export async function checkElementAnswer(
  setId: string,
  elementId: string,
  answer: string,
): Promise<ElementVerdict> {
  const { data } = await apiClient.post<ElementVerdict>(
    `/sets/${setId}/elements/${elementId}/check`,
    { answer },
  );
  return data;
}

/** Сегмент маршрута по типу элемента: у каждого типа свой маршрут (онтология Sets §8). */
const TYPE_SEGMENTS: Record<ElementType, string> = {
  flashcard: "flashcards",
  TextInput: "text-inputs",
  NumberInput: "number-inputs",
};

/** Добавляет в тело необязательную версию: без неё поле не уходит (сервер читает «версии нет»). */
function withVersion<T extends object>(
  payload: T,
  updatedAt: string | undefined,
): T & { updatedAt?: string } {
  return updatedAt ? { ...payload, updatedAt } : payload;
}

/** Создание элемента (POST .../elements/{тип}, Idempotency-Key обязателен). */
export async function createElement(
  setId: string,
  input: CreateElementInput,
): Promise<Element> {
  const { data } = await apiClient.post<Element>(
    `/sets/${setId}/elements/${TYPE_SEGMENTS[input.type]}`,
    input.payload,
    {
      headers: { "Idempotency-Key": crypto.randomUUID() },
    },
  );
  return data;
}

/** Изменение содержимого элемента (PUT .../elements/{тип}/{elementId}): тип задаёт адрес. */
export async function updateElement(
  setId: string,
  elementId: string,
  input: UpdateElementInput,
): Promise<Element> {
  const { data } = await apiClient.put<Element>(
    `/sets/${setId}/elements/${TYPE_SEGMENTS[input.type]}/${elementId}`,
    withVersion(input.payload, input.updatedAt),
  );
  return data;
}

/** Удаление элемента (DELETE .../elements/{elementId}); версия - в теле, если передана. */
export async function deleteElement(
  setId: string,
  input: { elementId: string; updatedAt?: string },
): Promise<void> {
  await apiClient.delete(`/sets/${setId}/elements/${input.elementId}`, {
    // Пустое тело сервер читает как «версии нет»: шлём тело только с версией.
    ...(input.updatedAt ? { data: { updatedAt: input.updatedAt } } : {}),
  });
}

/**
 * Перестановка элемента по соседям (POST .../elements/{elementId}/move).
 * Соседи определяются на клиенте после drag&drop: элемент встаёт между ними.
 */
export async function moveElement(
  setId: string,
  elementId: string,
  previousId: string | null,
  nextId: string | null,
): Promise<Element> {
  const { data } = await apiClient.post<Element>(
    `/sets/${setId}/elements/${elementId}/move`,
    { previousId, nextId },
  );
  return data;
}
