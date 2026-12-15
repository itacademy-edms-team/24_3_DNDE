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
    /// <param name="value">Значение вопроса; конструктор допускает любое, включая <see langword="null"/>.</param>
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
    /// <param name="raw">Сырое значение; <see cref="string.Empty"/> - если вопрос не задан
    /// (или нужна заглушка).</param>
    /// <returns>Новый вопрос или ошибка <see cref="SetsDomainErrors.Element.QuestionTooLong"/>.</returns>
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
