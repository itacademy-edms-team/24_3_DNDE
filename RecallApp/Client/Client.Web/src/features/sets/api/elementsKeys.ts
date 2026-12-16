/** Ключи кэша TanStack Query для элементов набора. */
export const elementsKeys = {
  /** Общий префикс всех запросов элементов: им инвалидируют после мутаций (list и paged). */
  all: () => ["sets", "elements"] as const,
  list: (setId: string) => ["sets", "elements", "list", setId] as const,
  paged: (setId: string) => ["sets", "elements", "paged", setId] as const,
};
