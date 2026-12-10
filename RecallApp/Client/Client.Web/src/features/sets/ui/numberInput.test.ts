import { describe, expect, it } from "vitest";

import type { NumberInputPayload } from "@/features/sets/model/types";

import { NO_VALUE_TEXT, numberInput, parseNumber } from "./numberInput";

const stub: NumberInputPayload = {
  question: "",
  value: null,
  tolerance: { type: "Absolute", value: 0 },
};

describe("numberInput", () => {
  it("creates the stub without a value and with zero absolute tolerance", () => {
    expect(numberInput.stubPayload()).toEqual(stub);
  });

  it("maps payload into a draft with string numbers and back", () => {
    const draft = numberInput.toDraft({
      question: "Сколько?",
      value: 3.14,
      tolerance: { type: "Percent", value: 1 },
    });

    expect(draft).toEqual({
      question: "Сколько?",
      value: "3.14",
      toleranceType: "Percent",
      toleranceValue: "1",
    });
    expect(numberInput.toApiPayload(draft)).toEqual({
      question: "Сколько?",
      value: 3.14,
      tolerance: { type: "Percent", value: 1 },
    });
  });

  it("sends null and zero tolerance while the number fields are empty", () => {
    const draft = {
      ...numberInput.toDraft(stub),
      question: "q",
      toleranceValue: "",
    };

    expect(numberInput.toApiPayload(draft)).toEqual({
      question: "q",
      value: null,
      tolerance: { type: "Absolute", value: 0 },
    });
  });

  it("gives no payload while a number field is not a number", () => {
    const draft = { ...numberInput.toDraft(stub), question: "q" };

    expect(numberInput.toApiPayload({ ...draft, value: "abc" })).toBeNull();
    expect(
      numberInput.toApiPayload({ ...draft, value: "12345678901" }),
    ).toBeNull();
    expect(numberInput.toApiPayload({ ...draft, value: "1.00001" })).toBeNull();
    expect(
      numberInput.toApiPayload({ ...draft, toleranceValue: "-1" }),
    ).toBeNull();
    expect(
      numberInput.toApiPayload({
        ...draft,
        toleranceType: "Percent",
        toleranceValue: "101",
      }),
    ).toBeNull();

    expect(
      numberInput.fieldErrors({ ...draft, value: "abc", toleranceValue: "-1" }),
    ).toEqual({
      value: expect.any(String),
      toleranceValue: expect.any(String),
    });
    expect(numberInput.fieldErrors(draft)).toEqual({});
  });

  it("accepts both decimal separators, leading plus and surrounding spaces", () => {
    expect(parseNumber(" 3.14 ")).toBe(3.14);
    expect(parseNumber("3,14")).toBe(3.14);
    expect(parseNumber("+4")).toBe(4);
    expect(parseNumber("-40,5")).toBe(-40.5);
    expect(parseNumber("")).toBeNull();
    expect(parseNumber("3,14 кг")).toBeUndefined();
    expect(parseNumber("а 3.14")).toBeUndefined();
    expect(parseNumber("3.14,15")).toBeUndefined();
    expect(parseNumber("1e3")).toBeUndefined();
    expect(parseNumber("101", 100)).toBeUndefined();
    expect(parseNumber("100", 100)).toBe(100);
  });

  it("shows the value with tolerance or a fallback text in the preview", () => {
    expect(
      numberInput.disclosureText({
        question: "q",
        value: 3.14,
        tolerance: { type: "Absolute", value: 0.02 },
      }),
    ).toBe("3,14 ± 0,02");
    expect(
      numberInput.disclosureText({
        question: "q",
        value: 200,
        tolerance: { type: "Percent", value: 1 },
      }),
    ).toBe("200 ± 1 %");
    expect(numberInput.disclosureText(stub)).toBe(NO_VALUE_TEXT);
    expect(numberInput.faceText("")).toBe("Вопрос не задан");
    expect(numberInput.faceText("Сколько?")).toBe("Сколько?");
  });
});
