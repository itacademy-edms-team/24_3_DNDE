namespace Sets.Domain.Elements;

/// <summary>
/// Указывает способ сверки текстового ответа пользователя с эталоном.
/// </summary>
/// <remarks>
/// <para>Правило выбирает автор элемента; применяет его модуль Study при проверке ответа.</para>
/// <para>Числовые значения закреплены явно, чтобы добавление новых правил не сдвигало уже существующие.</para>
/// </remarks>
public enum TextInputMatchingRule
{
    /// <summary>Регистр и различия в пробелах не важны.</summary>
    IgnoreCase = 1,

    /// <summary>Точное совпадение после отбрасывания крайних пробелов.</summary>
    Exact = 2,
}

/// <summary>
/// Предоставляет контрактные имена для правил сверки текстового ответа.
/// </summary>
public static class TextInputMatchingRuleNames
{
    /// <summary>
    /// Контрактное имя правила <c>регистр не важен</c>.
    /// </summary>
    public const string IgnoreCase = "ignoreCase";

    /// <summary>
    /// Контрактное имя правила <c>точное совпадение</c>.
    /// </summary>
    public const string Exact = "exact";

    /// <summary>
    /// Пытается разобрать контрактное имя правила сверки.
    /// </summary>
    /// <param name="value">Разбираемое имя; пробелы по краям и регистр не важны.</param>
    /// <param name="rule">Правило сверки, полученное при успешном разборе.</param>
    /// <returns><see langword="true"/>, если разбор завершился успешно, иначе <see langword="false"/>.</returns>
    public static bool TryParse(string? value, out TextInputMatchingRule rule)
    {
        rule = default;
        var name = value?.Trim();

        if (string.Equals(name, IgnoreCase, StringComparison.OrdinalIgnoreCase))
            rule = TextInputMatchingRule.IgnoreCase;
        else if (string.Equals(name, Exact, StringComparison.OrdinalIgnoreCase))
            rule = TextInputMatchingRule.Exact;
        else
            return false;

        return true;
    }

    /// <summary>
    /// Возвращает контрактное имя правила сверки.
    /// </summary>
    /// <param name="rule">Правило сверки.</param>
    /// <returns>Контрактное имя правила.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Передано неизвестное правило сверки.</exception>
    public static string ToContractValue(this TextInputMatchingRule rule) => rule switch
    {
        TextInputMatchingRule.IgnoreCase => IgnoreCase,
        TextInputMatchingRule.Exact => Exact,
        _ => throw new ArgumentOutOfRangeException(nameof(rule), rule, "Unknown matching rule."),
    };
}
