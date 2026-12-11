using System.Text.Json;
using System.Text.Json.Serialization;
using Common.Domain;
using ErrorOr;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Sets.Domain;
using Sets.Domain.Elements;

namespace Sets.Infrastructure.Data.Configurations;

/// <summary>
/// Предоставляет конвертеры содержимого элемента: value object в документ JSON столбца <c>payload</c> и обратно.
/// </summary>
/// <remarks>
/// <para>Один конвертер на один тип содержимого. Новый тип элемента - новый документ, новый конвертер
/// и новое правило в конфигурации наследника.</para>
/// <para>Документ хранилища не содержит дискриминатора: тип элемента лежит в соседнем столбце <c>type</c>.</para>
/// <para>Чтение строгое: повреждённый документ или нарушение правил значений роняет чтение сразу.
/// Код доменной ошибки попадает в текст исключения.</para>
/// </remarks>
internal static class PayloadConverters
{
    /// <summary>
    /// Настройки документа хранилища: имена ключей в camelCase.
    /// </summary>
    private static readonly JsonSerializerOptions StoredJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    /// <summary>
    /// Конвертер содержимого элемента "флеш-карточка".
    /// </summary>
    public static readonly ValueConverter<FlashcardPayload, string> FlashcardPayloadConverter = new(
        payload => JsonSerializer.Serialize(FlashcardPayloadDocument.From(payload), StoredJson),
        json => ToFlashcardPayload(json));

    /// <summary>
    /// Конвертер содержимого элемента "ввод текстового ответа".
    /// </summary>
    public static readonly ValueConverter<TextInputPayload, string> TextInputPayloadConverter = new(
        payload => JsonSerializer.Serialize(TextInputPayloadDocument.From(payload), StoredJson),
        json => ToTextInputPayload(json));

    /// <summary>
    /// Конвертер содержимого элемента "ввод числа".
    /// </summary>
    public static readonly ValueConverter<NumberInputPayload, string> NumberInputPayloadConverter = new(
        payload => JsonSerializer.Serialize(NumberInputPayloadDocument.From(payload), StoredJson),
        json => ToNumberInputPayload(json));

    private static FlashcardPayload ToFlashcardPayload(string json)
    {
        var document = Read<FlashcardPayloadDocument>(json);

        // Явно проверяем null: required даёт только факт наличия ключа.
        if (document.Term is null || document.Definition is null)
            throw InvalidStoredPayload(json, "term and definition must not be null");

        var frontImageId = ParseImageId(document.FrontImageId).UnwrapFromDb(json);
        var backImageId = ParseImageId(document.BackImageId).UnwrapFromDb(json);

        return FlashcardPayload.Create(document.Term, document.Definition, frontImageId, backImageId)
            .UnwrapFromDb(json);
    }

    private static TextInputPayload ToTextInputPayload(string json)
    {
        var document = Read<TextInputPayloadDocument>(json);

        // Явно проверяем null: required даёт только факт наличия ключа.
        if (document.Question is null
            || document.AcceptedAnswers is null
            || document.AcceptedAnswers.Any(answer => answer is null))
            throw InvalidStoredPayload(json, "question, acceptedAnswers and their items must not be null");

        var matchingRule = TextInputMatchingRule.IgnoreCase;
        if (document.MatchingRule is not null
            && !TextInputMatchingRuleNames.TryParse(document.MatchingRule, out matchingRule))
            throw InvalidStoredPayload(json, SetsDomainErrors.Element.MatchingRuleInvalid);

        return TextInputPayload.Create(document.Question, document.AcceptedAnswers, matchingRule)
            .UnwrapFromDb(json);
    }

    private static NumberInputPayload ToNumberInputPayload(string json)
    {
        var document = Read<NumberInputPayloadDocument>(json);

        // Явно проверяем null: required даёт только факт наличия ключа.
        if (document.Question is null || document.Tolerance is null)
            throw InvalidStoredPayload(json, "question and tolerance must not be null");

        var toleranceType = ToleranceType.Absolute;
        if (document.Tolerance.Type is not null
            && !ToleranceTypeNames.TryParse(document.Tolerance.Type, out toleranceType))
            throw InvalidStoredPayload(json, SetsDomainErrors.Element.ToleranceTypeInvalid);

        return NumberInputPayload.Create(document.Question, document.Value, toleranceType, document.Tolerance.Value ?? 0m)
            .UnwrapFromDb(json);
    }

    /// <summary>
    /// Читает документ из столбца: отсутствие или нарушение формы - исключение.
    /// </summary>
    private static TDocument Read<TDocument>(string json)
        where TDocument : class
    {
        try
        {
            return JsonSerializer.Deserialize<TDocument>(json, StoredJson)
                ?? throw InvalidStoredPayload(json, "document is null");
        }
        catch (JsonException exception)
        {
            throw InvalidStoredPayload(json, exception.Message);
        }
    }

    /// <summary>
    /// Разбирает необязательный идентификатор изображения: отсутствие значения равнозначно отсутствию поля.
    /// </summary>
    private static ErrorOr<Guid?> ParseImageId(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return (Guid?)null;

        return Guid.TryParse(value, out var mediaId)
            ? mediaId
            : SetsDomainErrors.Element.ImageInvalid;
    }

    private static InvalidOperationException InvalidStoredPayload(string json, Error error) =>
        InvalidStoredPayload(json, $"{error.Code}: {error.Description}");

    private static InvalidOperationException InvalidStoredPayload(string json, string reason) =>
        new($"Corrupted data in DB for element payload. Context: '{json}'. Errors: [{reason}]");
}

/// <summary>
/// Представляет форму JSON-документа содержимого флеш-карточки в столбце <c>payload</c>.
/// </summary>
/// <remarks>
/// <c>required</c>: отсутствие ключа в документе - ошибка десериализации.
/// Идентификаторы изображений хранятся строками, чтобы отсутствие изображения выражалось <see langword="null"/>.
/// </remarks>
internal sealed record FlashcardPayloadDocument
{
    /// <summary>Термин - лицевая сторона.</summary>
    public required string? Term { get; init; }

    /// <summary>Определение - оборотная сторона.</summary>
    public required string? Definition { get; init; }

    /// <summary>Строковый идентификатор изображения лицевой стороны.</summary>
    public string? FrontImageId { get; init; }

    /// <summary>Строковый идентификатор изображения оборотной стороны.</summary>
    public string? BackImageId { get; init; }

    /// <summary>
    /// Собирает документ из содержимого карточки.
    /// </summary>
    /// <param name="payload">Содержимое карточки.</param>
    /// <returns>Документ для столбца <c>payload</c>.</returns>
    public static FlashcardPayloadDocument From(FlashcardPayload payload) => new()
    {
        Term = payload.Term.Value,
        Definition = payload.Definition.Value,
        FrontImageId = payload.FrontImageId?.ToString(),
        BackImageId = payload.BackImageId?.ToString(),
    };
}

/// <summary>
/// Представляет форму JSON-документа содержимого элемента "ввод текстового ответа" в столбце <c>payload</c>.
/// </summary>
/// <remarks>
/// <c>required</c>: отсутствие ключа в документе - ошибка десериализации.
/// System.Text.Json (net8.0) не проверяет nullable-аннотации, поэтому свойства объявлены nullable
/// и <see langword="null"/> проверяет конвертер.
/// </remarks>
internal sealed record TextInputPayloadDocument
{
    /// <summary>Вопрос.</summary>
    public required string? Question { get; init; }

    /// <summary>Эталоны: массив строк.</summary>
    public required string[]? AcceptedAnswers { get; init; }

    /// <summary>Имя правила сверки.</summary>
    public string? MatchingRule { get; init; }

    /// <summary>
    /// Собирает документ из содержимого элемента.
    /// </summary>
    /// <param name="payload">Содержимое элемента.</param>
    /// <returns>Документ для столбца <c>payload</c>.</returns>
    public static TextInputPayloadDocument From(TextInputPayload payload) => new()
    {
        Question = payload.Question.Value,
        AcceptedAnswers = payload.AcceptedAnswers.Select(answer => answer.Value).ToArray(),
        MatchingRule = payload.MatchingRule.ToContractValue(),
    };
}

/// <summary>
/// Представляет форму JSON-документа содержимого элемента "ввод числа" в столбце <c>payload</c>.
/// </summary>
/// <remarks>
/// <c>required</c>: отсутствие ключа в документе - ошибка десериализации.
/// System.Text.Json (net8.0) не проверяет nullable-аннотации, поэтому свойства объявлены nullable
/// и <see langword="null"/> проверяет конвертер. Числа хранятся JSON-числами:
/// строка или иной тип - ошибка десериализации.
/// </remarks>
internal sealed record NumberInputPayloadDocument
{
    /// <summary>Вопрос.</summary>
    public required string? Question { get; init; }

    /// <summary>Эталонное число; <see langword="null"/> - заглушка.</summary>
    public decimal? Value { get; init; }

    /// <summary>Допуск.</summary>
    public required ToleranceDocument? Tolerance { get; init; }

    /// <summary>
    /// Собирает документ из содержимого элемента.
    /// </summary>
    /// <param name="payload">Содержимое элемента.</param>
    /// <returns>Документ для столбца <c>payload</c>.</returns>
    public static NumberInputPayloadDocument From(NumberInputPayload payload) => new()
    {
        Question = payload.Question.Value,
        Value = payload.Value?.Value,
        Tolerance = ToleranceDocument.From(payload.Tolerance),
    };
}

/// <summary>
/// Представляет форму JSON-документа допуска в содержимом элемента "ввод числа".
/// </summary>
internal sealed record ToleranceDocument
{
    /// <summary>Имя вида допуска.</summary>
    public required string? Type { get; init; }

    /// <summary>Значение допуска; отсутствие - ноль.</summary>
    public decimal? Value { get; init; }

    /// <summary>
    /// Собирает документ из доменного значения.
    /// </summary>
    /// <param name="tolerance">Допуск.</param>
    /// <returns>Документ допуска.</returns>
    public static ToleranceDocument From(Tolerance tolerance) => new()
    {
        Type = tolerance.Type.ToContractValue(),
        Value = tolerance.Value,
    };
}
