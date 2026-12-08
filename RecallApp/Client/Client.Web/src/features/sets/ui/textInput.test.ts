import { describe, expect, it } from "vitest";

import type { TextInputPayload } from "@/features/sets/model/types";
import { NO_ANSWER_TEXT, NO_QUESTION_TEXT, textInput } from "./textInput";

describe("textInput", () => {
  it("starts with an empty question and a single empty accepted answer", () => {
    expect(textInput.defaultDraft()).toEqual({
      question: "",
      acceptedAnswers: [""],
      matchingRule: "ignoreCase",
    });
    // Заглушка уходит на сервер без правила: сервер подставит ignoreCase.
    expect(textInput.stubPayload()).toEqual({
      question: "",
      acceptedAnswers: [""],
    });
  });

  it("copies payload into a draft and back so later edits do not leak", () => {
    const payload: TextInputPayload = {
      question: "Столица Франции?",
      acceptedAnswers: ["Париж", "Paris"],
      matchingRule: "exact",
    };

    const draft = textInput.toDraft(payload);
    expect(draft).toEqual({
      question: "Столица Франции?",
      acceptedAnswers: ["Париж", "Paris"],
      matchingRule: "exact",
    });
    expect(draft.acceptedAnswers).not.toBe(payload.acceptedAnswers);

    const input = textInput.toApiPayload({
      ...draft,
      acceptedAnswers: [...draft.acceptedAnswers],
    });
    expect(input).toEqual({
      question: "Столица Франции?",
      acceptedAnswers: ["Париж", "Paris"],
      matchingRule: "exact",
    });
  });

  it("is complete while at least one accepted answer remains", () => {
    expect(
      textInput.isComplete({
        ...textInput.defaultDraft(),
        acceptedAnswers: [""],
      }),
    ).toBe(true);
    expect(
      textInput.isComplete({
        ...textInput.defaultDraft(),
        acceptedAnswers: [],
      }),
    ).toBe(false);
  });

  it("joins non-empty accepted answers with a slash for the back side", () => {
    expect(textInput.disclosureText(["Париж", "Paris"])).toBe("Париж / Paris");
    // Пустые эталоны — заглушки: в показ не попадают.
    expect(textInput.disclosureText(["", "  ", "Париж", ""])).toBe("Париж");
    expect(textInput.disclosureText(["", ""])).toBe(NO_ANSWER_TEXT);
    expect(textInput.disclosureText([])).toBe(NO_ANSWER_TEXT);
  });

  it("replaces an empty question with a fallback text", () => {
    expect(textInput.faceText("  Вода?  ")).toBe("  Вода?  ");
    expect(textInput.faceText("   ")).toBe(NO_QUESTION_TEXT);
  });
});
