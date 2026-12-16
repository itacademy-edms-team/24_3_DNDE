import { describe, expect, it, vi } from "vitest";
import { render } from "vitest-browser-react";

import { FatalErrorGuard } from "./FatalErrorGuard";

function Bomb(): never {
  throw new Error("render exploded");
}

describe("FatalErrorGuard", () => {
  it("renders children while nothing fails", async () => {
    const screen = await render(
      <FatalErrorGuard>
        <p>Приложение работает</p>
      </FatalErrorGuard>,
    );

    await expect.element(screen.getByText("Приложение работает")).toBeInTheDocument();
    expect(screen.getByText("Что-то пошло не так")).not.toBeInTheDocument();
  });

  it("shows the fatal modal instead of a blank page when a child throws during render", async () => {
    vi.spyOn(console, "error").mockImplementation(() => undefined);
    const reload = vi.fn();

    const screen = await render(
      <FatalErrorGuard reload={reload}>
        <Bomb />
      </FatalErrorGuard>,
    );

    await expect.element(screen.getByText("Что-то пошло не так")).toBeInTheDocument();
    await screen.getByRole("button", { name: "Перезагрузить" }).click();
    expect(reload).toHaveBeenCalledTimes(1);
  });

  it("shows the fatal modal for an unhandled script error outside React", async () => {
    const screen = await render(
      <FatalErrorGuard>
        <p>Приложение работает</p>
      </FatalErrorGuard>,
    );

    window.dispatchEvent(new ErrorEvent("error", { message: "handler exploded" }));

    await expect.element(screen.getByText("Что-то пошло не так")).toBeInTheDocument();
  });

  it("shows the fatal modal for an unhandled promise rejection outside React", async () => {
    const screen = await render(
      <FatalErrorGuard>
        <p>Приложение работает</p>
      </FatalErrorGuard>,
    );

    window.dispatchEvent(
      new PromiseRejectionEvent("unhandledrejection", {
        promise: Promise.reject(new Error("forgotten await")),
        reason: new Error("forgotten await"),
      }),
    );

    await expect.element(screen.getByText("Что-то пошло не так")).toBeInTheDocument();
  });
});
