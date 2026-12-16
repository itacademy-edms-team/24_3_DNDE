using Sets.Contracts;
using Sets.Domain.Elements;
using ContractAnswerMatch = Sets.Contracts.AnswerMatch;

namespace Sets.Application.Elements;

/// <summary>
/// Предоставляет проекцию доменного вердикта в контракт модуля.
/// </summary>
public static class AnswerVerdictExtensions
{
    /// <summary>
    /// Переводит вердикт в тип контракта: тот же состав, только примитивы.
    /// </summary>
    /// <param name="verdict">Доменный вердикт.</param>
    /// <returns>Вердикт контракта.</returns>
    public static ElementVerdict ToContract(this AnswerVerdict verdict) => new(
        (ContractAnswerMatch)(int)verdict.Match,
        verdict.Reference,
        verdict.Deviation);
}
