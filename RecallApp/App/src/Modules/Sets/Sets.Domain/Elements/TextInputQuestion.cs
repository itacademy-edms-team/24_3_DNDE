using ErrorOr;

namespace Sets.Domain.Elements;

/// <summary>
/// Представляет вопрос элемента "ввод текстового ответа".
/// </summary>
/// <remarks>
/// Пустой вопрос допустим: так хранится заглушка, которую автор заполнит позже (онтология §6.4).
/// </remarks>
public readonly record struct TextInputQuestion
{
    private TextInputQuestion(string value) => Value = value;

    /// <summary>
    /// Значение вопроса в виде строки.
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Создаёт вопрос из сырой строки, нормализуя её.
    /// </summary>
    /// <param name="raw">Сырая строка; пробелы по краям отбрасываются.</param>
    /// <returns>Новый вопрос или ошибка <see cref="ElementErrors.QuestionTooLong"/>.</returns>
    public static ErrorOr<TextInputQuestion> Create(string? raw)
    {
        var trimmed = raw?.Trim() ?? string.Empty;
        if (trimmed.Length > ElementConstraints.QuestionMaxLength)
            return ElementErrors.QuestionTooLong(trimmed.Length);

        return new TextInputQuestion(trimmed);
    }

    /// <summary>
    /// Восстанавливает вопрос из сохранённого значения.
    /// </summary>
    /// <param name="value">Значение из хранилища; считается уже прошедшим проверку при записи.</param>
    /// <returns>Вопрос.</returns>
    public static TextInputQuestion FromStorage(string value) => new(value);

    /// <summary>
    /// Возвращает представление вопроса в виде строки.
    /// </summary>
    public override string ToString() => Value;
}
