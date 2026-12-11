namespace Sets.Contracts;

/// <summary>
/// Определяет степень совпадения ответа с эталоном.
/// </summary>
public enum AnswerMatch
{
    /// <summary>
    /// Ответ не совпал с эталоном.
    /// </summary>
    Rejected = 0,

    /// <summary>
    /// Ответ совпал по правилу сверки: без учёта регистра, в пределах допуска.
    /// </summary>
    Accepted = 1,

    /// <summary>
    /// Ответ совпал в точности.
    /// </summary>
    Exact = 2,
}
