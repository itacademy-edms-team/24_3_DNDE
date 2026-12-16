import { MantineProvider } from "@mantine/core";
import { userEvent } from "vitest/browser";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { describe, expect, it, vi } from "vitest";
import { render } from "vitest-browser-react";

import { RestApiError } from "@/shared/api/errors/restApiError";
import type { ElementVerdict } from "@/features/sets/model/types";

import { AnswerCheck } from "./AnswerCheck";

const PASSED: ElementVerdict = {
  match: "Accepted",
  isPassed: true,
  reference: "Париж / Paris",
  deviation: null,
};

const REJECTED_NUMBER: ElementVerdict = {
  match: "Rejected",
  isPassed: false,
  reference: "3,14 ± 0,02",
  deviation: "+0,06",
};

const STUB: ElementVerdict = {
  match: "Rejected",
  isPassed: false,
  reference: null,
  deviation: null,
};

const ANSWER_INVALID_MESSAGE =
  "Ответ не принят: число — до 9 цифр до запятой и 4 после, текст — до 49 символов.";

type Check = (answer: string) => Promise<ElementVerdict>;

function renderCheck(onCheck: Check, kind: "text" | "number" = "text") {
  return render(
    <QueryClientProvider client={new QueryClient()}>
      <MantineProvider>
        <AnswerCheck question="Столица Франции?" kind={kind} onCheck={onCheck} />
      </MantineProvider>
    </QueryClientProvider>,
  );
}

const field = (screen: Awaited<ReturnType<typeof renderCheck>>) =>
  screen.getByRole("textbox", { name: "Ответ" });
const checkButton = (screen: Awaited<ReturnType<typeof renderCheck>>) =>
  screen.getByRole("button", { name: "Проверить" });

describe("AnswerCheck", () => {
  it("shows the full question and keeps the button disabled until the answer is filled", async () => {
    const onCheck = vi.fn<Check>();
    const screen = await renderCheck(onCheck);

    await expect
      .element(screen.getByText("Столица Франции?"))
      .toBeInTheDocument();
    await expect.element(checkButton(screen)).toBeDisabled();

    await field(screen).fill("Париж");
    await expect.element(checkButton(screen)).toBeEnabled();
  });

  it("sends the raw answer and replaces the field with the verdict", async () => {
    const onCheck = vi.fn<Check>().mockResolvedValue(PASSED);
    const screen = await renderCheck(onCheck);

    await field(screen).fill("  париж ");
    await checkButton(screen).click();

    // Пробелы по краям не трогаем: приведение делает сервер.
    expect(onCheck).toHaveBeenCalledExactlyOnceWith("  париж ");
    await expect.element(screen.getByText("Верно")).toBeInTheDocument();
    await expect
      .element(screen.getByText("Эталон: Париж / Paris"))
      .toBeInTheDocument();
    await expect.element(field(screen)).not.toBeInTheDocument();
    await expect.element(checkButton(screen)).not.toBeInTheDocument();
  });

  it("shows the reference and the deviation for a rejected number answer", async () => {
    const screen = await renderCheck(
      vi.fn<Check>().mockResolvedValue(REJECTED_NUMBER),
      "number",
    );

    await field(screen).fill("3,2");
    await checkButton(screen).click();

    await expect.element(screen.getByText("Неверно")).toBeInTheDocument();
    await expect
      .element(screen.getByText("Эталон: 3,14 ± 0,02"))
      .toBeInTheDocument();
    await expect
      .element(screen.getByText("Отклонение: +0,06"))
      .toBeInTheDocument();
  });

  it("shows a hint instead of a verdict for an element without a reference", async () => {
    const screen = await renderCheck(vi.fn<Check>().mockResolvedValue(STUB));

    await field(screen).fill("что-то");
    await checkButton(screen).click();

    await expect.element(screen.getByText("Верно")).not.toBeInTheDocument();
    await expect.element(screen.getByText("Неверно")).not.toBeInTheDocument();
    await expect
      .element(screen.getByText("Эталон не задан. Заполните элемент в редакторе."))
      .toBeInTheDocument();
  });

  it("submits on Enter", async () => {
    const onCheck = vi.fn<Check>().mockResolvedValue(PASSED);
    const screen = await renderCheck(onCheck);

    // fill оставляет поле в фокусе: Enter приходит в него.
    await field(screen).fill("Париж");
    await userEvent.keyboard("{Enter}");

    expect(onCheck).toHaveBeenCalledExactlyOnceWith("Париж");
    await expect.element(screen.getByText("Верно")).toBeInTheDocument();
  });

  it("returns to an empty field after 'check again'", async () => {
    const onCheck = vi.fn<Check>().mockResolvedValue(PASSED);
    const screen = await renderCheck(onCheck);

    await field(screen).fill("Париж");
    await checkButton(screen).click();
    await screen.getByRole("button", { name: "Проверить ещё раз" }).click();

    await expect.element(field(screen)).toHaveValue("");
    await expect.element(screen.getByText("Верно")).not.toBeInTheDocument();
    expect(onCheck).toHaveBeenCalledTimes(1);
  });

  // Сервер не принял сам ответ: текст ошибки у поля, введённый ответ не теряется.
  it("shows the answer error under the field and keeps the answer", async () => {
    const onCheck = vi
      .fn<Check>()
      .mockRejectedValue(
        new RestApiError(400, { title: "Element.AnswerInvalid", status: 400 }),
      );
    const screen = await renderCheck(onCheck);

    await field(screen).fill("abc");
    await checkButton(screen).click();

    await expect
      .element(screen.getByText(ANSWER_INVALID_MESSAGE))
      .toBeInTheDocument();
    await expect.element(field(screen)).toHaveValue("abc");
    await expect.element(checkButton(screen)).toBeEnabled();
  });

  // Сеть и прочее показывает глобальный тост: карточка только возвращает кнопку.
  it("shows nothing inline for a transport error", async () => {
    const onCheck = vi
      .fn<Check>()
      .mockRejectedValue(new RestApiError(null, null, "Network Error"));
    const screen = await renderCheck(onCheck);

    await field(screen).fill("Париж");
    await checkButton(screen).click();

    await expect.element(checkButton(screen)).toBeEnabled();
    await expect
      .element(screen.getByText("Нет соединения с сервером. Проверьте сеть и попробуйте ещё раз."))
      .not.toBeInTheDocument();
    await expect.element(field(screen)).toHaveValue("Париж");
  });

  it("uses the number placeholder and keyboard for the number kind", async () => {
    const screen = await renderCheck(vi.fn<Check>(), "number");

    await expect
      .element(screen.getByPlaceholder("Введите число"))
      .toHaveAttribute("inputmode", "decimal");
  });
});
