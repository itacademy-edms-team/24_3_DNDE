using ErrorOr;

namespace Sets.Domain.Elements;

/// <summary>
/// Представляет термин флеш-карточки.
/// </summary>
/// <remarks>
/// Пустой термин допустим (<see cref="string.Empty"/>) - заглушка, пока автор его не заполнит.
/// </remarks>
public readonly record struct CardTerm
{
    /// <summary>
    /// Значение термина.
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Инициализирует термин с уже проверенным значением.
    /// </summary>
    /// <param name="value">Значение термина; недопустимые значения - исключения.</param>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="value"/> длиннее <see cref="ElementConstraints.TermMaxLength"/>.
    /// </exception>
    private CardTerm(string? value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (value.Length > ElementConstraints.TermMaxLength)
            throw new InvalidOperationException(
                $"{SetsDomainErrors.Element.TermTooLong(value.Length).Code}: Term is too long.");

        Value = value;
    }

    /// <summary>
    /// Создаёт термин из сырой строки, нормализуя её.
    /// </summary>
    /// <remarks>
    /// Возможные ошибки: <see cref="SetsDomainErrors.Element.TermTooLong"/>.
    /// </remarks>
    /// <param name="raw">Сырое значение; пустая строка - термин не задан (заглушка).</param>
    /// <returns>Новый термин или доменные ошибки.</returns>
    public static ErrorOr<CardTerm> Create(string raw)
    {
        var trimmed = raw?.Trim() ?? string.Empty;

        if (trimmed.Length > ElementConstraints.TermMaxLength)
            return SetsDomainErrors.Element.TermTooLong(trimmed.Length);

        return new CardTerm(trimmed);
    }

    /// <summary>
    /// Возвращает представление термина в виде строки.
    /// </summary>
    public override string ToString() => Value;
}
