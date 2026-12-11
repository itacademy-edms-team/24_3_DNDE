using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Sets.Domain;
using Sets.Domain.Elements;
using Sets.Domain.Sets;

namespace Sets.Infrastructure.Data;

/// <summary>
/// Сохраняет изменения контекста модуля Sets, переводя конфликт конкурентности в доменную ошибку.
/// </summary>
/// <remarks>
/// <para>Токен конкурентности срабатывает, когда строку успел изменить другой запрос:
/// EF бросает <see cref="DbUpdateConcurrencyException"/>,
/// здесь она превращается в ошибку <c>StaleVersion</c> соответствующего агрегата.</para>
/// <para>Остальные исключения базы проходят дальше.</para>
/// </remarks>
internal static class SetsSaveChanges
{
    /// <summary>
    /// Сохраняет изменения контекста.
    /// </summary>
    /// <param name="context">Контекст модуля Sets.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>
    /// <see cref="Result.Success"/> либо <see cref="SetsDomainErrors.Element.StaleVersion"/>
    /// или <see cref="SetsDomainErrors.Set.StaleVersion"/>.
    /// </returns>
    public static async Task<ErrorOr<Success>> SaveAsync(SetsDbContext context, CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return Result.Success;
        }
        catch (DbUpdateConcurrencyException exception) when (IsAggregateConflict(exception))
        {
            return StaleVersion(exception.Entries[0].Entity);
        }
    }

    /// <summary>
    /// Проверяет, что конфликт пришёлся на строку агрегата модуля, а не на служебную таблицу.
    /// </summary>
    private static bool IsAggregateConflict(DbUpdateConcurrencyException exception) =>
        exception.Entries.Count > 0 && exception.Entries[0].Entity is Element or Set;

    private static Error StaleVersion(object entity) => entity switch
    {
        Element => SetsDomainErrors.Element.StaleVersion,
        _ => SetsDomainErrors.Set.StaleVersion,
    };
}
