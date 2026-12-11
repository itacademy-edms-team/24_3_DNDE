import { describe, expect, it } from "vitest";

import { toErrorView } from "@/shared/api/errors/errorView";
import { RestApiError } from "@/shared/api/errors/restApiError";
import type { ElementVerdict } from "@/features/sets/model/types";

import { isAnswerInvalid, toVerdictView } from "./answerVerdict";

function verdict(match: ElementVerdict["match"], reference: string | null, deviation: string | null = null): ElementVerdict {
  return { match, isPassed: match !== "Rejected", reference, deviation };
}

describe("toVerdictView", () => {
  it("maps Accepted and Exact to the same passed view with the reference", () => {
    for (const match of ["Accepted", "Exact"] as const) {
      const view = toVerdictView(verdict(match, "Париж / Paris"));

      expect(view).toEqual({
        tone: "passed",
        title: "Верно",
        details: ["Эталон: Париж / Paris"],
      });
    }
  });

  it("maps Rejected to the rejected view and shows the deviation when the server gives it", () => {
    expect(toVerdictView(verdict("Rejected", "3,14 ± 0,02", "+0,06"))).toEqual({
      tone: "rejected",
      title: "Неверно",
      details: ["Эталон: 3,14 ± 0,02", "Отклонение: +0,06"],
    });

    // У текстового ответа отклонения нет: строки «Отклонение» не появляется.
    expect(toVerdictView(verdict("Rejected", "Париж")).details).toEqual(["Эталон: Париж"]);
  });

  // Заглушка: сравнивать не с чем, поэтому исхода «неверно» нет — только подсказка автору.
  it("shows a neutral hint instead of a verdict when the element has no reference", () => {
    expect(toVerdictView(verdict("Rejected", null))).toEqual({
      tone: "neutral",
      title: null,
      details: ["Эталон не задан. Заполните элемент в редакторе."],
    });
  });
});

describe("isAnswerInvalid", () => {
  const invalid = new RestApiError(400, { title: "Element.AnswerInvalid", status: 400 });

  it("is true for the answer code and for validation problems with field errors", () => {
    expect(isAnswerInvalid(toErrorView(invalid))).toBe(true);
    expect(
      isAnswerInvalid(
        toErrorView(
          new RestApiError(400, {
            title: "Validation",
            status: 400,
            errors: { "body.answer": ["Unsupported answer."] },
          }),
        ),
      ),
    ).toBe(true);
  });

  it("is false for other server and transport errors", () => {
    const notFound = new RestApiError(404, { title: "Element.NotFound", status: 404 });
    const network = new RestApiError(null, null, "Network Error");

    expect(isAnswerInvalid(toErrorView(notFound))).toBe(false);
    expect(isAnswerInvalid(toErrorView(network))).toBe(false);
  });
});
