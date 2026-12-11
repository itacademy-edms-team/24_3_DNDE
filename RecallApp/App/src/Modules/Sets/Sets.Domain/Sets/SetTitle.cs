using ErrorOr;

namespace Sets.Domain.Sets;

/// <summary>
/// Представляет название набора.
/// </summary>
/// <remarks>
/// <para>Проверяет своё содержимое сама: правила - в конструкторе,
/// <see cref="Create"/> повторяет их доменной ошибкой для ожидаемого ввода.</para>
/// <para>Восстановление из БД идёт тем же <see cref="Create"/>.</para>
/// </remarks>
public readonly record struct SetTitle
{
    /// <summary>
    /// Возвращает строковое значение названия.
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Инициализирует название с уже проверенным значением.
    /// </summary>
    /// <remarks>
    /// <para>Конструктор единственный и вызывается только из <see cref="Create"/>: источник правил.</para>
    /// <para>При появлении правил между VO и их несоответствию бросаем исключение.</para>
    /// </remarks>
    /// <param name="value">Значение названия; конструктор допускает любое, включая <see langword="null"/>.</param>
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
    /// <param name="raw">Сырое значение; <see cref="string.Empty"/> - названия нет.</param>
    /// <returns>
    /// Нормализованное название либо ошибка:
    /// <see cref="SetsDomainErrors.Set.TitleRequired"/>, <see cref="SetsDomainErrors.Set.TitleTooLong"/>.
    /// </returns>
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
