using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Sets.Application.Abstractions;
using Sets.Application.Elements;
using Sets.Domain;
using Sets.Domain.Elements;

namespace Sets.Infrastructure.Data;

/// <summary>
/// Реализация хранилища элементов поверх EF Core.
/// </summary>
/// <remarks>
/// <para>Позиция хранится строкой: и сортировка, и keyset-курсор идут по ней, а не по числу.</para>
/// <para>Столбец объявлен с <c>COLLATE "C"</c>, поэтому база сравнивает строки побайтово -
/// порядок совпадает с тем, что вычисляет генератор рангов (ADR 0041).</para>
/// <para>Удалённые строки скрывает глобальный фильтр (<see cref="Persistence.AuditMetadataBuilderExtensions.OwnsAudit{TEntity}"/>).</para>
/// <para>Операции над составом выполняются под блокировкой строки набора (<see cref="ExecuteLockedAsync"/>):
/// ошибка внутри действия откатывает транзакцию.</para>
/// <para>Массовая пометка удаления (<see cref="MarkAllDeletedAsync"/>) выполняется одним UPDATE мимо домена:
/// набор к этому моменту уже проверен и загружен.</para>
/// </remarks>
internal sealed class ElementRepository(SetsDbContext context) : IElementRepository
{
    public async Task<IReadOnlyList<Element>> ListBySetAsync(
        SetId setId,
        ElementCursor? after,
        int take,
        CancellationToken cancellationToken)
    {
        var query = context.Elements
            .AsNoTracking()
            .Where(element => element.SetId == setId);

        if (after is not null)
        {
            // Ранг хранится строкой: keyset идёт по (position, id) в лексикографическом порядке
            // (коллация "C" на столбце position).
            // Сравнение кортежа транслируется в row comparison;
            // конвертеры значений применяются к типизированным значениям, поэтому доступ
            // к Value у структур в выражении не используется.
            // Курсор уже проверен при разборе (ElementCursor.TryDecode) - значения безопасны.
            var cursorPosition = Position.Create(after.Position).Value;
            var cursorId = ElementId.Create(after.Id).Value;

            query = query.Where(element =>
                EF.Functions.GreaterThan(
                    ValueTuple.Create(element.Position, element.Id),
                    ValueTuple.Create(cursorPosition, cursorId)));
        }

        return await query
            .OrderBy(element => element.Position)
            .ThenBy(element => element.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Element>> ListForOrderingAsync(
        SetId setId,
        CancellationToken cancellationToken) =>
        await context.Elements
            .AsNoTracking()
            .Where(element => element.SetId == setId)
            .OrderBy(element => element.Position)
            .ToListAsync(cancellationToken);

    public Task<Element?> GetLastAsync(SetId setId, CancellationToken cancellationToken) =>
        context.Elements
            .AsNoTracking()
            .Where(element => element.SetId == setId)
            .OrderByDescending(element => element.Position)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<Element?> FindAsync(SetId setId, ElementId elementId, CancellationToken cancellationToken) =>
        context.Elements.SingleOrDefaultAsync(
            element => element.Id == elementId && element.SetId == setId,
            cancellationToken);

    public async Task<Element?> FindForPassingAsync(
        Guid ownerId,
        ElementId elementId,
        CancellationToken cancellationToken) =>
        await context.Elements
            .AsNoTracking()
            .Where(element => element.Id == elementId)
            .Join(
                context.Sets.Where(set => set.OwnerId == ownerId),
                element => element.SetId,
                set => set.Id,
                (element, _) => element)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<int> CountActiveAsync(SetId setId, CancellationToken cancellationToken) =>
        context.Elements.CountAsync(element => element.SetId == setId, cancellationToken);

    public async Task<TResult> ExecuteLockedAsync<TResult>(
        SetId setId,
        Func<int, CancellationToken, Task<TResult>> action,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await LockSetAsync(setId, cancellationToken);

        var activeCount = await context.Elements.CountAsync(element => element.SetId == setId, cancellationToken);

        var result = await action(activeCount, cancellationToken);

        // Ошибка внутри лока - откат: иначе частичные записи (например, зарезервированный ключ
        // идемпотентности) уедут в БД вместе с пустым коммитом.
        if (result is IErrorOr { IsError: true })
        {
            await transaction.RollbackAsync(cancellationToken);
            return result;
        }

        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public void Add(Element element) => context.Elements.Add(element);

    public Task<int> MarkAllDeletedAsync(SetId setId, DateTimeOffset now, CancellationToken cancellationToken) =>
        context.Elements
            .Where(element => element.SetId == setId)
            .ExecuteUpdateAsync(update => update
                .SetProperty(element => element.Audit.DeletedAt, now)
                .SetProperty(element => element.Audit.UpdatedAt, now), cancellationToken);

    public Task<ErrorOr<Success>> SaveChangesAsync(CancellationToken cancellationToken) =>
        SetsSaveChanges.SaveAsync(context, cancellationToken);

    /// <summary>
    /// Блокирует строку набора до конца текущей транзакции.
    /// </summary>
    /// <remarks>
    /// Запрос выполняется ради блокировки: результат не используется, поэтому выборка идёт без отслеживания.
    /// Без <c>FOR UPDATE</c> параллельная вставка могла бы проскочить между подсчётом элементов и их записью.
    /// </remarks>
    private Task LockSetAsync(SetId setId, CancellationToken cancellationToken) =>
        context.Sets
            .FromSqlInterpolated(
                $"SELECT id, owner_id, title, description, created_at, updated_at, deleted_at FROM sets.sets WHERE id = {setId.Value} FOR UPDATE")
            .AsNoTracking()
            .ToListAsync(cancellationToken);
}
