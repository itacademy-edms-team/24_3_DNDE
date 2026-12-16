using System.Text.Json;
using System.Text.Json.Serialization;
using ErrorOr;
using Sets.Domain;
using Sets.Domain.Elements;

namespace Sets.Application.Elements;

/// <summary>
/// Представляет содержимое флеш-карточки в теле HTTP-запроса.
/// </summary>
/// <param name="Term">Термин; отсутствие ключа, <see langword="null"/> или пустая строка - заглушка.</param>
/// <param name="Definition">Определение; отсутствие ключа, <see langword="null"/> или пустая строка - заглушка.</param>
/// <param name="FrontImageId">Идентификатор изображения лицевой стороны; <see langword="null"/> - без изображения.</param>
/// <param name="BackImageId">Идентификатор изображения оборотной стороны; <see langword="null"/> - без изображения.</param>
public sealed record FlashcardContentRequest(
    string? Term,
    string? Definition,
    Guid? FrontImageId,
    Guid? BackImageId)
{
    /// <summary>
    /// Проверяет схему запроса и создаёт содержимое флеш-карточки.
    /// </summary>
    /// <remarks>
    /// Схема у карточки свободная: любые отсутствующие текстовые значения превращаются в пустую строку,
    /// поэтому граница здесь ничего не отклоняет сама - все проверки делает фабрика содержимого.
    /// </remarks>
    /// <returns>
    /// Содержимое карточки либо ошибки фабрики содержимого:
    /// <see cref="SetsDomainErrors.Element.TermTooLong"/>, <see cref="SetsDomainErrors.Element.DefinitionTooLong"/>,
    /// <see cref="SetsDomainErrors.Element.ImageInvalid"/>.
    /// </returns>
    public ErrorOr<FlashcardPayload> ToPayload() =>
        FlashcardPayload.Create(Term ?? "", Definition ?? "", FrontImageId, BackImageId);
}

/// <summary>
/// Представляет тело запроса на полную замену содержимого флеш-карточки.
/// </summary>
/// <param name="Term">Новый термин; пустая строка допустима - заглушка.</param>
/// <param name="Definition">Новое определение; пустая строка допустима - заглушка.</param>
/// <param name="FrontImageId">Идентификатор изображения лицевой стороны; <see langword="null"/> - без изображения.</param>
/// <param name="BackImageId">Идентификатор изображения оборотной стороны; <see langword="null"/> - без изображения.</param>
/// <param name="UpdatedAt">Момент последнего изменения в UTC, прочитанный клиентом;
/// <see langword="null"/> - проверка версии не нужна.</param>
public sealed record UpdateFlashcardRequest(
    string? Term,
    string? Definition,
    Guid? FrontImageId,
    Guid? BackImageId,
    DateTimeOffset? UpdatedAt)
{
    /// <summary>
    /// Возвращает содержимое карточки из тела запроса в форме, пригодной для команды.
    /// </summary>
    public FlashcardContentRequest Content => new(Term, Definition, FrontImageId, BackImageId);
}

/// <summary>
/// Представляет содержимое элемента "ввод текстового ответа" в теле HTTP-запроса.
/// </summary>
/// <param name="Question">Вопрос; пустая строка допустима - заглушка.</param>
/// <param name="AcceptedAnswers">Эталоны: от 1 до 9 строк; пустая строка допустима - заглушка.</param>
/// <param name="MatchingRule">Имя правила сверки; отсутствие - правило по умолчанию.</param>
public sealed record TextInputContentRequest(
    string? Question,
    string[]? AcceptedAnswers,
    string? MatchingRule)
{
    /// <summary>
    /// Проверяет схему запроса и создаёт содержимое элемента "ввод текстового ответа".
    /// </summary>
    /// <remarks>
    /// Схема обязательна: ключи <c>question</c> и <c>acceptedAnswers</c> должны быть на месте,
    /// а элементы массива - строками. Нарушение схемы - <see cref="SetsDomainErrors.Element.PayloadInvalid"/>,
    /// а не ошибка значения: элемент с такой схемой создать нельзя даже заглушкой.
    /// </remarks>
    /// <returns>
    /// Содержимое элемента либо ошибки:
    /// <see cref="SetsDomainErrors.Element.PayloadInvalid"/>, <see cref="SetsDomainErrors.Element.MatchingRuleInvalid"/>,
    /// <see cref="SetsDomainErrors.Element.QuestionTooLong"/>, <see cref="SetsDomainErrors.Element.AnswerCountInvalid"/>,
    /// <see cref="SetsDomainErrors.Element.AnswerTooLong"/>.
    /// </returns>
    public ErrorOr<TextInputPayload> ToPayload()
    {
        if (Question is null || AcceptedAnswers is null || AcceptedAnswers.Any(answer => answer is null))
            return SetsDomainErrors.Element.PayloadInvalid;

        var matchingRule = TextInputMatchingRule.IgnoreCase;
        if (MatchingRule is not null && !TextInputMatchingRuleNames.TryParse(MatchingRule, out matchingRule))
            return SetsDomainErrors.Element.MatchingRuleInvalid;

        return TextInputPayload.Create(Question, AcceptedAnswers, matchingRule);
    }
}

/// <summary>
/// Представляет тело запроса на полную замену содержимого элемента "ввод текстового ответа".
/// </summary>
/// <param name="Question">Новый вопрос; пустая строка допустима - заглушка.</param>
/// <param name="AcceptedAnswers">Новые эталоны: от 1 до 9 строк; пустая строка допустима - заглушка.</param>
/// <param name="MatchingRule">Имя правила сверки; отсутствие - правило по умолчанию.</param>
/// <param name="UpdatedAt">Момент последнего изменения в UTC, прочитанный клиентом;
/// <see langword="null"/> - проверка версии не нужна.</param>
public sealed record UpdateTextInputRequest(
    string? Question,
    string[]? AcceptedAnswers,
    string? MatchingRule,
    DateTimeOffset? UpdatedAt)
{
    /// <summary>
    /// Возвращает содержимое элемента из тела запроса в форме, пригодной для команды.
    /// </summary>
    public TextInputContentRequest Content => new(Question, AcceptedAnswers, MatchingRule);
}

/// <summary>
/// Представляет допуск элемента "ввод числа" в теле HTTP-запроса.
/// </summary>
/// <param name="Type">Имя вида допуска; отсутствие - вид по умолчанию.</param>
/// <param name="Value">Значение допуска - JSON-число; отсутствие или <see langword="null"/> - ноль,
/// то есть только точное совпадение.</param>
public sealed record ToleranceRequest(
    string? Type,
    [property: JsonConverter(typeof(StrictDecimalJsonConverter))] decimal? Value);

/// <summary>
/// Представляет содержимое элемента "ввод числа" в теле HTTP-запроса.
/// </summary>
/// <param name="Question">Вопрос; пустая строка допустима - заглушка.</param>
/// <param name="Value">Эталонное число - JSON-число; отсутствие ключа или <see langword="null"/> - заглушка.</param>
/// <param name="Tolerance">Допуск; отсутствие - абсолютный с нулём, то есть только точное совпадение.</param>
public sealed record NumberInputContentRequest(
    string? Question,
    [property: JsonConverter(typeof(StrictDecimalJsonConverter))] decimal? Value,
    ToleranceRequest? Tolerance)
{
    /// <summary>
    /// Проверяет схему запроса и создаёт содержимое элемента "ввод числа".
    /// </summary>
    /// <remarks>
    /// Схема обязательна: ключ <c>question</c> должен быть на месте, а числа - быть JSON-числами
    /// (иначе тело не разбирается и раньше - на HTTP-слое).
    /// Нарушение схемы - <see cref="SetsDomainErrors.Element.PayloadInvalid"/>,
    /// а не ошибка значения: элемент с такой схемой создать нельзя даже заглушкой.
    /// </remarks>
    /// <returns>
    /// Содержимое элемента либо ошибки:
    /// <see cref="SetsDomainErrors.Element.PayloadInvalid"/>, <see cref="SetsDomainErrors.Element.QuestionTooLong"/>,
    /// <see cref="SetsDomainErrors.Element.ValueInvalid"/>, <see cref="SetsDomainErrors.Element.ToleranceTypeInvalid"/>,
    /// <see cref="SetsDomainErrors.Element.ToleranceInvalid"/>.
    /// </returns>
    public ErrorOr<NumberInputPayload> ToPayload()
    {
        if (Question is null)
            return SetsDomainErrors.Element.PayloadInvalid;

        var toleranceType = ToleranceType.Absolute;
        var toleranceValue = 0m;

        if (Tolerance is not null)
        {
            if (Tolerance.Type is not null && !ToleranceTypeNames.TryParse(Tolerance.Type, out toleranceType))
                return SetsDomainErrors.Element.ToleranceTypeInvalid;

            toleranceValue = Tolerance.Value ?? 0m;
        }

        return NumberInputPayload.Create(Question, Value, toleranceType, toleranceValue);
    }
}

/// <summary>
/// Представляет тело запроса на полную замену содержимого элемента "ввод числа".
/// </summary>
/// <param name="Question">Новый вопрос; пустая строка допустима - заглушка.</param>
/// <param name="Value">Новое эталонное число - JSON-число; <see langword="null"/> - заглушка.</param>
/// <param name="Tolerance">Новый допуск; отсутствие - абсолютный с нулём, то есть только точное совпадение.</param>
/// <param name="UpdatedAt">Момент последнего изменения в UTC, прочитанный клиентом;
/// <see langword="null"/> - проверка версии не нужна.</param>
public sealed record UpdateNumberInputRequest(
    string? Question,
    [property: JsonConverter(typeof(StrictDecimalJsonConverter))] decimal? Value,
    ToleranceRequest? Tolerance,
    DateTimeOffset? UpdatedAt)
{
    /// <summary>
    /// Возвращает содержимое элемента из тела запроса в форме, пригодной для команды.
    /// </summary>
    public NumberInputContentRequest Content => new(Question, Value, Tolerance);
}

/// <summary>
/// Представляет тело запроса на проверку ответа в предпросмотре.
/// </summary>
/// <param name="Answer">Ответ как JSON-значение; отсутствие ключа - пустой ответ.</param>
/// <remarks>Значение сырое: элемент сам знает схему ответа своего типа, общий маршрут её не описывает.</remarks>
public sealed record CheckElementAnswerRequest(JsonElement? Answer);

/// <summary>
/// Представляет тело запроса на удаление элемента.
/// </summary>
/// <param name="UpdatedAt">Момент последнего изменения в UTC, прочитанный клиентом;
/// <see langword="null"/> - проверка версии не нужна.</param>
public sealed record DeleteElementRequest(DateTimeOffset? UpdatedAt);

/// <summary>
/// Представляет тело запроса на перемещение элемента.
/// </summary>
/// <param name="PreviousId">Сосед перед элементом; <see langword="null"/> - начало набора.</param>
/// <param name="NextId">Сосед после элемента; <see langword="null"/> - конец набора.</param>
/// <remarks>
/// Хотя бы один сосед обязателен: без них непонятно, куда ставить элемент.
/// </remarks>
public sealed record MoveElementRequest(Guid? PreviousId, Guid? NextId);
