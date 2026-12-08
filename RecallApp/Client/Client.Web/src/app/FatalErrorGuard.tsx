import { MantineProvider } from "@mantine/core";
import { Component, useCallback, useEffect, useRef, useState, type ErrorInfo, type ReactNode } from "react";

import { FatalErrorModal } from "./FatalErrorModal";

const defaultReload = () => window.location.reload();

/**
 * Ловит исключения рендера и жизненного цикла поддерева (граница ошибок React).
 * Сам ничего не рисует: ошибка уходит наверх в `FatalErrorGuard`, который показывает модалку.
 */
class RenderErrorBoundary extends Component<
  { children: ReactNode; onFatal: (error: unknown) => void },
  { failed: boolean }
> {
  state = { failed: false };

  static getDerivedStateFromError(): { failed: boolean } {
    return { failed: true };
  }

  componentDidCatch(error: unknown, info: ErrorInfo): void {
    console.error("Unhandled render error", error, info.componentStack);
    this.props.onFatal(error);
  }

  render() {
    return this.state.failed ? null : this.props.children;
  }
}

/**
 * Слушает ошибки вне React: исключения в обработчиках событий (`error`) и забытые
 * промисы (`unhandledrejection`). React их не видит - идёт мимо границ ошибок.
 */
function useFatalErrorListener(onFatal: (error: unknown) => void) {
  const handler = useRef(onFatal);

  useEffect(() => {
    handler.current = onFatal;
  }, [onFatal]);

  useEffect(() => {
    const onError = (event: ErrorEvent) =>
      handler.current(event.error ?? new Error(event.message));
    const onRejection = (event: PromiseRejectionEvent) =>
      handler.current(event.reason);

    window.addEventListener("error", onError);
    window.addEventListener("unhandledrejection", onRejection);
    return () => {
      window.removeEventListener("error", onError);
      window.removeEventListener("unhandledrejection", onRejection);
    };
  }, []);
}

interface FatalErrorGuardProps {
  children: ReactNode;
  /** Перезагрузка по кнопке в модалке; по умолчанию `window.location.reload()`. */
  reload?: () => void;
}

/**
 * Верхний слой обработки ошибок клиента: исключения рендера и необработанные ошибки
 * скрипта останавливают приложение и показывают `FatalErrorModal` с перезагрузкой.
 * Ставится снаружи `Providers`, поэтому модалке нужен собственный `MantineProvider`.
 */
export function FatalErrorGuard({ children, reload = defaultReload }: FatalErrorGuardProps) {
  const [fatal, setFatal] = useState<{ error: unknown } | null>(null);
  const onFatal = useCallback((error: unknown) => setFatal({ error }), []);
  useFatalErrorListener(onFatal);

  if (fatal) {
    return (
      <MantineProvider>
        <FatalErrorModal onReload={reload} />
      </MantineProvider>
    );
  }

  return (
    <RenderErrorBoundary onFatal={onFatal}>{children}</RenderErrorBoundary>
  );
}
