import { apiClient } from "@/shared/api/clients/apiClient";
import type { DeleteSetInput } from "@/features/sets/model/types";

/** Удаление набора (DELETE /api/sets/{id}): мягкое удаление, 204 при успехе; версия - в теле, если передана. */
export async function deleteSet(
  input: DeleteSetInput & { id: string },
): Promise<void> {
  await apiClient.delete(`/sets/${input.id}`, {
    // Пустое тело сервер читает как «версии нет»: шлём тело только с версией.
    ...(input.updatedAt ? { data: { updatedAt: input.updatedAt } } : {}),
  });
}
