/**
 * Флаг мутации: ошибки показывает сам компонент, глобальный тост не нужен.
 * Примеры: `meta: { silent: true }` - все ошибки; `meta: { silent: ["Element.StaleVersion"] }` - только перечисленные коды.
 * `meta` задаётся в `useMutation`: у разового `mutate()` такого параметра нет.
 */
export const SILENT_MUTATION = "silent";

/** Значение флага: `true` - все ошибки, массив кодов - только они. */
export type SilentErrors = boolean | readonly string[];

/** Мутация с флагами: так видит её глобальный обработчик ошибок. */
export interface MutationMeta {
  meta?: Record<string, unknown>;
}

/** Молчит ли глобальный тост для ошибки с таким кодом. */
export function isSilentMutationError(
  meta: Record<string, unknown> | undefined,
  code: string | null,
): boolean {
  const silent = meta?.[SILENT_MUTATION];
  if (silent === true) return true;
  return Array.isArray(silent) && code !== null && silent.includes(code);
}
