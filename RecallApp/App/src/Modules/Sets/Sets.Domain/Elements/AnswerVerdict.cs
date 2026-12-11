namespace Sets.Domain.Elements;

/// <summary>
/// Представляет вердикт об ответе на элемент с эталоном: исход и что показать после ответа.
/// </summary>
/// <remarks>
/// <para>Создаётся только элементом при сверке; недопустимых значений нет, поэтому отдельной фабрики нет.</para>
/// <para><see cref="Reference"/> и <see cref="Deviation"/> - готовые тексты показа без привязки к культуре:
/// числа записываются с точкой. Клиент показывает их как есть.</para>
/// </remarks>
public sealed record AnswerVerdict
{
    /// <summary>
    /// Степень совпадения ответа с эталоном.
    /// </summary>
    public AnswerMatch Match { get; }

    /// <summary>
    /// Эталон для показа после ответа; <see langword="null"/> - показать нечего (заглушка).
    /// </summary>
    public string? Reference { get; }

    /// <summary>
    /// Отклонение ответа от эталона; <see langword="null"/> - отклонение не считается.
    /// </summary>
    public string? Deviation { get; }

    /// <summary>
    /// Засчитан ли ответ: любая степень, кроме <see cref="AnswerMatch.Rejected"/>.
    /// </summary>
    public bool IsPassed => Match != AnswerMatch.Rejected;

    private AnswerVerdict(AnswerMatch match, string? reference, string? deviation)
    {
        Match = match;
        Reference = reference;
        Deviation = deviation;
    }
    
    /// <summary>
    /// Создаёт вердикт "ответ не принят".
    /// </summary>
    /// <param name="reference">Эталон для показа; <see langword="null"/> - показать нечего.</param>
    /// <param name="deviation">Отклонение ответа от эталона; <see langword="null"/> - не считается.</param>
    /// <returns>Вердикт со степенью <see cref="AnswerMatch.Rejected"/>.</returns>
    public static AnswerVerdict Rejected(string? reference, string? deviation = null) =>
        new(AnswerMatch.Rejected, reference, deviation);

    /// <summary>
    /// Создаёт вердикт "ответ совпал по правилу элемента".
    /// </summary>
    /// <param name="reference">Эталон для показа.</param>
    /// <returns>Вердикт со степенью <see cref="AnswerMatch.Accepted"/>.</returns>
    public static AnswerVerdict Accepted(string reference) =>
        new(AnswerMatch.Accepted, reference, null);

    /// <summary>
    /// Создаёт вердикт "ответ совпал в точности".
    /// </summary>
    /// <param name="reference">Эталон для показа.</param>
    /// <returns>Вердикт со степенью <see cref="AnswerMatch.Exact"/>.</returns>
    public static AnswerVerdict Exact(string reference) =>
        new(AnswerMatch.Exact, reference, null);
}
