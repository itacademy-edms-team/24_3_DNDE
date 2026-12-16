import { useCallback } from "react";
import { useQueryClient } from "@tanstack/react-query";
import type { QueryClient } from "@tanstack/react-query";

import { toErrorView } from "@/shared/api/errors/errorView";
import type { ElementVerdict } from "@/features/sets/model/types";
import { checkElementAnswer } from "./elements";
import { elementsKeys } from "./elementsKeys";
import { setsKeys } from "./setsKeys";

const SET_NOT_FOUND_CODE = "Set.NotFound";
const ELEMENT_NOT_FOUND_CODE = "Element.NotFound";

/**
 * Обновляет кэш после ошибки «не найдено» на проверке ответа: страница предпросмотра
 * перечитывает то, что устарело, а карточка уходит из выдачи.
 *
 * Набор удалён в другом окне — данные набора сбрасываются и читаются заново: повторный 404
 * покажет на странице «Не удалось загрузить набор». Удалён только элемент — списки
 * инвалидируются, элемент исчезает из выдачи.
 */
export function refreshAfterCheckError(
  queryClient: QueryClient,
  setId: string,
  code: string | null,
): void {
  if (code === SET_NOT_FOUND_CODE) {
    void queryClient.resetQueries({ queryKey: setsKeys.detail(setId) });
    void queryClient.resetQueries({ queryKey: elementsKeys.paged(setId) });
  } else if (code === ELEMENT_NOT_FOUND_CODE) {
    void queryClient.invalidateQueries({ queryKey: elementsKeys.all() });
    void queryClient.invalidateQueries({ queryKey: setsKeys.detail(setId) });
  }
}

/**
 * Проверка ответа в предпросмотре набора: `(elementId, answer) -> вердикт`.
 * Ошибку возвращает как есть — её показывают карточка (ошибка ответа) или глобальный слой (тост).
 */
export function useCheckElementAnswer(setId: string) {
  const queryClient = useQueryClient();

  return useCallback(
    async (elementId: string, answer: string): Promise<ElementVerdict> => {
      try {
        return await checkElementAnswer(setId, elementId, answer);
      } catch (error) {
        refreshAfterCheckError(queryClient, setId, toErrorView(error).code);
        throw error;
      }
    },
    [queryClient, setId],
  );
}
