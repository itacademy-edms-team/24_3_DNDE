using ErrorOr;

namespace Sets.Domain.Sets;

/// <summary>
/// Представляет описание набора.
/// </summary>
/// <remarks>
/// Отсутствие описания выражается пустым значением <see cref="Empty"/>:
/// пробельная строка после нормализации становится <see cref="Empty"/>.
/// </remarks>
public readonly record struct SetDescription
{
    /// <summary>
    /// Значение описания.
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Инициализирует описание с уже проверенным значением.
    /// </summary>
    /// <param name="value">Значение описания; недопустимые значения - исключения.</param>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="value"/> длиннее <see cref="SetConstraints.DescriptionMaxLength"/>.
    /// </exception>
    private SetDescription(string? value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (value.Length > SetConstraints.DescriptionMaxLength)
            throw new InvalidOperationException(
                $"{SetsDomainErrors.Set.DescriptionTooLong(value.Length).Code}: Description is too long.");

        Value = value;
    }

    /// <summary>
    /// Возвращает пустое описание.
    /// </summary>
    public static SetDescription Empty => new(string.Empty);

    /// <summary>
    /// Создаёт описание из сырой строки, нормализуя её.
    /// </summary>
    /// <remarks>
    /// Возможные ошибки: <see cref="SetsDomainErrors.Set.DescriptionTooLong"/>.
    /// </remarks>
    /// <param name="raw">Сырое значение; <see cref="string.Empty"/> - описания нет.</param>
    /// <returns>Нормализованное описание или доменные ошибки.</returns>
    public static ErrorOr<SetDescription> Create(string raw)
    {
        var trimmed = raw?.Trim();

        if (string.IsNullOrEmpty(trimmed))
            return Empty;

        if (trimmed.Length > SetConstraints.DescriptionMaxLength)
            return SetsDomainErrors.Set.DescriptionTooLong(trimmed.Length);

        return new SetDescription(trimmed);
    }

    /// <summary>
    /// Возвращает описание в виде строки.
    /// </summary>
    public override string ToString() => Value;
}
