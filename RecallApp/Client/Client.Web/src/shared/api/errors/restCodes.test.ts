import { describe, expect, it } from "vitest";

import {
  ELEMENT_ANSWER_INVALID_CODE,
  ELEMENT_STALE_VERSION_CODE,
  restCodeMessage,
  restCodeMessages,
  SET_STALE_VERSION_CODE,
} from "./restCodes";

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
      "Element.PayloadInvalid",
    ];

    for (const code of codes) {
      expect(restCodeMessage(code), code).not.toBeNull();
    }
  });

  it("has a message for every NumberInput element code", () => {
    const codes = [
      "Element.QuestionTooLong",
      "Element.ValueInvalid",
      "Element.ToleranceTypeInvalid",
      "Element.ToleranceInvalid",
      "Element.PayloadInvalid",
    ];

    for (const code of codes) {
      expect(restCodeMessage(code), code).not.toBeNull();
    }
  });

  // Конфликт версии: редактор выбирает реакцию по коду, поэтому константы и словарь не расходятся.
  it("has a message for every version conflict code", () => {
    expect(ELEMENT_STALE_VERSION_CODE).toBe("Element.StaleVersion");
    expect(SET_STALE_VERSION_CODE).toBe("Set.StaleVersion");
    expect(restCodeMessage(ELEMENT_STALE_VERSION_CODE)).not.toBeNull();
    expect(restCodeMessage(SET_STALE_VERSION_CODE)).not.toBeNull();
    expect(restCodeMessage("Set.ElementLimitReached")).not.toBeNull();
  });

  // Ошибка ответа показывается у поля проверки: карточка реагирует по коду, текст берёт из словаря.
  it("has a message for every answer check code", () => {
    expect(ELEMENT_ANSWER_INVALID_CODE).toBe("Element.AnswerInvalid");
    expect(restCodeMessage(ELEMENT_ANSWER_INVALID_CODE)).not.toBeNull();
    expect(restCodeMessage("Element.NotAnswerable")).not.toBeNull();
  });

  // Коды, которых больше нет на сервере, не должны оставаться в словаре мёртвым грузом.
  it("has no messages for the removed element codes", () => {
    expect(restCodeMessage("Element.TypeUnsupported")).toBeNull();
    expect(restCodeMessage("Element.PayloadTypeConflict")).toBeNull();
  });
});
