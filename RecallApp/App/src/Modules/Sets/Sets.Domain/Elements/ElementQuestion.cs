using ErrorOr;

namespace Sets.Domain.Elements;

/// <summary>
/// Представляет вопрос элемента ввода ответа - текстового или числового.
/// </summary>
/// <remarks>
/// Пустой вопрос допустим (<see cref="string.Empty"/>) - заглушка, пока автор его не заполнит.
/// </remarks>
public readonly record struct ElementQuestion
{
    /// <summary>
    /// Инициализирует вопрос с уже проверенным значением.
    /// </summary>
    /// <param name="value">Значение вопроса; недопустимые значения - исключения.</param>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="value"/> длиннее <see cref="ElementConstraints.QuestionMaxLength"/>.
    /// </exception>
    private ElementQuestion(string? value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (value.Length > ElementConstraints.QuestionMaxLength)
            throw new InvalidOperationException(
                $"{SetsDomainErrors.Element.QuestionTooLong(value.Length).Code}: Question is too long.");

        Value = value;
    }

    /// <summary>
    /// Значение вопроса в виде строки.
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Создаёт вопрос из сырой строки, нормализуя её.
    /// </summary>
    /// <remarks>
    /// Возможные ошибки: <see cref="SetsDomainErrors.Element.QuestionTooLong"/>.
    /// </remarks>
    /// <param name="raw">Сырое значение; пустая строка - вопрос не задан (заглушка).</param>
    /// <returns>Новый вопрос или доменные ошибки.</returns>
    public static ErrorOr<ElementQuestion> Create(string raw)
    {
        var trimmed = raw?.Trim() ?? string.Empty;

        if (trimmed.Length > ElementConstraints.QuestionMaxLength)
            return SetsDomainErrors.Element.QuestionTooLong(trimmed.Length);

        return new ElementQuestion(trimmed);
    }

    /// <summary>
    /// Возвращает представление вопроса в виде строки.
    /// </summary>
    public override string ToString() => Value;
}
