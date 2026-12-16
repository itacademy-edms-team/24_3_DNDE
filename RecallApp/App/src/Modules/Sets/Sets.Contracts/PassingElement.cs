namespace Sets.Contracts;

/// <summary>
/// Представляет элемент набора в проекции для прохождения.
/// </summary>
/// <param name="Id">Идентификатор элемента.</param>
/// <param name="Type">Имя типа элемента - то же, что в ответах API наборов.</param>
/// <param name="Kind">Способ прохождения: самооценка или сверка сервером.</param>
/// <param name="Front">Лицевая сторона: термин или вопрос.</param>
/// <param name="Back">Оборотная сторона; заполнена только у самооцениваемых элементов,
/// у проверяемых - <see langword="null"/>: эталон клиент получает из вердикта после ответа.</param>
/// <param name="ImageIds">Идентификаторы изображений сторон; пусто, если изображений нет.</param>
public sealed record PassingElement(
    Guid Id,
    string Type,
    PassingKind Kind,
    string Front,
    string? Back,
    IReadOnlyCollection<Guid> ImageIds);
