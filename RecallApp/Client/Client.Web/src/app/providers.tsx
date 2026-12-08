import { MantineProvider } from "@mantine/core";
import { Notifications } from "@mantine/notifications";
import { MutationCache, QueryCache, QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { useState } from "react";

import { handleMutationError, handleQueryError } from "./globalErrors";

/**
 * Корневые провайдеры приложения: тема/компоненты Mantine, хост тостов и кэш удалённых данных.
 * Глобальные обработчики ошибок дают единую реакцию на утрату сессии (запросы и мутации)
 * и общий тост для неудачных мутаций.
 */
export function Providers({ children }: { children: React.ReactNode }) {
  const [queryClient] = useState(
    () =>
      new QueryClient({
        queryCache: new QueryCache({ onError: handleQueryError }),
        mutationCache: new MutationCache({ onError: handleMutationError }),
        defaultOptions: {
          queries: {
            // Данные сессии/профиля не считаем устаревшими между переходами по страницам;
            // явная инвалидация по действиям (вход/выход).
            staleTime: 30_000,
            retry: false,
            refetchOnWindowFocus: false,
          },
        },
      }),
  );

  return (
    <MantineProvider defaultColorScheme="light">
      {/* Тосты выше модалок (их z-index по умолчанию 1000), ниже фатальной модалки. */}
      <Notifications position="top-right" zIndex={2000} limit={5} />
      <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
    </MantineProvider>
  );
}
