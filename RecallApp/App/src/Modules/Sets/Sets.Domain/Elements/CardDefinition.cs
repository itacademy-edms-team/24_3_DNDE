using ErrorOr;

namespace Sets.Domain.Elements;

/// <summary>
/// Представляет определение флеш-карточки.
/// </summary>
/// <remarks>
/// Пустое определение допустимо (<see cref="string.Empty"/>) - заглушка, пока автор его не заполнит.
/// </remarks>
public readonly record struct CardDefinition
{
    /// <summary>
    /// Значение определения.
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Инициализирует определение с уже проверенным значением.
    /// </summary>
    /// <param name="value">Значение определения; недопустимые значения - исключения.</param>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="value"/> длиннее <see cref="ElementConstraints.DefinitionMaxLength"/>.
    /// </exception>
    private CardDefinition(string? value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (value.Length > ElementConstraints.DefinitionMaxLength)
            throw new InvalidOperationException(
                $"{SetsDomainErrors.Element.DefinitionTooLong(value.Length).Code}: Definition is too long.");

        Value = value;
    }

    /// <summary>
    /// Создаёт определение из сырой строки, нормализуя её.
    /// </summary>
    /// <remarks>
    /// Возможные ошибки: <see cref="SetsDomainErrors.Element.DefinitionTooLong"/>.
    /// </remarks>
    /// <param name="raw">Сырое значение; пустая строка - определение не задано (заглушка).</param>
    /// <returns>Новое определение или доменные ошибки.</returns>
    public static ErrorOr<CardDefinition> Create(string raw)
    {
        var trimmed = raw?.Trim() ?? string.Empty;

        if (trimmed.Length > ElementConstraints.DefinitionMaxLength)
            return SetsDomainErrors.Element.DefinitionTooLong(trimmed.Length);

        return new CardDefinition(trimmed);
    }

    /// <summary>
    /// Возвращает представление определения в виде строки.
    /// </summary>
    public override string ToString() => Value;
}
