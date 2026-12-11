using ErrorOr;

namespace Sets.Domain.Elements;

/// <summary>
/// Представляет эталон ответа элемента "ввод текстового ответа".
/// </summary>
/// <remarks>
/// <para>Пустой эталон допустим (<see cref="string.Empty"/>): заглушка, которая не совпадает ни с каким ответом.</para>
/// <para>Проверяет своё содержимое само: правила - в конструкторе,
/// <see cref="Create"/> повторяет их доменной ошибкой для ожидаемого ввода.
/// Восстановление из БД идёт тем же <see cref="Create"/>.</para>
/// </remarks>
public readonly record struct AcceptedAnswer
{
    /// <summary>
    /// Инициализирует эталон с уже проверенным значением.
    /// </summary>
    /// <remarks>
    /// <para>Конструктор единственный и вызывается только из <see cref="Create"/>: источник правил.</para>
    /// <para>При появление правил между VO и их несоответствию бросаем исключение.</para>
    /// </remarks>
    /// <param name="value">Значение эталона; конструктор допускает любое, включая <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="value"/> длиннее <see cref="ElementConstraints.AcceptedAnswerMaxLength"/>.
    /// </exception>
    private AcceptedAnswer(string? value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (value.Length > ElementConstraints.AcceptedAnswerMaxLength)
            throw new InvalidOperationException(
                $"{SetsDomainErrors.Element.AnswerTooLong(value.Length).Code}: Accepted answer is too long.");

        Value = value;
    }

    /// <summary>
    /// Возвращает значение эталона в виде строки.
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Создаёт эталон из сырой строки, нормализуя её.
    /// </summary>
    /// <param name="raw">Сырое значение; <see cref="string.Empty"/> - эталон не задан (заглушка).</param>
    /// <returns>Новый эталон или ошибка <see cref="SetsDomainErrors.Element.AnswerTooLong"/>.</returns>
    public static ErrorOr<AcceptedAnswer> Create(string raw)
    {
        var trimmed = raw?.Trim() ?? string.Empty;

        if (trimmed.Length > ElementConstraints.AcceptedAnswerMaxLength)
            return SetsDomainErrors.Element.AnswerTooLong(trimmed.Length);

        return new AcceptedAnswer(trimmed);
    }

    /// <summary>
    /// Сравнивает ответ с эталоном по правилу сверки.
    /// </summary>
    /// <remarks>
    /// <para>Пустой эталон и пустой ответ не совпадают ни с чем: заглушка не может стать верным ответом.</para>
    /// <para><see cref="TextInputMatchingRule.IgnoreCase"/> не учитывает регистр и цепочки внутренних пробелов,
    /// <see cref="TextInputMatchingRule.Exact"/> сравнивает после trim как есть.</para>
    /// </remarks>
    /// <param name="candidate">Ответ, приведённый к эталону.</param>
    /// <param name="rule">Правило сверки элемента.</param>
    /// <returns>
    /// <see cref="AnswerMatch.Exact"/> при посимвольном равенстве, <see cref="AnswerMatch.Accepted"/>
    /// при равенстве по правилу, иначе <see cref="AnswerMatch.Rejected"/>.
    /// </returns>
    public AnswerMatch Matches(AcceptedAnswer candidate, TextInputMatchingRule rule)
    {
        if (Value.Length == 0 || candidate.Value.Length == 0)
            return AnswerMatch.Rejected;

        if (string.Equals(Value, candidate.Value, StringComparison.Ordinal))
            return AnswerMatch.Exact;

        if (rule == TextInputMatchingRule.Exact)
            return AnswerMatch.Rejected;

        return string.Equals(LooseForm(Value), LooseForm(candidate.Value), StringComparison.OrdinalIgnoreCase)
            ? AnswerMatch.Accepted
            : AnswerMatch.Rejected;
    }

    /// <summary>
    /// Приводит текст к форме, в которой регистр и внутренние пробелы не важны.
    /// </summary>
    /// <param name="value">Текст после trim.</param>
    /// <returns>Текст с одинарными пробелами вместо цепочек.</returns>
    private static string LooseForm(string value) =>
        string.Join(' ', value.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    /// <summary>
    /// Возвращает представление эталона в виде строки.
    /// </summary>
    public override string ToString() => Value;
}
