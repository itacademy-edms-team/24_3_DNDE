using ErrorOr;

namespace Sets.Domain.Elements;

/// <summary>
/// Представляет термин флеш-карточки.
/// </summary>
/// <remarks>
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
    /// <exception cref="InvalidOperationException">
    /// <paramref name="value"/> пусто или длиннее <see cref="ElementConstraints.TermMaxLength"/>.
    /// </exception>
    private CardTerm(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException(
                $"{SetsDomainErrors.Element.TermRequired.Code}: Term must not be empty.");

        if (value.Length > ElementConstraints.TermMaxLength)
            throw new InvalidOperationException(
                $"{SetsDomainErrors.Element.TermTooLong(value.Length).Code}: Term is too long.");

        Value = value;
    }

    /// <summary>
    /// Создаёт термин из сырой строки, нормализуя её.
    /// </summary>
    /// <param name="raw">Сырое значение; <see cref="string.Empty"/> - термина нет.</param>
    /// <returns>
    /// Новый термин или ошибка:
    /// <see cref="SetsDomainErrors.Element.TermRequired"/>, <see cref="SetsDomainErrors.Element.TermTooLong"/>.
    /// </returns>
    public static ErrorOr<CardTerm> Create(string raw)
    {
        var trimmed = raw?.Trim();

        if (string.IsNullOrEmpty(trimmed))
            return SetsDomainErrors.Element.TermRequired;

        if (trimmed.Length > ElementConstraints.TermMaxLength)
            return SetsDomainErrors.Element.TermTooLong(trimmed.Length);

        return new CardTerm(trimmed);
    }

    /// <summary>
    /// Возвращает представление термина в виде строки.
    /// </summary>
    public override string ToString() => Value;
}
