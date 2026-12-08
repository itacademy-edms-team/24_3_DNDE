import { canRedirectToLogin, markLoginRedirect } from "@/features/session/model/authRedirectGuard";
import { loginUrl } from "@/features/session/model/sessionUrls";
import { toErrorView } from "@/shared/api/errors/errorView";
import { notifyError } from "@/shared/api/errors/notifyError";
import { router } from "./router";

/** Флаг мутации: ошибки показывает сам компонент, глобальный тост не нужен. Пример: `meta: { silent: true }`. */
export const SILENT_MUTATION = "silent";

/** Защита от цикла: один раз инициированный переход на вход не повторяем. */
let redirecting = false;

/**
 * Утрата сессии - единственная сквозная реакция на ошибки запросов и мутаций: уводим на вход.
 *
 * @returns `true`, если начат переход на вход.
 */
function redirectToLoginIfUnauthenticated(error: unknown): boolean {
  const view = toErrorView(error);
  if (!view.unauthenticated || redirecting) return false;

  // Бюджет по редиректам в bff исчерпан.
  // Если после возврата с входа сессия так и не появилась, то ничего не делаем.
  // Ещё один редирект запустил бы бесконечный цикл spa -> bff -> spa.
  if (!canRedirectToLogin()) return false;

  redirecting = true;
  markLoginRedirect();
  const location = router.state.location;
  window.location.assign(loginUrl(`${location.pathname}${location.search}`));
  return true;
}

/**
 * Ошибка запроса (чтение). Страница показывает её сама через `ErrorState` прямо на месте,
 * поэтому глобально реагируем только на утрату сессии.
 */
export function handleQueryError(error: unknown): void {
  redirectToLoginIfUnauthenticated(error);
}

/**
 * Ошибка мутации (изменение). Показывается тостом из одной точки - компоненту не нужно
 * хранить текст ошибки. Исключения: потеря сессии (переход на вход), ошибки полей
 * (остаются у полей формы) и мутации с `meta: { silent: true }`.
 */
export function handleMutationError(
  error: unknown,
  _variables: unknown,
  _context: unknown,
  mutation: { meta?: Record<string, unknown> },
): void {
  console.error("Mutation failed", error);
  if (redirectToLoginIfUnauthenticated(error)) return;
  if (mutation.meta?.[SILENT_MUTATION] === true) return;
  notifyError(error);
}
