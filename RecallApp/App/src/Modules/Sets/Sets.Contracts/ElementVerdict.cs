namespace Sets.Contracts;

/// <summary>
/// Представляет итог сверки ответа с элементом.
/// </summary>
/// <remarks>
/// Эталон и отклонение приходят всегда. Показывать ли их пользователю, решает потребитель:
/// Study - по режиму сессии (в обычном прохождении не показывает), предпросмотр - при неверном ответе.
/// </remarks>
/// <param name="Match">Степень совпадения.</param>
/// <param name="Reference">Эталон для показа после ответа; <see langword="null"/> - показать нечего.</param>
/// <param name="Deviation">Отклонение ответа от эталона; <see langword="null"/>, если его нет.</param>
public sealed record ElementVerdict(AnswerMatch Match, string? Reference, string? Deviation)
{
    /// <summary>
    /// Ответ засчитан: совпал полностью или в пределах правила.
    /// </summary>
    public bool IsPassed => Match != AnswerMatch.Rejected;
}
