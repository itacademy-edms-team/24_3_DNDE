namespace Sets.Domain.Elements;

/// <summary>
/// Представляет форму JSON-документа полей флеш-карточки: состав и типы ключей, без правил значений.
/// </summary>
/// <remarks>
/// <para><c>required</c>: отсутствие ключа в документе - ошибка десериализации.</para>
/// <para><c>required</c> проверяет наличие ключа, но не <c>null</c> внутри него: System.Text.Json (net8.0)
/// не проверяет nullable-аннотации, поэтому свойства объявлены nullable и <c>null</c> проверяет вызывающий код.</para>
/// <para>Строгость к неизвестным ключам задаёт вызывающий код настройками JSON
/// (<see cref="ElementPayloadJson"/>): тело запроса отклоняет их, документ хранилища пропускает.</para>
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
}

/// <summary>
/// Представляет форму JSON-документа полей ввода текстового ответа: состав и типы ключей, без правил значений.
/// </summary>
/// <remarks>
/// <para><c>required</c> проверяет наличие ключа, но не <c>null</c> внутри него: System.Text.Json (net8.0)
/// не проверяет nullable-аннотации, поэтому свойства объявлены nullable и <c>null</c> проверяет вызывающий код.</para>
/// <para>Строгость к неизвестным ключам задаёт вызывающий код настройками JSON
/// (<see cref="ElementPayloadJson"/>).</para>
/// </remarks>
internal sealed record TextInputPayloadDocument
{
    /// <summary>Вопрос.</summary>
    public required string? Question { get; init; }

    /// <summary>Эталоны: массив строк.</summary>
    public required string[]? AcceptedAnswers { get; init; }

    /// <summary>Имя правила сверки; отсутствие или <c>null</c> - правило по умолчанию.</summary>
    public string? MatchingRule { get; init; }
}
