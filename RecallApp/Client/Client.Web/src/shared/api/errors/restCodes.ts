/**
 * Конфликт версии элемента: в другом окне элемент изменился.
 * Редактор реагирует сам (баннер на карточке), поэтому для его мутаций этот код заглушает глобальный тост.
 */
export const ELEMENT_STALE_VERSION_CODE = "Element.StaleVersion";

/** Конфликт версии набора: глобальный слой показывает текст и обновляет список. */
export const SET_STALE_VERSION_CODE = "Set.StaleVersion";

/**
 * Ответ не стал кандидатом для сверки (не число, превышена длина):
 * проверка на карточке показывает его у поля, поэтому глобальный тост для этого кода заглушён.
 */
export const ELEMENT_ANSWER_INVALID_CODE = "Element.AnswerInvalid";

/**
 * Коды ошибок бэкенда, для которых есть текст на человеческом языке.
 * Ключ - problem.title.
 * Происхождение ошибки приходит отдельно, в problem.source.
 */
export const restCodeMessages: Record<string, string> = {
  // Домен Accounts (коды вида <Сущность>.<Правило>, ADR 0038)
  "User.NotFound": "Профиль не найден.",
  "User.KeycloakSubInvalid":
    "Не удалось определить пользователя. Войдите заново.",
  "User.EmailRequired": "Некорректный email.",
  "User.DisplayNameRequired": "Укажите отображаемое имя.",
  "User.DisplayNameTooLong": "Отображаемое имя слишком длинное.",
  // BFF
  NotAuthenticated: "Требуется вход в аккаунт.",
  SessionExpired: "Сессия истекла. Войдите заново.",
  CsrfFailed:
    "Запрос отклонён проверкой безопасности. Обновите страницу и повторите.",
  // Домен Sets (коды вида <Сущность>.<Правило>, ADR 0038)
  "Set.NotFound": "Набор не найден.",
  "Set.TitleRequired": "Укажите название набора.",
  "Set.TitleTooLong": "Название набора слишком длинное.",
  "Set.DescriptionTooLong": "Описание набора слишком длинное.",
  "Set.StaleVersion":
    "Набор изменён в другом окне. Повторите действие, чтобы перезаписать, или закройте окно, чтобы оставить версию сервера.",
  "Set.ElementLimitReached":
    "В наборе достигнут предел числа элементов (1000). Новые добавить нельзя.",
  "Set.IdInvalid": "Некорректный идентификатор набора.",
  "Set.PayloadInvalid": "Неверный формат запроса.",
  // Домен Sets — элементы
  "Element.NotFound": "Элемент не найден.",
  "Element.TermTooLong": "Термин слишком длинный.",
  "Element.DefinitionTooLong": "Определение слишком длинное.",
  "Element.PayloadInvalid": "Неверный формат содержимого элемента.",
  "Element.TypeMismatch":
    "Тип элемента не совпадает с адресом. Обновите страницу.",
  "Element.IdInvalid": "Некорректный идентификатор элемента.",
  [ELEMENT_STALE_VERSION_CODE]: "Элемент изменён в другом окне.",
  "Element.QuestionTooLong": "Вопрос слишком длинный.",
  "Element.AnswerCountInvalid":
    "У элемента должен быть хотя бы один эталон (не больше девяти).",
  "Element.AnswerTooLong": "Эталон слишком длинный.",
  "Element.MatchingRuleInvalid": "Неизвестное правило сверки ответа.",
  "Element.ValueInvalid":
    "Эталон должен быть числом: до 9 цифр до запятой и до 4 после.",
  "Element.ToleranceTypeInvalid": "Неизвестный вид допуска.",
  "Element.ToleranceInvalid": "Допуск должен быть неотрицательным числом.",
  [ELEMENT_ANSWER_INVALID_CODE]:
    "Ответ не принят: число — до 9 цифр до запятой и 4 после, текст — до 49 символов.",
  "Element.NotAnswerable": "Этот элемент проверяется без ввода ответа.",
  "Element.OrderNeighboursRequired":
    "Не удалось определить, куда перенести элемент.",
  "Element.OrderInvalid": "Некорректные соседи для перестановки.",
  "Element.OrderNeighbourNotFound": "Соседний элемент не найден в наборе.",
  // Домен Media
  "Media.NotFound": "Файл не найден.",
  "Media.LinksLimitExceeded": "Слишком много изображений в запросе.",
  "Media.NotReady": "Файл ещё обрабатывается.",
  "Media.InUse": "Файл используется и не может быть удалён.",
  "Media.UploadExpired": "Время загрузки истекло. Попробуйте снова.",
  "Media.ObjectMissing": "Файл не был загружен. Попробуйте снова.",
  "Media.ContentTypeUnsupported": "Поддерживаются только PNG, JPEG или WebP.",
  "Media.FileTooLarge": "Файл слишком большой (до 10 МБ).",
  "Media.InvalidFormat": "Не удалось распознать изображение.",
  "Media.UnsupportedAnimation": "Анимированные изображения не поддерживаются.",
  "Media.ResolutionTooLarge": "Слишком большое разрешение изображения.",
  "Media.ImageCorrupt": "Изображение повреждено.",
  "Media.PendingLimitReached":
    "Слишком много незавершённых загрузок. Подождите немного.",
  "Media.UserUnresolved": "Не удалось определить пользователя.",
  // Идемпотентность POST-создания (общий заголовок Idempotency-Key)
  "Idempotency.KeyRequired": "Запрос не прошёл проверку повторной отправки.",
  "Idempotency.KeyInvalid": "Запрос не прошёл проверку повторной отправки.",
  "Idempotency.KeyReused":
    "Этот запрос уже был выполнен с другим содержимым. Обновите страницу.",
};

/** Возвращает текст для известного кода ошибки; null - код неизвестен, нужен fallback. */
export function restCodeMessage(code: string | undefined): string | null {
  if (!code) return null;
  return restCodeMessages[code] ?? null;
}
