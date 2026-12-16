import { Button, Modal, Stack, Text } from "@mantine/core";

const TITLE = "Что-то пошло не так";
const MESSAGE =
  "Произошла непредвиденная ошибка. Перезагрузите страницу. Если ошибка повторится, обратитесь в техническую поддержку.";
const RELOAD_BUTTON = "Перезагрузить";

interface FatalErrorModalProps {
  /** Обычно `window.location.reload`; отдельным пропом - чтобы проверить в тестах. */
  onReload: () => void;
}

/**
 * Модалка фатальной ошибки: приложение не может продолжить работу, поэтому закрывается
 * только перезагрузкой. Ставится выше всех слоёв интерфейса.
 */
export function FatalErrorModal({ onReload }: FatalErrorModalProps) {
  return (
    <Modal
      opened
      onClose={onReload}
      title={TITLE}
      centered
      withCloseButton={false}
      zIndex={3000}
    >
      <Stack gap="md">
        <Text size="sm">{MESSAGE}</Text>
        <Button onClick={onReload}>{RELOAD_BUTTON}</Button>
      </Stack>
    </Modal>
  );
}
