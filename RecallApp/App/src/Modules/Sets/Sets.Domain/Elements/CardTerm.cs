using ErrorOr;

namespace Sets.Domain.Elements;

/// <summary>
/// Представляет термин флеш-карточки.
/// </summary>
/// <remarks>
/// <para>Пустой термин допустим (<see cref="string.Empty"/>) - заглушка, пока автор его не заполнит.</para>
/// Проверяет своё содержимое сама: правила - в конструкторе,
/// <see cref="Create"/> повторяет их доменной ошибкой для ожидаемого ввода.
/// Восстановление из БД идёт тем же <see cref="Create"/>.
/// </remarks>
public readonly record struct CardTerm
{
    /// <summary>
    /// Возвращает значение термина в виде строки.
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Инициализирует термин с уже проверенным значением.
    /// </summary>
    /// <remarks>
    /// <para>Конструктор единственный и вызывается только из <see cref="Create"/>: источник правил.</para>
    /// <para>При появлении правил между VO и их несоответствию бросаем исключение.</para>
    /// </remarks>
    /// <param name="value">Значение термина; конструктор допускает любое, включая <see langword="null"/>.</param>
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
    /// <param name="raw">Сырое значение; <see cref="string.Empty"/> - если термин не задан
    /// (или нужна заглушка).</param>
    /// <returns>Новый термин или ошибка <see cref="SetsDomainErrors.Element.TermTooLong"/>.</returns>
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
