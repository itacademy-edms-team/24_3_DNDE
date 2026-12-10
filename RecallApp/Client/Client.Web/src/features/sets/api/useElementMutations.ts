import { useMutation, useQueryClient } from "@tanstack/react-query";
import type { QueryClient } from "@tanstack/react-query";

import type {
  CreateElementInput,
  UpdateElementInput,
} from "@/features/sets/model/types";
import {
  createElement,
  deleteElement,
  moveElement,
  updateElement,
} from "./elements";
import { elementsKeys } from "./elementsKeys";
import { setsKeys } from "./setsKeys";

/**
 * Инвалидация после мутации элемента: все списки элементов набора (редактор и предпросмотр)
 * и карточку набора - из неё предпросмотр берёт elementCount для счётчика.
 */
function invalidateElements(queryClient: QueryClient, setId: string) {
  queryClient.invalidateQueries({ queryKey: elementsKeys.all() });
  queryClient.invalidateQueries({ queryKey: setsKeys.detail(setId) });
}

/**
 * Мутации элементов. onSuccess инвалидирует кэши, чтобы повторное открытие редактора
 * и предпросмотра видело свежие данные. Локальное состояние EditorBoard это не трогает:
 * оно инициализируется один раз (useState-инициализатор) и не перечитывает кэш после маунта.
 */
export function useCreateElement(setId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (input: CreateElementInput) => createElement(setId, input),
    onSuccess: () => invalidateElements(queryClient, setId),
  });
}

export function useUpdateElement(
  setId: string,
  options?: { meta?: Record<string, unknown> },
) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({
      elementId,
      input,
    }: {
      elementId: string;
      input: UpdateElementInput;
    }) => updateElement(setId, elementId, input),
    onSuccess: () => invalidateElements(queryClient, setId),
    meta: options?.meta,
  });
}

/**
 * Удаление: версия элемента уходит в теле, сервер сверяет её (409 Element.StaleVersion).
 * `meta` - флаги мутации для глобального слоя ошибок (например, заглушить тост конфликта).
 */
export function useDeleteElement(
  setId: string,
  options?: { meta?: Record<string, unknown> },
) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (input: { elementId: string; updatedAt?: string }) =>
      deleteElement(setId, input),
    onSuccess: () => invalidateElements(queryClient, setId),
    meta: options?.meta,
  });
}

/**
 * Перестановка элемента между соседями.
 * При ошибке кэш инвалидируется: следующий показ редактора возьмёт серверный порядок.
 */
export function useMoveElement(setId: string) {
  const queryClient = useQueryClient();
  const invalidate = () => invalidateElements(queryClient, setId);

  return useMutation({
    mutationFn: ({
      elementId,
      previousId,
      nextId,
    }: {
      elementId: string;
      previousId: string | null;
      nextId: string | null;
    }) => moveElement(setId, elementId, previousId, nextId),
    onSuccess: invalidate,
    onError: invalidate,
  });
}
