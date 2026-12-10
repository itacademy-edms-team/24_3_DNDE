import { MantineProvider } from "@mantine/core";
import { DndContext } from "@dnd-kit/core";
import { SortableContext } from "@dnd-kit/sortable";
import { describe, expect, it, vi } from "vitest";
import { render } from "vitest-browser-react";

import {
  ElementCard,
  type EditorCard,
  type ElementConflictActions,
} from "./ElementCard";

const savedCard: EditorCard = {
  id: "e1",
  isDraft: false,
  type: "TextInput",
  payload: {
    question: "Вопрос",
    acceptedAnswers: ["ответ"],
    matchingRule: "ignoreCase",
  },
  updatedAt: "2026-12-10T10:00:00.000000+00:00",
};

async function renderCard(conflict?: ElementConflictActions) {
  return render(
    <MantineProvider>
      <DndContext>
        <SortableContext items={[savedCard.id]}>
          <ElementCard
            card={savedCard}
            index={0}
            total={1}
            onCardChange={() => {}}
            onBlur={() => {}}
            onDelete={() => {}}
            onMoveUp={() => {}}
            onMoveDown={() => {}}
            conflict={conflict}
          />
        </SortableContext>
      </DndContext>
    </MantineProvider>,
  );
}

// Конфликт версий (409 Element.StaleVersion): карточка показывает выбор, а не глобальный тост.
describe("ElementCard version conflict", () => {
  it("has no conflict banner for a saved card without a conflict", async () => {
    const screen = await renderCard();

    await expect
      .element(screen.getByRole("button", { name: "Взять версию сервера" }))
      .not.toBeInTheDocument();
    await expect
      .element(screen.getByRole("button", { name: "Перезаписать" }))
      .not.toBeInTheDocument();
  });

  it("shows the banner and calls the chosen action", async () => {
    const onTakeServer = vi.fn();
    const onOverwrite = vi.fn();
    const screen = await renderCard({
      resolving: null,
      onTakeServer,
      onOverwrite,
    });

    await expect
      .element(screen.getByText("Изменён в другом окне"))
      .toBeInTheDocument();

    await screen.getByRole("button", { name: "Взять версию сервера" }).click();
    expect(onTakeServer).toHaveBeenCalledOnce();
    expect(onOverwrite).not.toHaveBeenCalled();

    await screen.getByRole("button", { name: "Перезаписать" }).click();
    expect(onOverwrite).toHaveBeenCalledOnce();
  });

  it("disables both actions while one of them is running", async () => {
    const screen = await renderCard({
      resolving: "taking",
      onTakeServer: () => {},
      onOverwrite: () => {},
    });

    await expect
      .element(screen.getByRole("button", { name: "Взять версию сервера" }))
      .toBeDisabled();
    await expect
      .element(screen.getByRole("button", { name: "Перезаписать" }))
      .toBeDisabled();
  });
});
