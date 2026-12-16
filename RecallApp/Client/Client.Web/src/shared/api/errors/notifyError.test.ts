import { notifications } from "@mantine/notifications";
import { afterEach, describe, expect, it, vi } from "vitest";

import { RestApiError } from "./restApiError";
import { ERROR_TOAST_TITLE, notifyError } from "./notifyError";

describe("notifyError", () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("shows a red toast with the user-facing message for an unknown error", () => {
    const show = vi.spyOn(notifications, "show").mockReturnValue("toast-1");

    expect(notifyError(new Error("всё сломалось"))).toBe(true);

    expect(show).toHaveBeenCalledWith(
      expect.objectContaining({
        color: "red",
        title: ERROR_TOAST_TITLE,
        message: "всё сломалось",
      }),
    );
  });

  it("translates a server code into the toast message", () => {
    const show = vi.spyOn(notifications, "show").mockReturnValue("toast-2");

    notifyError(
      new RestApiError(400, {
        title: "Element.AnswerTooLong",
        status: 400,
      }),
    );

    expect(show).toHaveBeenCalledWith(
      expect.objectContaining({ message: "Эталон слишком длинный." }),
    );
  });

  it("stays silent for field errors: the form shows them next to the fields", () => {
    const show = vi.spyOn(notifications, "show").mockReturnValue("toast-3");

    const shown = notifyError(
      new RestApiError(400, {
        title: "Set.TitleTooLong",
        detail: "Проверьте название",
        status: 400,
        errors: { title: ["Название набора слишком длинное."] },
      }),
    );

    expect(shown).toBe(false);
    expect(show).not.toHaveBeenCalled();
  });

  it("stays silent for a lost session: globalErrors redirects to login instead", () => {
    const show = vi.spyOn(notifications, "show").mockReturnValue("toast-4");

    const shown = notifyError(
      new RestApiError(401, { title: "SessionExpired", status: 401 }),
    );

    expect(shown).toBe(false);
    expect(show).not.toHaveBeenCalled();
  });
});
