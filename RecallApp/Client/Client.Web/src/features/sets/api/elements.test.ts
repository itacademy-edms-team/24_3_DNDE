import type { AxiosResponse } from "axios";
import { beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("@/shared/api/clients/apiClient", () => ({
  apiClient: { get: vi.fn(), post: vi.fn(), put: vi.fn(), delete: vi.fn() },
}));

import { apiClient } from "@/shared/api/clients/apiClient";
import {
  checkElementAnswer,
  createElement,
  deleteElement,
  moveElement,
  updateElement,
} from "./elements";

const post = vi.mocked(apiClient.post);
const put = vi.mocked(apiClient.put);
const del = vi.mocked(apiClient.delete);

describe("elements api", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    post.mockResolvedValue({ data: {} } as AxiosResponse<unknown>);
    put.mockResolvedValue({ data: {} } as AxiosResponse<unknown>);
    del.mockResolvedValue({} as AxiosResponse<unknown>);
  });

  it("moveElement posts the neighbours to /elements/{id}/move", async () => {
    await moveElement("s1", "e1", "e0", "e2");

    expect(post).toHaveBeenCalledWith("/sets/s1/elements/e1/move", {
      previousId: "e0",
      nextId: "e2",
    });
  });

  it("moveElement sends null for a list boundary", async () => {
    await moveElement("s1", "e1", null, "e2");

    expect(post).toHaveBeenCalledWith("/sets/s1/elements/e1/move", {
      previousId: null,
      nextId: "e2",
    });
  });

  // У каждого типа свой маршрут, тип - сегмент адреса, в теле только содержимое.
  it("createElement posts the flat payload to the route of its type", async () => {
    await createElement("s1", {
      type: "flashcard",
      payload: { term: "кот", definition: "cat" },
    });
    expect(post).toHaveBeenLastCalledWith(
      "/sets/s1/elements/flashcards",
      { term: "кот", definition: "cat" },
      expect.objectContaining({
        headers: expect.objectContaining({
          "Idempotency-Key": expect.any(String),
        }),
      }),
    );

    await createElement("s1", {
      type: "TextInput",
      payload: { question: "Вопрос", acceptedAnswers: ["ответ"] },
    });
    expect(post).toHaveBeenLastCalledWith(
      "/sets/s1/elements/text-inputs",
      { question: "Вопрос", acceptedAnswers: ["ответ"] },
      expect.anything(),
    );
  });

  it("createElement posts the number input content to its own route", async () => {
    await createElement("s1", {
      type: "NumberInput",
      payload: {
        question: "Сколько?",
        value: 4,
        tolerance: { type: "Absolute", value: 0 },
      },
    });

    expect(post).toHaveBeenLastCalledWith(
      "/sets/s1/elements/number-inputs",
      {
        question: "Сколько?",
        value: 4,
        tolerance: { type: "Absolute", value: 0 },
      },
      expect.anything(),
    );
  });

  // Проверка в предпросмотре: маршрут общий для проверяемых типов, ответ уходит как есть.
  it("checkElementAnswer posts the raw answer to /elements/{id}/check", async () => {
    const verdict = {
      match: "Rejected",
      isPassed: false,
      reference: "3,14 ± 0,02",
      deviation: "+0,06",
    };
    post.mockResolvedValue({ data: verdict } as AxiosResponse<unknown>);

    const result = await checkElementAnswer("s1", "e1", " 3,2 ");

    expect(post).toHaveBeenCalledWith("/sets/s1/elements/e1/check", {
      answer: " 3,2 ",
    });
    expect(result).toEqual(verdict);
  });

  it("updateElement puts the content and the version to the route of its type", async () => {
    await updateElement("s1", "e1", {
      type: "flashcard",
      payload: { term: "кот", definition: "cat" },
      updatedAt: "2026-12-10T10:00:00.000000+00:00",
    });

    expect(put).toHaveBeenCalledWith("/sets/s1/elements/flashcards/e1", {
      term: "кот",
      definition: "cat",
      updatedAt: "2026-12-10T10:00:00.000000+00:00",
    });
  });

  // Перезапись поверх чужой правки: без версии сервер не сверяет.
  it("updateElement omits updatedAt when it is not given", async () => {
    await updateElement("s1", "e1", {
      type: "TextInput",
      payload: { question: "Вопрос", acceptedAnswers: ["ответ"] },
    });

    expect(put).toHaveBeenCalledWith("/sets/s1/elements/text-inputs/e1", {
      question: "Вопрос",
      acceptedAnswers: ["ответ"],
    });
  });

  it("updateElement puts the number input to the route of its type", async () => {
    await updateElement("s1", "e1", {
      type: "NumberInput",
      payload: {
        question: "Сколько?",
        value: null,
        tolerance: { type: "Percent", value: 1 },
      },
    });

    expect(put).toHaveBeenCalledWith("/sets/s1/elements/number-inputs/e1", {
      question: "Сколько?",
      value: null,
      tolerance: { type: "Percent", value: 1 },
    });
  });

  it("deleteElement sends the version as the body", async () => {
    await deleteElement("s1", {
      elementId: "e1",
      updatedAt: "2026-12-10T10:00:00.000000+00:00",
    });

    expect(del).toHaveBeenCalledWith("/sets/s1/elements/e1", {
      data: { updatedAt: "2026-12-10T10:00:00.000000+00:00" },
    });
  });

  it("deleteElement sends no body when the version is not given", async () => {
    await deleteElement("s1", { elementId: "e1" });

    expect(del).toHaveBeenCalledWith("/sets/s1/elements/e1", {});
  });
});
