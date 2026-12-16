import { Button, Center, Stack, Text } from "@mantine/core";

import type { ErrorView } from "@/shared/api/errors/errorView";

interface ErrorStateProps {
  /** Что не удалось сделать, например «Не удалось загрузить наборы». */
  title: string;
  view: ErrorView;
  /** Повтор запроса. Кнопка показывается, только если повтор имеет смысл (`view.retryable`). */
  onRetry?: () => void;
}

/**
 * Ошибка запроса прямо на странице: пользователь остаётся где был, под рукой «Повторить».
 * Заменяет одинаковые inline-блоки в страницах. Для действий (мутаций) не подходит - те показываются тостом.
 */
export function ErrorState({ title, view, onRetry }: ErrorStateProps) {
  return (
    <Center h="50vh">
      <Stack gap="xs" align="center" px="md">
        <Text fw={600}>{title}</Text>
        <Text c="dimmed" size="sm" ta="center" maw={480}>
          {view.message}
        </Text>
        {view.retryable && onRetry && (
          <Button variant="light" size="compact-sm" onClick={onRetry}>
            Повторить
          </Button>
        )}
      </Stack>
    </Center>
  );
}
