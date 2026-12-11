namespace Sets.Application.Elements;

/// <summary>
/// Предоставляет маршруты элементов набора.
/// </summary>
/// <remarks>
/// <para>Идентификатор набора всегда приходит из пути, а не из тела запроса.</para>
/// <para>Создание и правка идут через маршрут своего типа: тело запроса описывается типом элемента.
/// Чтение, удаление, перестановка и проверка ответа общие для всех типов.</para>
/// </remarks>
public static class ElementRoute
{
    /// <summary>Группа маршрутов элементов набора.</summary>
    public const string Group = "/api/sets/{setId:guid}/elements";

    /// <summary>Сегмент маршрута флеш-карточек.</summary>
    public const string Flashcards = "flashcards";

    /// <summary>Сегмент маршрута элементов "ввод текстового ответа".</summary>
    public const string TextInputs = "text-inputs";

    /// <summary>Сегмент маршрута элементов «ввод числа».</summary>
    public const string NumberInputs = "number-inputs";

    /// <summary>Маршрут элемента по идентификатору.</summary>
    public const string ById = "{elementId:guid}";

    /// <summary>Маршрут перестановки элемента.</summary>
    public const string Move = "{elementId:guid}/move";

    /// <summary>Маршрут проверки ответа (в предпросмотре владельца).</summary>
    public const string Check = "{elementId:guid}/check";
}
