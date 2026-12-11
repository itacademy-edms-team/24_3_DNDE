namespace Sets.Domain.Elements;

/// <summary>
/// Определяет степень совпадения ответа с эталоном.
/// </summary>
/// <remarks>
/// <para>Для прохождения верно всё, кроме <see cref="Rejected"/>: различие между
/// <see cref="Accepted"/> и <see cref="Exact"/> нужно только планировщику повторений (SRS).</para>
/// <para>У флеш-карточки степени нет: вердикт ставит сам пользователь.</para>
/// </remarks>
public enum AnswerMatch
{
    /// <summary>
    /// Ответ не совпал с эталоном либо совпадение не проверялось.
    /// </summary>
    Rejected = 0,

    /// <summary>
    /// Ответ совпал по правилу элемента.
    /// </summary>
    Accepted = 1,

    /// <summary>
    /// Ответ совпал с эталоном с учётом заданной точности.
    /// </summary>
    Exact = 2,
}
