using System.Text.Json.Serialization;
using Media.Contracts;
using Sets.Domain.Elements;

namespace Sets.Application.Elements;

/// <summary>
/// Представляет элемент набора в ответе API.
/// </summary>
/// <remarks>
/// <para>Тип передаётся стабильной строкой в свойстве <see cref="Type"/>; состав <c>payload</c> определяется типом.
/// Свойство сериализуется и при записи как базовый тип, и при записи своим типом (так отвечает minimal API),
/// а чтение как базовый тип идёт через <see cref="ElementResponseJsonConverter"/>: он не зависит
/// от позиции поля, поэтому ответ восстанавливается из хранилища идемпотентности (<c>jsonb</c>).</para>
/// <para>Новый тип элемента - новая запись-наследник, ветка в <see cref="From"/> и в конвертере.</para>
/// </remarks>
[JsonConverter(typeof(ElementResponseJsonConverter))]
public abstract record ElementResponse
{
    /// <summary>
    /// Стабильное имя типа элемента - дискриминатор ответа.
    /// </summary>
    public abstract string Type { get; }

    /// <summary>
    /// Идентификатор элемента.
    /// </summary>
    public Guid Id { get; init; }

    /// <summary>
    /// Момент создания в UTC.
    /// </summary>
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>
    /// Момент последнего изменения в UTC.
    /// </summary>
    public DateTimeOffset UpdatedAt { get; init; }

    /// <summary>
    /// Создаёт представление элемента для ответа API.
    /// </summary>
    /// <param name="element">Доменный элемент.</param>
    /// <param name="links">Подписанные ссылки на файлы; <see langword="null"/> - не запрашивались.</param>
    /// <returns>Представление элемента своего типа.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Для этого типа элемента нет правила представления: добавлен новый наследник без ветки здесь.
    /// </exception>
    public static ElementResponse From(
        Element element,
        IReadOnlyDictionary<Guid, MediaFileLinks>? links = null) => element switch
    {
        FlashcardElement card => FlashcardResponse.From(card, links),
        TextInputElement textInput => TextInputResponse.From(textInput),
        NumberInputElement numberInput => NumberInputResponse.From(numberInput),
        _ => throw new ArgumentOutOfRangeException(nameof(element), element.GetType(), "Unknown element type."),
    };
}

/// <summary>
/// Представляет содержимое флеш-карточки в ответе API.
/// </summary>
public sealed record FlashcardPayloadResponse
{
    /// <summary>
    /// Термин.
    /// </summary>
    public string Term { get; init; } = string.Empty;

    /// <summary>
    /// Определение.
    /// </summary>
    public string Definition { get; init; } = string.Empty;

    /// <summary>
    /// Идентификатор изображения лицевой стороны; <see langword="null"/> - без изображения.
    /// </summary>
    public Guid? FrontImageId { get; init; }

    /// <summary>
    /// Идентификатор изображения оборотной стороны; <see langword="null"/> - без изображения.
    /// </summary>
    public Guid? BackImageId { get; init; }

    /// <summary>
    /// Создаёт представление содержимого по доменному значению.
    /// </summary>
    /// <param name="payload">Содержимое карточки.</param>
    /// <returns>Представление содержимого.</returns>
    public static FlashcardPayloadResponse From(FlashcardPayload payload) => new()
    {
        Term = payload.Term.Value,
        Definition = payload.Definition.Value,
        FrontImageId = payload.FrontImageId,
        BackImageId = payload.BackImageId,
    };
}

/// <summary>
/// Представляет флеш-карточку в ответе API.
/// </summary>
public sealed record FlashcardResponse : ElementResponse
{
    /// <inheritdoc />
    public override string Type => ElementTypes.Flashcard;

    /// <summary>
    /// Содержимое карточки.
    /// </summary>
    public FlashcardPayloadResponse Payload { get; init; } = null!;

    /// <summary>
    /// Карта "сторона -> варианты"; <see langword="null"/>, если изображений нет
    /// или ссылки не запрашивались вместе с элементом.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, MediaImageLink>>? Images { get; init; }

    /// <summary>
    /// Создаёт представление карточки для ответа API.
    /// </summary>
    /// <param name="card">Доменная карточка.</param>
    /// <param name="links">Подписанные ссылки на файлы; <see langword="null"/> - не запрашивались.</param>
    /// <returns>Представление карточки.</returns>
    public static FlashcardResponse From(
        FlashcardElement card,
        IReadOnlyDictionary<Guid, MediaFileLinks>? links = null) => new()
    {
        Id = card.Id.Value,
        Payload = FlashcardPayloadResponse.From(card.Payload),
        Images = BuildImages(card.Payload, links),
        CreatedAt = card.Audit.CreatedAt,
        UpdatedAt = card.Audit.UpdatedAt,
    };

    /// <summary>
    /// Собирает карту "сторона -> варианты". Если нет ссылок, то нет и поля, чтобы клиент отличал
    /// отсутствие изображения от неготового файла.
    /// </summary>
    private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, MediaImageLink>>? BuildImages(
        FlashcardPayload payload,
        IReadOnlyDictionary<Guid, MediaFileLinks>? links)
    {
        if (links is null || links.Count == 0)
            return null;

        var images = new Dictionary<string, IReadOnlyDictionary<string, MediaImageLink>>(2);

        AddSlot(images, ElementMediaSlots.Front, payload.FrontImageId, links);
        AddSlot(images, ElementMediaSlots.Back, payload.BackImageId, links);

        return images.Count == 0 ? null : images;
    }

    private static void AddSlot(
        IDictionary<string, IReadOnlyDictionary<string, MediaImageLink>> images,
        string slot,
        Guid? mediaId,
        IReadOnlyDictionary<Guid, MediaFileLinks> links)
    {
        if (mediaId is { } id && links.TryGetValue(id, out var file))
            images[slot] = file.Variants;
    }
}

/// <summary>
/// Представляет содержимое элемента "ввод текстового ответа" в ответе API.
/// </summary>
/// <remarks>
/// Эталоны получает только владелец набора: в прохождении сервер сверяет ответ сам.
/// </remarks>
public sealed record TextInputPayloadResponse
{
    /// <summary>
    /// Вопрос.
    /// </summary>
    public string Question { get; init; } = string.Empty;

    /// <summary>
    /// Эталоны.
    /// </summary>
    public IReadOnlyList<string> AcceptedAnswers { get; init; } = [];

    /// <summary>
    /// Имя правила сверки.
    /// </summary>
    public string MatchingRule { get; init; } = string.Empty;

    /// <summary>
    /// Создаёт представление содержимого по доменному значению.
    /// </summary>
    /// <param name="payload">Содержимое элемента.</param>
    /// <returns>Представление содержимого.</returns>
    public static TextInputPayloadResponse From(TextInputPayload payload) => new()
    {
        Question = payload.Question.Value,
        AcceptedAnswers = payload.AcceptedAnswers.Select(answer => answer.Value).ToArray(),
        MatchingRule = payload.MatchingRule.ToContractValue(),
    };
}

/// <summary>
/// Представляет элемент "ввод текстового ответа" в ответе API.
/// </summary>
public sealed record TextInputResponse : ElementResponse
{
    /// <inheritdoc />
    public override string Type => ElementTypes.TextInput;

    /// <summary>
    /// Содержимое элемента.
    /// </summary>
    public TextInputPayloadResponse Payload { get; init; } = null!;

    /// <summary>
    /// Создаёт представление элемента для ответа API.
    /// </summary>
    /// <param name="textInput">Доменный элемент.</param>
    /// <returns>Представление элемента.</returns>
    public static TextInputResponse From(TextInputElement textInput) => new()
    {
        Id = textInput.Id.Value,
        Payload = TextInputPayloadResponse.From(textInput.Payload),
        CreatedAt = textInput.Audit.CreatedAt,
        UpdatedAt = textInput.Audit.UpdatedAt,
    };
}

/// <summary>
/// Представляет допуск элемента "ввод числа" в ответе API.
/// </summary>
public sealed record ToleranceResponse
{
    /// <summary>
    /// Имя вида допуска.
    /// </summary>
    public string Type { get; init; } = string.Empty;

    /// <summary>
    /// Значение допуска.
    /// </summary>
    public decimal Value { get; init; }

    /// <summary>
    /// Создаёт представление допуска по доменному значению.
    /// </summary>
    /// <param name="tolerance">Допуск.</param>
    /// <returns>Представление допуска.</returns>
    public static ToleranceResponse From(Tolerance tolerance) => new()
    {
        Type = tolerance.Type.ToContractValue(),
        Value = tolerance.Value,
    };
}

/// <summary>
/// Представляет содержимое элемента "ввод числа" в ответе API.
/// </summary>
/// <remarks>
/// Эталон получает только владелец набора: в прохождении сервер сверяет ответ сам.
/// </remarks>
public sealed record NumberInputPayloadResponse
{
    /// <summary>
    /// Вопрос.
    /// </summary>
    public string Question { get; init; } = string.Empty;

    /// <summary>
    /// Эталонное число; <see langword="null"/> - заглушка (эталон не задан).
    /// </summary>
    public decimal? Value { get; init; }

    /// <summary>
    /// Допуск.
    /// </summary>
    public ToleranceResponse Tolerance { get; init; } = null!;

    /// <summary>
    /// Создаёт представление содержимого по доменному значению.
    /// </summary>
    /// <param name="payload">Содержимое элемента.</param>
    /// <returns>Представление содержимого.</returns>
    public static NumberInputPayloadResponse From(NumberInputPayload payload) => new()
    {
        Question = payload.Question.Value,
        Value = payload.Value?.Value,
        Tolerance = ToleranceResponse.From(payload.Tolerance),
    };
}

/// <summary>
/// Представляет элемент "ввод числа" в ответе API.
/// </summary>
public sealed record NumberInputResponse : ElementResponse
{
    /// <inheritdoc />
    public override string Type => ElementTypes.NumberInput;

    /// <summary>
    /// Содержимое элемента.
    /// </summary>
    public NumberInputPayloadResponse Payload { get; init; } = null!;

    /// <summary>
    /// Создаёт представление элемента для ответа API.
    /// </summary>
    /// <param name="numberInput">Доменный элемент.</param>
    /// <returns>Представление элемента.</returns>
    public static NumberInputResponse From(NumberInputElement numberInput) => new()
    {
        Id = numberInput.Id.Value,
        Payload = NumberInputPayloadResponse.From(numberInput.Payload),
        CreatedAt = numberInput.Audit.CreatedAt,
        UpdatedAt = numberInput.Audit.UpdatedAt,
    };
}
