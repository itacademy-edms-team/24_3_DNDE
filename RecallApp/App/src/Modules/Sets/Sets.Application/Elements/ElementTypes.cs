namespace Sets.Application.Elements;

/// <summary>
/// Предоставляет контрактные имена типов элемента.
/// </summary>
/// <remarks>
/// <para>Имя - одновременно значение дискриминатора в таблице <c>sets.elements</c>
/// и поле <c>type</c> в ответе API.</para>
/// <para>Новые типы именуются в PascalCase; <see cref="Flashcard"/> остаётся в нижнем регистре
/// до отдельной правки контракта.</para>
/// </remarks>
public static class ElementTypes
{
    /// <summary>
    /// Контрактное имя типа "флеш-карточка".
    /// </summary>
    public const string Flashcard = "flashcard";

    /// <summary>
    /// Контрактное имя типа «ввод текстового ответа».
    /// </summary>
    public const string TextInput = "TextInput";

    /// <summary>
    /// Контрактное имя типа «ввод числа».
    /// </summary>
    public const string NumberInput = "NumberInput";
}
