using System.Text.Json;
using System.Text.Json.Serialization;
using ErrorOr;

namespace Sets.Domain.Elements;

/// <summary>
/// Предоставляет сериализацию содержимого элемента в JSON и обратно.
/// </summary>
/// <remarks>
/// <para>Один и тот же разбор работает и на чтении из БД, и на приёме тела запроса.</para>
/// <para>Для хранения используется плоский объект с дискриминатором <c>type</c>: EF-конвертер не видит
/// соседний столбец, поэтому тип дублируется внутри документа.</para>
/// <para>В ответе API дискриминатора в payload нет: тип элемента приходит отдельным полем.</para>
/// <para>Схема строгая: наличие и типы ключей проверяет десериализация в документ полей
/// (<see cref="FlashcardPayloadDocument"/>, <see cref="TextInputPayloadDocument"/>), неизвестные ключи
/// не игнорируются. Ошибка формы переводится в коды домена: тело чужого типа -
/// <c>PayloadTypeConflict</c>, любое другое несоответствие схемы - <c>PayloadInvalid</c>.
/// Правила значений (пустота, длины, количество) проверяет разборщик самого типа.</para>
/// </remarks>
public static class ElementPayloadJson
{
    /// <summary>
    /// Обязательные ключи схемы по типу содержимого.
    /// </summary>
    private static readonly Dictionary<ElementType, string[]> RequiredKeys = new()
    {
        [ElementType.Flashcard] = new[] { "term", "definition" },
        [ElementType.TextInput] = new[] { "question", "acceptedAnswers" },
    };

    /// <summary>
    /// Настройки разбора документа полей из тела запроса.
    /// </summary>
    private static readonly JsonSerializerOptions PayloadJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    /// <summary>
    /// Настройки разбора документа из хранилища.
    /// </summary>
    private static readonly JsonSerializerOptions StoredPayloadJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    /// <summary>
    /// Сериализует содержимое для хранения в столбце <c>payload</c>.
    /// </summary>
    /// <param name="payload">Содержимое элемента.</param>
    /// <returns>JSON-объект с дискриминатором <c>type</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Для этого типа содержимого нет ветки сериализации: добавлен новый наследник без правила обработки.
    /// </exception>
    public static string ToStorageJson(ElementPayload payload) => payload switch
    {
        FlashcardPayload flashcard => JsonSerializer.Serialize(new
        {
            type = ElementTypeNames.Flashcard,
            term = flashcard.Term.Value,
            definition = flashcard.Definition.Value,
            frontImageId = flashcard.FrontImageId,
            backImageId = flashcard.BackImageId,
        }),
        TextInputPayload textInput => JsonSerializer.Serialize(new
        {
            type = ElementTypeNames.TextInput,
            question = textInput.Question.Value,
            acceptedAnswers = textInput.AcceptedAnswers.Select(answer => answer.Value).ToArray(),
            matchingRule = textInput.MatchingRule.ToContractValue(),
        }),
        _ => throw new ArgumentOutOfRangeException(nameof(payload), payload.GetType(), "Unknown payload type."),
    };

    /// <summary>
    /// Сериализует содержимое для ответа API.
    /// </summary>
    /// <param name="payload">Содержимое элемента.</param>
    /// <returns>JSON-объект только с полями формата, без дискриминатора.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Для этого типа содержимого нет ветки сериализации: добавлен новый наследник без правила обработки.
    /// </exception>
    public static string ToContractJson(ElementPayload payload) => payload switch
    {
        FlashcardPayload flashcard => JsonSerializer.Serialize(new
        {
            term = flashcard.Term.Value,
            definition = flashcard.Definition.Value,
            frontImageId = flashcard.FrontImageId,
            backImageId = flashcard.BackImageId,
        }),
        TextInputPayload textInput => JsonSerializer.Serialize(new
        {
            question = textInput.Question.Value,
            acceptedAnswers = textInput.AcceptedAnswers.Select(answer => answer.Value).ToArray(),
            matchingRule = textInput.MatchingRule.ToContractValue(),
        }),
        _ => throw new ArgumentOutOfRangeException(nameof(payload), payload.GetType(), "Unknown payload type."),
    };

    /// <summary>
    /// Восстанавливает содержимое из документа в столбце <c>payload</c>.
    /// </summary>
    /// <param name="json">Документ из хранилища.</param>
    /// <returns>Восстановленное содержимое.</returns>
    /// <exception cref="JsonException">
    /// Документ повреждён, не содержит дискриминатора или не проходит проверку полей.
    /// </exception>
    public static ElementPayload FromStorageJson(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        if (!root.TryGetProperty("type", out var typeProperty)
            || !ElementTypeNames.TryParse(typeProperty.GetString(), out var type))
            throw new JsonException("Stored element payload has no known 'type' discriminator.");

        var result = Read(type, root, StoredPayloadJson);
        return result.IsError
            ? throw new JsonException($"Stored element payload is invalid: {result.FirstError.Code}.")
            : result.Value;
    }

    /// <summary>
    /// Создаёт содержимое из JSON-объекта по типу элемента.
    /// </summary>
    /// <param name="type">Тип элемента, определяющий схему полей.</param>
    /// <param name="payload">JSON-объект с полями формата.</param>
    /// <returns>
    /// Содержимое элемента либо ошибка:
    /// <see cref="ElementErrors.TypeUnsupported"/>, <see cref="ElementErrors.PayloadInvalid"/>,
    /// <see cref="ElementErrors.PayloadTypeConflict"/>, <see cref="ElementErrors.TermRequired"/>,
    /// <see cref="ElementErrors.TermTooLong"/>, <see cref="ElementErrors.DefinitionRequired"/>,
    /// <see cref="ElementErrors.DefinitionTooLong"/>, <see cref="ElementErrors.ImageInvalid"/>,
    /// <see cref="ElementErrors.QuestionTooLong"/>, <see cref="ElementErrors.AnswerCountInvalid"/>,
    /// <see cref="ElementErrors.AnswerTooLong"/> или <see cref="ElementErrors.MatchingRuleInvalid"/>.
    /// </returns>
    public static ErrorOr<ElementPayload> Create(ElementType type, JsonElement payload) => Read(type, payload, PayloadJson);

    /// <summary>
    /// Разбирает документ полей по типу элемента с указанными настройками JSON.
    /// </summary>
    private static ErrorOr<ElementPayload> Read(ElementType type, JsonElement payload, JsonSerializerOptions options) => type switch
    {
        ElementType.Flashcard => Read<FlashcardPayloadDocument>(payload, type, options).Then(CreateFlashcard),
        ElementType.TextInput => Read<TextInputPayloadDocument>(payload, type, options).Then(CreateTextInput),
        _ => ElementErrors.TypeUnsupported,
    };

    private static ErrorOr<ElementPayload> CreateFlashcard(FlashcardPayloadDocument document)
    {
        var frontImage = ParseImageId(document.FrontImageId);
        if (frontImage.IsError)
            return frontImage.Errors;

        var backImage = ParseImageId(document.BackImageId);
        if (backImage.IsError)
            return backImage.Errors;

        var result = FlashcardPayload.Create(document.Term, document.Definition, frontImage.Value, backImage.Value);
        return result.IsError ? result.Errors : result.Value;
    }

    private static ErrorOr<ElementPayload> CreateTextInput(TextInputPayloadDocument document)
    {
        // Явно проверяем null, т.к. required даёт только факт наличия поля.
        if (document.Question is null || document.AcceptedAnswers is null)
            return ElementErrors.PayloadInvalid(ElementTypeNames.TextInput);

        var matchingRule = TextInputMatchingRule.IgnoreCase;
        if (document.MatchingRule is not null
            && !TextInputMatchingRuleNames.TryParse(document.MatchingRule, out matchingRule))
            return ElementErrors.MatchingRuleInvalid;

        var result = TextInputPayload.Create(document.Question, document.AcceptedAnswers, matchingRule);
        return result.IsError 
            ? result.Errors 
            : result.Value;
    }

    /// <summary>
    /// Десериализует документ полей по типу элемента.
    /// </summary>
    /// <typeparam name="TDocument">Форма JSON полей формата.</typeparam>
    /// <param name="payload">JSON-объект с полями формата.</param>
    /// <param name="type">Тип элемента, по схеме которого должен быть записан документ.</param>
    /// <param name="options">Настройки JSON: из тела запроса или из хранилища.</param>
    /// <returns>
    /// Документ либо ошибка <see cref="ElementErrors.PayloadInvalid"/>
    /// или <see cref="ElementErrors.PayloadTypeConflict"/>.
    /// </returns>
    /// <remarks>
    /// Наличие обязательных ключей, типы значений и отсутствие чужих ключей проверяет сама десериализация
    /// и сообщает исключением; здесь оно переводится в код домена.
    /// </remarks>
    private static ErrorOr<TDocument> Read<TDocument>(JsonElement payload, ElementType type, JsonSerializerOptions options)
        where TDocument : class
    {
        try
        {
            var document = JsonSerializer.Deserialize<TDocument>(payload.GetRawText(), options);
            if (document is not null)
                return document;
        }
        catch (JsonException)
        {
            // Нарушение схемы: причина уточняется ниже по ключам документа.
        }

        var shape = EnsureShape(payload, type);
        if (shape.IsError)
            return shape.Errors;

        return ElementErrors.PayloadInvalid(type.ToContractValue());
    }

    /// <summary>
    /// Проверяет, что документ - JSON-объект по схеме своего типа.
    /// </summary>
    /// <param name="payload">Документ с полями содержимого.</param>
    /// <param name="type">Тип элемента, по схеме которого должен быть записан документ.</param>
    /// <returns>
    /// Успех либо ошибка <see cref="ElementErrors.PayloadInvalid"/>
    /// или <see cref="ElementErrors.PayloadTypeConflict"/>.
    /// </returns>
    /// <remarks>
    /// Тело с обязательными ключами чужого типа и без ключей своего - конфликт типа;
    /// остальные несоответствия схемы - <c>PayloadInvalid</c>.
    /// </remarks>
    private static ErrorOr<Success> EnsureShape(JsonElement payload, ElementType type)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            return ElementErrors.PayloadInvalid(type.ToContractValue());

        var hasOwnKeys = RequiredKeys[type].Any(key => payload.TryGetProperty(key, out _));
        var hasForeignKeys = RequiredKeys
            .Where(entry => entry.Key != type)
            .SelectMany(entry => entry.Value)
            .Any(key => payload.TryGetProperty(key, out _));

        return hasForeignKeys && !hasOwnKeys 
            ? ElementErrors.PayloadTypeConflict(type) 
            : Result.Success;
    }

    /// <summary>Разбирает необязательный идентификатор изображения: отсутствие значения равнозначно отсутствию поля.</summary>
    private static ErrorOr<Guid?> ParseImageId(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return (Guid?)null;
        
        return Guid.TryParse(value, out var mediaId) 
            ? mediaId 
            : ElementErrors.ImageInvalid;
    }
}
