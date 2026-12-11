using ErrorOr;
using Sets.Domain.Elements;
using Sets.Domain.Sets;

namespace Sets.Domain;

/// <summary>
/// Предоставляет каталог доменных ошибок модуля наборов.
/// </summary>
/// <remarks>
/// <para>Код ошибки является частью контракта для клиента (ADR 0038)
/// и имеет формат <c>Сущность.Правило</c>: по нему выбирается текст для пользователя.
/// Описание ошибки предназначено для логов и в интерфейс не попадает.
/// Метаданные используются в логах и внутренних обработчиках;
/// в ответ ProblemDetails сейчас уходит только <c>target</c>.</para>
/// <para>Ошибки сгруппированы по агрегатам. Коды, которые в интерфейс не попадают
/// (нарушения, найденные при чтении из БД), уходят только в текст исключения
/// из <c>UnwrapFromDb</c> и дальше - в лог.</para>
/// </remarks>
public static class SetsDomainErrors
{
    /// <summary>
    /// Определяет ошибки агрегата набора.
    /// </summary>
    public static class Set
    {
        /// <summary>
        /// Набора нет либо он принадлежит другому пользователю.
        /// </summary>
        public static readonly Error NotFound = Error.NotFound(
            code: "Set.NotFound",
            description: "Set does not exist or is not owned by the current user.");

        /// <summary>
        /// Идентификатор набора пуст.
        /// </summary>
        /// <remarks>Приходит из маршрута или тела запроса как нулевой <see cref="Guid"/>.</remarks>
        public static readonly Error IdInvalid = Error.Validation(
            code: "Set.IdInvalid",
            description: "Set identifier must not be empty.");

        /// <summary>
        /// Личность не сопоставлена доменной строке.
        /// </summary>
        /// <remarks>JIT-провижининг не выполнен (ADR 0020).</remarks>
        public static readonly Error UserUnresolved = Error.Unauthorized(
            code: "Set.UserUnresolved",
            description: "Domain user is not resolved for the current request.");

        /// <summary>
        /// Название набора не задано или состоит из пробелов.
        /// </summary>
        public static readonly Error TitleRequired = Error.Validation(
            code: "Set.TitleRequired",
            description: "Title must not be empty.",
            metadata: new Dictionary<string, object> { ["target"] = "set.title" });

        /// <summary>
        /// Создаёт ошибку превышения максимальной допустимой длины названия набора.
        /// </summary>
        /// <param name="length">Фактическая длина после нормализации.</param>
        /// <returns>
        /// Ошибка валидации с кодом <c>Set.TitleTooLong</c>
        /// и фактической и максимальной длиной в метаданных.
        /// </returns>
        public static Error TitleTooLong(int length) => Error.Validation(
            code: "Set.TitleTooLong",
            description: $"Title length {length} exceeds limit {SetConstraints.TitleMaxLength}.",
            metadata: new Dictionary<string, object>
            {
                ["target"] = "set.title",
                ["length"] = length,
                ["max"] = SetConstraints.TitleMaxLength,
            });

        /// <summary>
        /// Сохранённое описание набора не является допустимым значением.
        /// </summary>
        /// <remarks>В интерфейс не попадает: проверяется только при чтении из БД.</remarks>
        public static readonly Error DescriptionInvalid = Error.Validation(
            code: "Set.DescriptionInvalid",
            description: "Stored description is not a valid value.",
            metadata: new Dictionary<string, object> { ["target"] = "set.description" });

        /// <summary>
        /// Создаёт ошибку превышения максимальной допустимой длины для описания набора.
        /// </summary>
        /// <param name="length">Фактическая длина после нормализации.</param>
        /// <returns>
        /// Ошибка валидации с кодом <c>Set.DescriptionTooLong</c>
        /// и фактической и максимальной длиной в метаданных.
        /// </returns>
        public static Error DescriptionTooLong(int length) => Error.Validation(
            code: "Set.DescriptionTooLong",
            description: $"Description length {length} exceeds limit {SetConstraints.DescriptionMaxLength}.",
            metadata: new Dictionary<string, object>
            {
                ["target"] = "set.description",
                ["length"] = length,
                ["max"] = SetConstraints.DescriptionMaxLength,
            });

        /// <summary>
        /// Создаёт ошибку превышения максимального числа элементов набора.
        /// </summary>
        /// <param name="max">Максимальное число активных элементов.</param>
        /// <returns>
        /// Ошибка конфликта с кодом <c>Set.ElementLimitReached</c> и пределом в метаданных.
        /// </returns>
        public static Error ElementLimitReached(int max) => Error.Conflict(
            code: "Set.ElementLimitReached",
            description: $"Set cannot contain more than {max} elements.",
            metadata: new Dictionary<string, object> { ["target"] = "body", ["max"] = max });

        /// <summary>
        /// Набор изменён с момента, прочитанного клиентом.
        /// </summary>
        /// <remarks>
        /// Переданный клиентом <c>updatedAt</c> меньше сохранённого, либо токен конкурентности
        /// увидел параллельное сохранение.
        /// </remarks>
        public static readonly Error StaleVersion = Error.Conflict(
            code: "Set.StaleVersion",
            description: "Set was changed after the version known to the client.",
            metadata: new Dictionary<string, object> { ["target"] = "body.updatedAt" });

        /// <summary>
        /// Тело запроса не разбирается: это не JSON или не соответствует схеме запроса.
        /// </summary>
        public static readonly Error PayloadInvalid = Error.Validation(
            code: "Set.PayloadInvalid",
            description: "Request body must be valid JSON matching the request schema.",
            metadata: new Dictionary<string, object> { ["target"] = "body" });

        /// <summary>
        /// Курсор постраничной выдачи наборов не разбирается.
        /// </summary>
        public static readonly Error CursorInvalid = Error.Validation(
            code: "Set.CursorInvalid",
            description: "Cursor is malformed or has an unknown format.",
            metadata: new Dictionary<string, object> { ["target"] = "query.cursor" });

        /// <summary>
        /// Создаёт ошибку размера страницы вне допустимого диапазона.
        /// </summary>
        /// <param name="pageSize">Запрошенный размер страницы.</param>
        /// <returns>
        /// Ошибка валидации с кодом <c>Set.PageSizeInvalid</c>
        /// и запрошенным, минимальным и максимальным размером в метаданных.
        /// </returns>
        public static Error PageSizeInvalid(int pageSize) => Error.Validation(
            code: "Set.PageSizeInvalid",
            description: $"Page size {pageSize} is outside the allowed range {SetPaginationConstraints.MinPageSize}..{SetPaginationConstraints.MaxPageSize}.",
            metadata: new Dictionary<string, object>
            {
                ["target"] = "query.pageSize",
                ["pageSize"] = pageSize,
                ["min"] = SetPaginationConstraints.MinPageSize,
                ["max"] = SetPaginationConstraints.MaxPageSize,
            });
    }

    /// <summary>
    /// Определяет ошибки агрегата элемента.
    /// </summary>
    public static class Element
    {
        /// <summary>
        /// Элемента нет или он принадлежит чужому набору.
        /// </summary>
        public static readonly Error NotFound = Error.NotFound(
            code: "Element.NotFound",
            description: "Element does not exist or is not accessible to the current user.");

        /// <summary>
        /// Идентификатор элемента пуст.
        /// </summary>
        /// <remarks>Приходит из маршрута или тела запроса как нулевой <see cref="Guid"/>.</remarks>
        public static readonly Error IdInvalid = Error.Validation(
            code: "Element.IdInvalid",
            description: "Element identifier must not be empty.");

        /// <summary>
        /// Тело запроса не соответствует схеме типа элемента.
        /// </summary>
        /// <remarks>Неверный JSON или тип значения поля. Пустые значения схема допускает - их проверяет тип элемента.</remarks>
        public static readonly Error PayloadInvalid = Error.Validation(
            code: "Element.PayloadInvalid",
            description: "Request body must match the element type schema.",
            metadata: new Dictionary<string, object> { ["target"] = "element.payload" });

        /// <summary>
        /// Позиция элемента не задана.
        /// </summary>
        /// <remarks>В интерфейс не попадает: проверяется только при чтении из БД.</remarks>
        public static readonly Error PositionRequired = Error.Validation(
            code: "Element.PositionRequired",
            description: "Element position must not be empty.",
            metadata: new Dictionary<string, object> { ["target"] = "element.position" });

        /// <summary>
        /// Тип элемента в адресе не совпадает с типом сохранённого элемента.
        /// </summary>
        /// <remarks>Элемент с таким идентификатором есть, но другого типа.</remarks>
        public static readonly Error TypeMismatch = Error.NotFound(
            code: "Element.TypeMismatch",
            description: "Element exists but its type does not match the route type.");

        /// <summary>
        /// Элемент изменён с момента, прочитанного клиентом.
        /// </summary>
        /// <remarks>
        /// Переданный <c>updatedAt</c> меньше сохранённого либо токен конкурентности
        /// увидел параллельное сохранение.
        /// </remarks>
        public static readonly Error StaleVersion = Error.Conflict(
            code: "Element.StaleVersion",
            description: "Element was changed after the version known to the client.",
            metadata: new Dictionary<string, object> { ["target"] = "body.updatedAt" });

        /// <summary>
        /// Ссылка на изображение не является корректным идентификатором файла.
        /// </summary>
        public static readonly Error ImageInvalid = Error.Validation(
            code: "Element.ImageInvalid",
            description: "Image reference must be a non-empty file identifier.",
            metadata: new Dictionary<string, object> { ["target"] = "element.payload" });

        /// <summary>
        /// Создаёт ошибку превышения допустимой длины термина.
        /// </summary>
        /// <param name="length">Фактическая длина после нормализации.</param>
        /// <returns>Ошибка валидации с кодом <c>Element.TermTooLong</c>
        /// и фактической и максимальной длиной в метаданных.</returns>
        public static Error TermTooLong(int length) => Error.Validation(
            code: "Element.TermTooLong",
            description: $"Term length {length} exceeds limit {ElementConstraints.TermMaxLength}.",
            metadata: new Dictionary<string, object>
            {
                ["target"] = "element.payload.term",
                ["length"] = length,
                ["max"] = ElementConstraints.TermMaxLength,
            });

        /// <summary>
        /// Создаёт ошибку превышения допустимой длины определения.
        /// </summary>
        /// <param name="length">Фактическая длина после нормализации.</param>
        /// <returns>Ошибка валидации с кодом <c>Element.DefinitionTooLong</c>
        /// и фактической и максимальной длиной в метаданных.</returns>
        public static Error DefinitionTooLong(int length) => Error.Validation(
            code: "Element.DefinitionTooLong",
            description: $"Definition length {length} exceeds limit {ElementConstraints.DefinitionMaxLength}.",
            metadata: new Dictionary<string, object>
            {
                ["target"] = "element.payload.definition",
                ["length"] = length,
                ["max"] = ElementConstraints.DefinitionMaxLength,
            });

        /// <summary>
        /// Создаёт ошибку превышения допустимой длины вопроса.
        /// </summary>
        /// <param name="length">Фактическая длина после нормализации.</param>
        /// <returns>Ошибка валидации с кодом <c>Element.QuestionTooLong</c>
        /// и фактической и максимальной длиной в метаданных.</returns>
        public static Error QuestionTooLong(int length) => Error.Validation(
            code: "Element.QuestionTooLong",
            description: $"Question length {length} exceeds limit {ElementConstraints.QuestionMaxLength}.",
            metadata: new Dictionary<string, object>
            {
                ["target"] = "element.payload.question",
                ["length"] = length,
                ["max"] = ElementConstraints.QuestionMaxLength,
            });

        /// <summary>
        /// Создаёт ошибку числа эталонов вне допустимого диапазона.
        /// </summary>
        /// <param name="count">Фактическое число эталонов.</param>
        /// <returns>Ошибка валидации с кодом <c>Element.AnswerCountInvalid</c>
        /// и фактическим, минимальным и максимальным числом в метаданных.</returns>
        public static Error AnswerCountInvalid(int count) => Error.Validation(
            code: "Element.AnswerCountInvalid",
            description: $"Accepted answers count {count} is outside the allowed range {ElementConstraints.MinAcceptedAnswers}..{ElementConstraints.MaxAcceptedAnswers}.",
            metadata: new Dictionary<string, object>
            {
                ["target"] = "element.payload.acceptedAnswers",
                ["count"] = count,
                ["min"] = ElementConstraints.MinAcceptedAnswers,
                ["max"] = ElementConstraints.MaxAcceptedAnswers,
            });

        /// <summary>
        /// Создаёт ошибку превышения допустимой длины эталона.
        /// </summary>
        /// <param name="length">Фактическая длина после нормализации.</param>
        /// <returns>Ошибка валидации с кодом <c>Element.AnswerTooLong</c>
        /// и фактической и максимальной длиной в метаданных.</returns>
        public static Error AnswerTooLong(int length) => Error.Validation(
            code: "Element.AnswerTooLong",
            description: $"Accepted answer length {length} exceeds limit {ElementConstraints.AcceptedAnswerMaxLength}.",
            metadata: new Dictionary<string, object>
            {
                ["target"] = "element.payload.acceptedAnswers",
                ["length"] = length,
                ["max"] = ElementConstraints.AcceptedAnswerMaxLength,
            });

        /// <summary>
        /// Правило сверки неизвестно или не поддерживается в этой версии.
        /// </summary>
        public static readonly Error MatchingRuleInvalid = Error.Validation(
            code: "Element.MatchingRuleInvalid",
            description: "Matching rule must be a known value.",
            metadata: new Dictionary<string, object> { ["target"] = "element.payload.matchingRule" });

        /// <summary>
        /// Создаёт ошибку ответа, который не становится кандидатом: не разбирается как значение своего типа.
        /// </summary>
        /// <remarks>
        /// Ожидаемый ввод на границе прохождения (буквы вместо числа, превышен предел длины),
        /// поэтому это доменная ошибка, а не исключение. Попыткой не считается.
        /// </remarks>
        /// <param name="reason">Причина для логов и отладки.</param>
        /// <returns>Ошибка валидации с кодом <c>Element.AnswerInvalid</c>.</returns>
        public static Error AnswerInvalid(string reason) => Error.Validation(
            code: "Element.AnswerInvalid",
            description: $"Answer cannot become a candidate: {reason}.",
            metadata: new Dictionary<string, object> { ["target"] = "body.answer" });

        /// <summary>
        /// Элемент не имеет эталона, поэтому сверять ответ нельзя.
        /// </summary>
        /// <remarks>Ошибка программиста: вызывающий код не отличил самооцениваемый элемент от проверяемого.</remarks>
        public static readonly Error NotAnswerable = Error.Validation(
            code: "Element.NotAnswerable",
            description: "Element has no reference to check an answer against.",
            metadata: new Dictionary<string, object> { ["target"] = "body" });

        /// <summary>
        /// Создаёт ошибку эталонного числа, не помещающегося в ограничения по цифрам.
        /// </summary>
        /// <param name="integerDigits">Число цифр целой части после нормализации.</param>
        /// <param name="fractionDigits">Число знаков дробной части после нормализации.</param>
        /// <returns>Ошибка валидации с кодом <c>Element.ValueInvalid</c>
        /// и фактическим и максимальным числом цифр в метаданных.</returns>
        public static Error ValueInvalid(int integerDigits, int fractionDigits) => Error.Validation(
            code: "Element.ValueInvalid",
            description: $"Number with {integerDigits} integer and {fractionDigits} fraction digits exceeds limits {ElementConstraints.ValueIntegerDigitsMax}.{ElementConstraints.ValueFractionDigitsMax}.",
            metadata: new Dictionary<string, object>
            {
                ["target"] = "element.payload.value",
                ["integerDigits"] = integerDigits,
                ["fractionDigits"] = fractionDigits,
                ["maxIntegerDigits"] = ElementConstraints.ValueIntegerDigitsMax,
                ["maxFractionDigits"] = ElementConstraints.ValueFractionDigitsMax,
            });

        /// <summary>
        /// Вид допуска неизвестен или не поддерживается в этой версии.
        /// </summary>
        public static readonly Error ToleranceTypeInvalid = Error.Validation(
            code: "Element.ToleranceTypeInvalid",
            description: "Tolerance type must be a known value.",
            metadata: new Dictionary<string, object> { ["target"] = "element.payload.tolerance.type" });

        /// <summary>
        /// Значение допуска отрицательно, не помещается в ограничения по цифрам
        /// либо процентный допуск больше <see cref="ElementConstraints.TolerancePercentMax"/>.
        /// </summary>
        public static readonly Error ToleranceInvalid = Error.Validation(
            code: "Element.ToleranceInvalid",
            description: "Tolerance value must be a non-negative number within limits.",
            metadata: new Dictionary<string, object> { ["target"] = "element.payload.tolerance.value" });

        /// <summary>
        /// Перестановка без соседей: непонятно, куда ставить элемент.
        /// </summary>
        public static readonly Error OrderNeighboursRequired = Error.Validation(
            code: "Element.OrderNeighboursRequired",
            description: "At least one neighbour (previous or next) is required to position the element.",
            metadata: new Dictionary<string, object> { ["target"] = "body" });

        /// <summary>
        /// Создаёт ошибку некорректных соседей при перестановке.
        /// </summary>
        /// <param name="reason">Причина для логов и отладки.</param>
        /// <returns>Ошибка валидации с кодом <c>Element.OrderInvalid</c>.</returns>
        public static Error OrderInvalid(string reason) => Error.Validation(
            code: "Element.OrderInvalid",
            description: $"Order neighbours are invalid: {reason}.",
            metadata: new Dictionary<string, object> { ["target"] = "body" });

        /// <summary>
        /// Создаёт ошибку поиска соседа среди активных элементов набора.
        /// </summary>
        /// <param name="elementId">Идентификатор, которого нет среди активных элементов набора.</param>
        /// <returns>Ошибка валидации с кодом <c>Element.OrderNeighbourNotFound</c>.</returns>
        public static Error OrderNeighbourNotFound(ElementId elementId) => Error.Validation(
            code: "Element.OrderNeighbourNotFound",
            description: $"Neighbour element '{elementId.Value}' is not an active element of this set.",
            metadata: new Dictionary<string, object> { ["target"] = "body" });

        /// <summary>
        /// Курсор пагинации не разбирается или не того формата.
        /// </summary>
        public static readonly Error CursorInvalid = Error.Validation(
            code: "Element.CursorInvalid",
            description: "Cursor is malformed or has an unknown format.",
            metadata: new Dictionary<string, object> { ["target"] = "query.cursor" });

        /// <summary>
        /// Создаёт ошибку размера страницы вне допустимого диапазона.
        /// </summary>
        /// <param name="pageSize">Запрошенный размер страницы.</param>
        /// <returns>Ошибка валидации с кодом <c>Element.PageSizeInvalid</c>
        /// и запрошенным, минимальным и максимальным размером в метаданных.</returns>
        public static Error PageSizeInvalid(int pageSize) => Error.Validation(
            code: "Element.PageSizeInvalid",
            description: $"Page size {pageSize} is outside the allowed range {ElementListConstraints.MinPageSize}..{ElementListConstraints.MaxPageSize}.",
            metadata: new Dictionary<string, object>
            {
                ["target"] = "query.pageSize",
                ["pageSize"] = pageSize,
                ["min"] = ElementListConstraints.MinPageSize,
                ["max"] = ElementListConstraints.MaxPageSize,
            });
    }
}
