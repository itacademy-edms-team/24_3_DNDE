namespace Sets.Domain.Elements;

/// <summary>
/// Указывает тип содержимого элемента набора.
/// </summary>
/// <remarks>
/// <para>Тип задаёт состав документного поля и правила его проверки (онтология §6.4).</para>
/// <para>Задаётся при создании и дальше не меняется: смена типа означала бы, что это новый элемент,
/// а не правка существующего.</para>
/// <para>Числовые значения закреплены явно, чтобы добавление новых типов не сдвигало уже существующие.</para>
/// </remarks>
public enum ElementType
{
    /// <summary>Флеш-карточка: термин и определение.</summary>
    Flashcard = 1,

    /// <summary>Ввод текстового ответа: вопрос, эталоны и правило сверки.</summary>
    TextInput = 2,
}

/// <summary>
/// Предоставляет контрактные имена для типов элемента.
/// </summary>
public static class ElementTypeNames
{
    /// <summary>
    /// Контрактное имя типа <c>флеш-карточка</c>.
    /// </summary>
    public const string Flashcard = "flashcard";

    /// <summary>
    /// Контрактное имя типа <c>ввод текстового ответа</c>.
    /// </summary>
    /// <remarks>
    /// Новые типы именуются в PascalCase; <see cref="Flashcard"/> остаётся в нижнем регистре
    /// до отдельной правки контракта.
    /// </remarks>
    public const string TextInput = "TextInput";

    /// <summary>
    /// Пытается разобрать контрактное имя типа элемента.
    /// </summary>
    /// <param name="value">Разбираемое имя; пробелы по краям и регистр не важны.</param>
    /// <param name="type">Тип элемента, полученный при успешном разборе.</param>
    /// <returns><see langword="true"/>, если разбор завершился успешно, иначе <see langword="false"/>.</returns>
    public static bool TryParse(string? value, out ElementType type)
    {
        type = default;
        var name = value?.Trim();

        if (string.Equals(name, Flashcard, StringComparison.OrdinalIgnoreCase))
            type = ElementType.Flashcard;
        else if (string.Equals(name, TextInput, StringComparison.OrdinalIgnoreCase))
            type = ElementType.TextInput;
        else
            return false;

        return true;
    }

    /// <summary>
    /// Возвращает контрактное имя типа элемента.
    /// </summary>
    /// <param name="type">Тип элемента.</param>
    /// <returns>Контрактное имя типа.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Передан неизвестный тип элемента.</exception>
    public static string ToContractValue(this ElementType type) => type switch
    {
        ElementType.Flashcard => Flashcard,
        ElementType.TextInput => TextInput,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown element type."),
    };
}
