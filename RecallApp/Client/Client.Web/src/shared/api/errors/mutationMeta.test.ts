import { describe, expect, it } from "vitest";

import { isSilentMutationError, SILENT_MUTATION } from "./mutationMeta";

describe("isSilentMutationError", () => {
  it("is not silent without the flag", () => {
    expect(isSilentMutationError(undefined, "Element.StaleVersion")).toBe(
      false,
    );
    expect(isSilentMutationError({ other: 1 }, "Element.StaleVersion")).toBe(
      false,
    );
  });

  it("silent: true suppresses every code", () => {
    expect(
      isSilentMutationError({ [SILENT_MUTATION]: true }, "Set.NotFound"),
    ).toBe(true);
    expect(isSilentMutationError({ [SILENT_MUTATION]: true }, null)).toBe(true);
  });

  // Точечная заглушка: тоста нет только у перечисленных кодов, остальные ошибки видно.
  it("an array of codes suppresses only those codes", () => {
    const meta = { [SILENT_MUTATION]: ["Element.StaleVersion"] };

    expect(isSilentMutationError(meta, "Element.StaleVersion")).toBe(true);
    expect(isSilentMutationError(meta, "Element.NotFound")).toBe(false);
    expect(isSilentMutationError(meta, null)).toBe(false);
  });
});
