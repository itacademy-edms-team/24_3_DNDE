using ErrorOr;

namespace Sets.Domain.Elements;

/// <summary>
/// Представляет определение флеш-карточки.
/// </summary>
/// <remarks>
/// <para>Пустое определение допустимо (<see cref="string.Empty"/>) - заглушка, пока автор его не заполнит.</para>
/// Проверяет своё содержимое само: правила - в конструкторе,
/// <see cref="Create"/> повторяет их доменной ошибкой для ожидаемого ввода.
/// Восстановление из БД идёт тем же <see cref="Create"/>.
/// </remarks>
public readonly record struct CardDefinition
{
    /// <summary>
    /// Возвращает значение определения в виде строки.
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Инициализирует определение с уже проверенным значением.
    /// </summary>
    /// <remarks>
    /// <para>Конструктор единственный и вызывается только из <see cref="Create"/>: источник правил.</para>
    /// <para>При появлении правил между VO и их несоответствию бросаем исключение.</para>
    /// </remarks>
    /// <param name="value">Значение определения; конструктор допускает любое, включая <see langword="null"/>.</param>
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
    /// <param name="raw">Сырое значение; <see cref="string.Empty"/> - если определение не задано
    /// (или нужна заглушка).</param>
    /// <returns>Новое определение или ошибка <see cref="SetsDomainErrors.Element.DefinitionTooLong"/>.</returns>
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
