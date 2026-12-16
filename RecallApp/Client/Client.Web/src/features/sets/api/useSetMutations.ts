import { useMutation, useQueryClient } from "@tanstack/react-query";
import type { QueryClient } from "@tanstack/react-query";

import { toErrorView } from "@/shared/api/errors/errorView";
import { SET_STALE_VERSION_CODE } from "@/shared/api/errors/restCodes";
import type {
  DeleteSetInput,
  UpdateSetInput,
} from "@/features/sets/model/types";
import { createSet } from "./createSet";
import { deleteSet } from "./deleteSet";
import { setsKeys } from "./setsKeys";
import { updateSet } from "./updateSet";

/** Создание набора с инвалидацией списка: новый набор появится в начале (createdAt DESC). */
export function useCreateSet() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: createSet,
    onSuccess: () =>
      queryClient.invalidateQueries({ queryKey: setsKeys.list() }),
  });
}

/**
 * Конфликт версии набора (409 Set.StaleVersion): в другом окне набор изменился.
 * Текст покажет глобальный тост, здесь обновляем список - модалки берут из него свежую версию,
 * поэтому повторное действие проходит уже с ней.
 */
function isStaleVersion(error: unknown): boolean {
  return toErrorView(error).code === SET_STALE_VERSION_CODE;
}

function invalidateOnStaleVersion(queryClient: QueryClient, error: unknown) {
  if (isStaleVersion(error)) {
    queryClient.invalidateQueries({ queryKey: setsKeys.list() });
  }
}

/** Изменение набора (название/описание) с инвалидацией списка. */
export function useUpdateSet() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ id, input }: { id: string; input: UpdateSetInput }) =>
      updateSet(id, input),
    onSuccess: () =>
      queryClient.invalidateQueries({ queryKey: setsKeys.list() }),
    onError: (error) => invalidateOnStaleVersion(queryClient, error),
  });
}

/** Удаление набора с инвалидацией списка; версия набора уходит в теле. */
export function useDeleteSet() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (input: DeleteSetInput & { id: string }) => deleteSet(input),
    onSuccess: () =>
      queryClient.invalidateQueries({ queryKey: setsKeys.list() }),
    onError: (error) => invalidateOnStaleVersion(queryClient, error),
  });
}
