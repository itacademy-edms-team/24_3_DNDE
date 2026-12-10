using System.Text.Json.Serialization;
using Media.Contracts;
using Sets.Domain.Elements;

namespace Sets.Application.Elements;

/// <summary>
/// Представляет элемент набора в ответе API.
/// </summary>
/// <remarks>
/// <para>Тип передаётся стабильной строкой в поле <c>type</c>; состав <c>payload</c> определяется типом.</para>
/// <para>Новый тип элемента - новая запись-наследник и новая ветка в <see cref="From"/>.</para>
/// </remarks>
/// <param name="Id">Идентификатор элемента.</param>
/// <param name="CreatedAt">Момент создания в UTC.</param>
/// <param name="UpdatedAt">Момент последнего изменения в UTC.</param>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(FlashcardResponse), ElementTypes.Flashcard)]
[JsonDerivedType(typeof(TextInputResponse), ElementTypes.TextInput)]
public abstract record ElementResponse(Guid Id, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt)
{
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
        _ => throw new ArgumentOutOfRangeException(nameof(element), element.GetType(), "Unknown element type."),
    };
}

/// <summary>
/// Представляет содержимое флеш-карточки в ответе API.
/// </summary>
/// <param name="Term">Термин.</param>
/// <param name="Definition">Определение.</param>
/// <param name="FrontImageId">Идентификатор изображения лицевой стороны; <see langword="null"/> - без изображения.</param>
/// <param name="BackImageId">Идентификатор изображения оборотной стороны; <see langword="null"/> - без изображения.</param>
public sealed record FlashcardPayloadResponse(
    string Term,
    string Definition,
    Guid? FrontImageId,
    Guid? BackImageId)
{
    /// <summary>
    /// Создаёт представление содержимого по доменному значению.
    /// </summary>
    /// <param name="payload">Содержимое карточки.</param>
    /// <returns>Представление содержимого.</returns>
    public static FlashcardPayloadResponse From(FlashcardPayload payload) =>
        new(payload.Term.Value, payload.Definition.Value, payload.FrontImageId, payload.BackImageId);
}

/// <summary>
/// Представляет флеш-карточку в ответе API.
/// </summary>
/// <param name="Id">Идентификатор элемента.</param>
/// <param name="Payload">Содержимое карточки.</param>
/// <param name="Images">Карта «сторона -> варианты»; <see langword="null"/>, если изображений нет
/// или ссылки не запрашивались вместе с элементом.</param>
/// <param name="CreatedAt">Момент создания в UTC.</param>
/// <param name="UpdatedAt">Момент последнего изменения в UTC.</param>
public sealed record FlashcardResponse(
    Guid Id,
    FlashcardPayloadResponse Payload,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, MediaImageLink>>? Images,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt) : ElementResponse(Id, CreatedAt, UpdatedAt)
{
    /// <summary>
    /// Создаёт представление карточки для ответа API.
    /// </summary>
    /// <param name="card">Доменная карточка.</param>
    /// <param name="links">Подписанные ссылки на файлы; <see langword="null"/> - не запрашивались.</param>
    /// <returns>Представление карточки.</returns>
    public static FlashcardResponse From(
        FlashcardElement card,
        IReadOnlyDictionary<Guid, MediaFileLinks>? links = null) => new(
        card.Id.Value,
        FlashcardPayloadResponse.From(card.Payload),
        BuildImages(card.Payload, links),
        card.Audit.CreatedAt,
        card.Audit.UpdatedAt);

    /// <summary>
    /// Собирает карту «сторона -> варианты». Если нет ссылок, то нет и поля, чтобы клиент отличал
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
/// <param name="Question">Вопрос.</param>
/// <param name="AcceptedAnswers">Эталоны.</param>
/// <param name="MatchingRule">Имя правила сверки.</param>
/// <remarks>
/// Эталоны получает только владелец набора: в прохождении сервер сверяет ответ сам.
/// </remarks>
public sealed record TextInputPayloadResponse(
    string Question,
    IReadOnlyList<string> AcceptedAnswers,
    string MatchingRule)
{
    /// <summary>
    /// Создаёт представление содержимого по доменному значению.
    /// </summary>
    /// <param name="payload">Содержимое элемента.</param>
    /// <returns>Представление содержимого.</returns>
    public static TextInputPayloadResponse From(TextInputPayload payload) => new(
        payload.Question.Value,
        payload.AcceptedAnswers.Select(answer => answer.Value).ToArray(),
        payload.MatchingRule.ToContractValue());
}

/// <summary>
/// Представляет элемент "ввод текстового ответа" в ответе API.
/// </summary>
/// <param name="Id">Идентификатор элемента.</param>
/// <param name="Payload">Содержимое элемента.</param>
/// <param name="CreatedAt">Момент создания.</param>
/// <param name="UpdatedAt">Момент последнего изменения.</param>
public sealed record TextInputResponse(
    Guid Id,
    TextInputPayloadResponse Payload,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt) : ElementResponse(Id, CreatedAt, UpdatedAt)
{
    /// <summary>
    /// Создаёт представление элемента для ответа API.
    /// </summary>
    /// <param name="textInput">Доменный элемент.</param>
    /// <returns>Представление элемента.</returns>
    public static TextInputResponse From(TextInputElement textInput) => new(
        textInput.Id.Value,
        TextInputPayloadResponse.From(textInput.Payload),
        textInput.Audit.CreatedAt,
        textInput.Audit.UpdatedAt);
}
