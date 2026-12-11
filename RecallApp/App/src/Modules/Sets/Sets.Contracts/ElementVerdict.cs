using System.Text.Json.Serialization;

namespace Sets.Contracts;

/// <summary>
/// Представляет итог сверки ответа с элементом.
/// </summary>
/// <remarks>
/// Эталон и отклонение приходят всегда. Показывать ли их пользователю, решает потребитель:
/// Study - по режиму сессии (в обычном прохождении не показывает), предпросмотр - при неверном ответе.
/// <para>Степень совпадения уходит строкой - именем значения (<c>Rejected</c>, <c>Accepted</c>, <c>Exact</c>):
/// перечисления в контракте записываются строками, как и вид допуска.</para>
/// </remarks>
/// <param name="Match">Степень совпадения: строка в JSON.</param>
/// <param name="Reference">Эталон для показа после ответа; <see langword="null"/> - показать нечего.</param>
/// <param name="Deviation">Отклонение ответа от эталона; <see langword="null"/>, если его нет.</param>
public sealed record ElementVerdict(
    [property: JsonConverter(typeof(JsonStringEnumConverter))] AnswerMatch Match,
    string? Reference,
    string? Deviation)
{
    /// <summary>
    /// Ответ засчитан: совпал полностью или в пределах правила.
    /// </summary>
    public bool IsPassed => Match != AnswerMatch.Rejected;
}
