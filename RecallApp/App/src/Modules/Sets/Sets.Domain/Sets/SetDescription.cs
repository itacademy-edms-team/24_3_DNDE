using ErrorOr;

namespace Sets.Domain.Sets;

/// <summary>
/// Представляет описание набора.
/// </summary>
/// <remarks>
/// <para>Отсутствие описания выражается пустым значением <see cref="Empty"/>:
/// пробельная строка после нормализации становится <see cref="Empty"/>.</para>
/// <para>Проверяет своё содержимое сама: правила - в конструкторе,
/// <see cref="Create"/> повторяет их доменной ошибкой для ожидаемого ввода.</para>
/// <para>Восстановление из БД идёт тем же <see cref="Create"/>.</para>
/// </remarks>
public readonly record struct SetDescription
{
    /// <summary>
    /// Возвращает строковое значение описания.
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Инициализирует описание с уже проверенным значением.
    /// </summary>
    /// <remarks>
    /// <para>Конструктор единственный и вызывается только из <see cref="Create"/>: источник правил.</para>
    /// <para>При появлении правил между VO и их несоответствию бросаем исключение.</para>
    /// </remarks>
    /// <param name="value">Значение описания; конструктор допускает любое, включая <see langword="null"/>.</param>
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
    /// <param name="raw">Сырое значение; <see cref="string.Empty"/> - описания нет.</param>
    /// <returns>
    /// Нормализованное описание
    /// либо ошибка <see cref="SetsDomainErrors.Set.DescriptionTooLong"/>.
    /// </returns>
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
