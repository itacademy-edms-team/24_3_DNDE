import { notifications } from "@mantine/notifications";

import { hasFieldErrors, toErrorView } from "./errorView";

/** Заголовок тоста: действие не выполнено, текст ниже поясняет причину. */
export const ERROR_TOAST_TITLE = "Не удалось выполнить действие";

/** Тост живёт дольше обычного: текст ошибки нужно успеть прочитать. */
const AUTO_CLOSE_MS = 6000;

/**
 * Показывает ошибку операции тостом - одну на каждую неудачную попытку, с автозакрытием.
 * Компонент после этого ничего не хранит: текст ошибки живёт только в тосте.
 *
 * Не показывает то, что показывают другие слои: ошибки полей остаются у полей формы,
 * потеря сессии уводит на вход (globalErrors).
 *
 * @returns `true`, если тост показан.
 */
export function notifyError(error: unknown): boolean {
  const view = toErrorView(error);
  if (view.unauthenticated || hasFieldErrors(view)) return false;

  notifications.show({
    color: "red",
    title: ERROR_TOAST_TITLE,
    message: view.message,
    autoClose: AUTO_CLOSE_MS,
  });
  return true;
}
