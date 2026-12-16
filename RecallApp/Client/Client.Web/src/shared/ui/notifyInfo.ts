import { notifications } from "@mantine/notifications";

/**
 * Информационное сообщение: не ошибка, но пользователь должен его заметить.
 * Пример: элемент удалён в другом окне, пока был открыт редактор.
 */
export function notifyInfo(message: string): void {
  notifications.show({ message, autoClose: 6000 });
}
