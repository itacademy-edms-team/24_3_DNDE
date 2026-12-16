using System.Globalization;

namespace Sets.Domain.Elements;

/// <summary>
/// Предоставляет тексты показа числового эталона и отклонения ответа от него.
/// </summary>
/// <remarks>
/// Числа записываются инвариантно с запятой.
/// </remarks>
internal static class NumberText
{
    private const string NumberFormat = "0.####################";

    /// <summary>
    /// Записывает эталон вместе с допуском, например <c>3,14 ± 0,02</c> или <c>200 ± 1 %</c>.
    /// </summary>
    /// <param name="value">Эталонное число.</param>
    /// <param name="tolerance">Допуск.</param>
    /// <returns>Текст показа эталона.</returns>
    public static string Reference(decimal value, Tolerance tolerance)
    {
        var suffix = tolerance.Type == ToleranceType.Percent ? " %" : string.Empty;
        return $"{Format(value)} ± {Format(tolerance.Value)}{suffix}";
    }

    /// <summary>
    /// Записывает число без лишних нулей и с запятой.
    /// </summary>
    /// <param name="value">Число.</param>
    /// <returns>Текст числа.</returns>
    private static string Format(decimal value) =>
        value.ToString(NumberFormat, CultureInfo.InvariantCulture).Replace('.', ',');

    /// <summary>
    /// Записывает отклонение ответа от эталона со знаком.
    /// </summary>
    /// <example>
    /// Отклонение ответа от эталона со знаком: <c>+0,06</c>.
    /// Для процентного допуска добавляет долю от эталона: <c>+2,1 (1,05 %)</c>
    /// </example>
    /// <param name="candidate">Ответ.</param>
    /// <param name="reference">Эталонное число.</param>
    /// <param name="tolerance">Допуск.</param>
    /// <returns>Текст показа отклонения.</returns>
    public static string Deviation(decimal candidate, decimal reference, Tolerance tolerance)
    {
        var difference = candidate - reference;
        var sign = difference > 0 ? "+" : string.Empty;
        var text = $"{sign}{Format(difference)}";

        if (tolerance.Type == ToleranceType.Percent && reference != 0)
        {
            var percent = Math.Abs(difference / reference * 100);
            text += $" ({percent.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',')} %)";
        }

        return text;
    }
}
