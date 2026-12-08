import { describe, expect, it } from "vitest";

import { restCodeMessage, restCodeMessages } from "./restCodes";

describe("restCodeMessages", () => {
  // Коды BFF/монолита: PascalCase-сегменты; доменные коды - через точку (<Сущность>.<Правило>).
  it("uses the shared code format for every key", () => {
    const invalid = Object.keys(restCodeMessages).filter(
      (code) => !/^[A-Z][A-Za-z0-9]*(\.[A-Z][A-Za-z0-9]*)*$/.test(code),
    );

    expect(invalid).toEqual([]);
  });

  it("returns the message for a known code and null for an unknown one", () => {
    expect(restCodeMessage("SessionExpired")).toBe(
      "Сессия истекла. Войдите заново.",
    );
    expect(restCodeMessage("session_expired")).toBeNull();
    expect(restCodeMessage(undefined)).toBeNull();
  });

  // TC-12: серверные коды ввода ответа должны давать текст, а не общий фоллбек.
  it("has a message for every TextInput element code", () => {
    const codes = [
      "Element.QuestionTooLong",
      "Element.AnswerCountInvalid",
      "Element.AnswerTooLong",
      "Element.MatchingRuleInvalid",
      "Element.PayloadTypeConflict",
    ];

    for (const code of codes) {
      expect(restCodeMessage(code), code).not.toBeNull();
    }
  });
});
