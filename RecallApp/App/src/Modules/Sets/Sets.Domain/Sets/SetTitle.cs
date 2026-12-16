using ErrorOr;

namespace Sets.Domain.Sets;

/// <summary>
/// Представляет название набора.
/// </summary>
public readonly record struct SetTitle
{
    /// <summary>
    /// Значение названия.
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Инициализирует название с уже проверенным значением.
    /// </summary>
    /// <param name="value">Значение названия; недопустимые значения - исключения.</param>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="value"/> пусто или длиннее <see cref="SetConstraints.TitleMaxLength"/>.
    /// </exception>
    private SetTitle(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException(
                $"{SetsDomainErrors.Set.TitleRequired.Code}: Title must not be empty.");

        if (value.Length > SetConstraints.TitleMaxLength)
            throw new InvalidOperationException(
                $"{SetsDomainErrors.Set.TitleTooLong(value.Length).Code}: Title is too long.");

        Value = value;
    }

    /// <summary>
    /// Создаёт название из сырой строки, нормализуя её.
    /// </summary>
    /// <remarks>
    /// Возможные ошибки:
    /// <see cref="SetsDomainErrors.Set.TitleRequired"/>,
    /// <see cref="SetsDomainErrors.Set.TitleTooLong"/>.
    /// </remarks>
    /// <param name="raw">Сырое значение; <see cref="string.Empty"/> - названия нет.</param>
    /// <returns>Нормализованное название или доменные ошибки.</returns>
    public static ErrorOr<SetTitle> Create(string raw)
    {
        var trimmed = raw?.Trim();

        if (string.IsNullOrEmpty(trimmed))
            return SetsDomainErrors.Set.TitleRequired;

        if (trimmed.Length > SetConstraints.TitleMaxLength)
            return SetsDomainErrors.Set.TitleTooLong(trimmed.Length);

        return new SetTitle(trimmed);
    }

    /// <summary>
    /// Возвращает название в виде строки.
    /// </summary>
    public override string ToString() => Value;
}
