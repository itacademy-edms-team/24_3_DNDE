import { MantineProvider } from "@mantine/core";
import { describe, expect, it, vi } from "vitest";
import { render } from "vitest-browser-react";

import { ErrorState } from "./ErrorState";

const networkError = {
  code: null,
  message: "Нет соединения с сервером. Проверьте сеть и попробуйте ещё раз.",
  fieldErrors: {},
  retryable: true,
  unauthenticated: false,
};

const notFound = {
  code: "Set.NotFound",
  message: "Набор не найден.",
  fieldErrors: {},
  retryable: false,
  unauthenticated: false,
};

describe("ErrorState", () => {
  it("shows the title, the message and a retry button for a retryable error", async () => {
    const onRetry = vi.fn();
    const screen = await render(
      <MantineProvider>
        <ErrorState
          title="Не удалось загрузить наборы"
          view={networkError}
          onRetry={onRetry}
        />
      </MantineProvider>,
    );

    await expect
      .element(screen.getByText("Не удалось загрузить наборы"))
      .toBeInTheDocument();
    expect(screen.getByText(networkError.message)).toBeInTheDocument();

    await screen.getByRole("button", { name: "Повторить" }).click();
    expect(onRetry).toHaveBeenCalledTimes(1);
  });

  it("hides the retry button when a retry makes no sense", async () => {
    const screen = await render(
      <MantineProvider>
        <ErrorState
          title="Не удалось загрузить набор"
          view={notFound}
          onRetry={vi.fn()}
        />
      </MantineProvider>,
    );

    await expect
      .element(screen.getByText("Набор не найден."))
      .toBeInTheDocument();
    expect(
      screen.getByRole("button", { name: "Повторить" }),
    ).not.toBeInTheDocument();
  });
});
