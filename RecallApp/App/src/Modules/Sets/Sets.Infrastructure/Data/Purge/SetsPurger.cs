using Microsoft.EntityFrameworkCore;
using Sets.Domain;

namespace Sets.Infrastructure.Data.Purge;

/// <summary>
/// Удаляет мягко удалённые наборы и элементы, срок хранения которых истёк.
/// </summary>
/// <remarks>
/// <para>Удаление идёт порциями: сначала наборы (их элементы удаляются каскадом на уровне БД),
/// затем элементы, чьи наборы остались живы.</para>
/// <para>Порция выбирается двумя запросами: сначала идентификаторы строк, затем удаление по списку.
/// Один запрос с <c>IN (SELECT ... LIMIT n)</c> в EF Core 8 падает на типах с owned-сущностью
/// (dotnet/efcore#32823, исправлено только в EF Core 9).</para>
/// </remarks>
internal static class SetsPurger
{
    /// <summary>
    /// Выполняет один проход чистки.
    /// </summary>
    /// <param name="context">Контекст модуля.</param>
    /// <param name="cutoff">Граница удаления: удаляются строки, удалённые не позднее этого момента.</param>
    /// <param name="batchSize">Размер порции одного удаления.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Сколько наборов и элементов удалено физически.</returns>
    public static async Task<(int Sets, int Elements)> PurgeAsync(
        SetsDbContext context,
        DateTimeOffset cutoff,
        int batchSize,
        CancellationToken cancellationToken)
    {
        var sets = await DeleteSetsAsync(context, cutoff, batchSize, cancellationToken);
        var elements = await DeleteElementsAsync(context, cutoff, batchSize, cancellationToken);
        return (sets, elements);
    }

    private static async Task<int> DeleteSetsAsync(
        SetsDbContext context,
        DateTimeOffset cutoff,
        int batchSize,
        CancellationToken cancellationToken)
    {
        var total = 0;

        while (true)
        {
            // Глобальный фильтр скрывает удалённые строки, поэтому снимается явно.
            var ids = await context.Sets
                .IgnoreQueryFilters()
                .Where(set => set.Audit.DeletedAt != null && set.Audit.DeletedAt <= cutoff)
                .OrderBy(set => set.Audit.DeletedAt)
                .Take(batchSize)
                .Select(set => set.Id)
                .ToListAsync(cancellationToken);

            if (ids.Count == 0)
                return total;

            total += await context.Sets
                .IgnoreQueryFilters()
                .Where(set => ids.Contains(set.Id))
                .ExecuteDeleteAsync(cancellationToken);
        }
    }

    private static async Task<int> DeleteElementsAsync(
        SetsDbContext context,
        DateTimeOffset cutoff,
        int batchSize,
        CancellationToken cancellationToken)
    {
        var total = 0;

        while (true)
        {
            var ids = await context.Elements
                .IgnoreQueryFilters()
                .Where(element => element.Audit.DeletedAt != null && element.Audit.DeletedAt <= cutoff)
                .OrderBy(element => element.Audit.DeletedAt)
                .Take(batchSize)
                .Select(element => element.Id)
                .ToListAsync(cancellationToken);

            if (ids.Count == 0)
                return total;

            total += await context.Elements
                .IgnoreQueryFilters()
                .Where(element => ids.Contains(element.Id))
                .ExecuteDeleteAsync(cancellationToken);
        }
    }
}
