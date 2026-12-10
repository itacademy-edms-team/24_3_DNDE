using Microsoft.EntityFrameworkCore;
using ErrorOr;
using Sets.Application.Abstractions;
using Sets.Application.Sets;
using Sets.Domain;
using Sets.Domain.Sets;

namespace Sets.Infrastructure.Data;

/// <summary>
/// Реализует хранилище наборов поверх EF Core.
/// </summary>
/// <remarks>
/// Удалённые строки скрывает глобальный фильтр
/// (<see cref="Common.Infrastructure.Persistence.AuditMetadataBuilderExtensions.OwnsAudit{TEntity}"/>).
/// Страница читается keyset-курсором по паре <c>(created_at, id)</c>:
/// сравнение кортежа транслируется в row comparison,
/// по которому работает индекс <c>(owner_id, created_at DESC, id DESC)</c> (ADR 0039).
/// </remarks>
internal sealed class SetRepository(SetsDbContext db) : ISetRepository
{
    public async Task<IReadOnlyList<Set>> ListOwnedAsync(
        Guid ownerId,
        SetCursor? after,
        int take,
        CancellationToken cancellationToken)
    {
        var query = db.Sets
            .AsNoTracking()
            .Where(set => set.OwnerId == ownerId);

        if (after is not null)
        {
            // Курсорная пагинация (ADR 0039): сравнение кортежа ключей, а не смещение.
            // EF.Functions.LessThan транслируется Npgsql-провайдером в row comparison
            // (created_at, id) < (@cursor_created_at, @cursor_id) - по нему работает индекс
            // (owner_id, created_at DESC, id DESC). Идентификатор как обычное поле сравнивать нельзя
            // (нет операторов <), поэтому сравнивается кортеж целиком.
            var cursorCreatedAt = after.CreatedAt;
            var cursorId = after.Id;

            query = query.Where(set => EF.Functions.LessThan(
                ValueTuple.Create(set.Audit.CreatedAt, set.Id),
                ValueTuple.Create(cursorCreatedAt, cursorId)));
        }

        return await query
            .OrderByDescending(set => set.Audit.CreatedAt)
            .ThenByDescending(set => set.Id)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public Task<Set?> FindOwnedAsync(SetId id, Guid ownerId, CancellationToken cancellationToken) =>
        db.Sets.SingleOrDefaultAsync(
            set => set.Id == id && set.OwnerId == ownerId,
            cancellationToken);

    public void Add(Set set) => db.Sets.Add(set);

    public Task<ErrorOr<Success>> SaveChangesAsync(CancellationToken cancellationToken) =>
        SetsSaveChanges.SaveAsync(db, cancellationToken);
}
