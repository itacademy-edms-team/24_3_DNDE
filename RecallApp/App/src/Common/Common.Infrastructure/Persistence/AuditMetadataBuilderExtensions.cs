using Common.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Common.Infrastructure.Persistence;

/// <summary>
/// Предоставляет настройку хранения <see cref="AuditMetadata"/> в таблице владельца.
/// </summary>
public static class AuditMetadataBuilderExtensions
{
    /// <summary>
    /// Маппит <see cref="AuditMetadata"/>
    /// в колонки <c>created_at</c>, <c>updated_at</c>, <c>deleted_at</c> таблицы владельца
    /// и задаёт глобальный фильтр мягкого удаления.
    /// </summary>
    /// <remarks>
    /// <para>Фильтр скрывает удалённые строки во всех запросах по типу <typeparamref name="TEntity"/>.
    /// Для чтения только удалённых <see cref="SoftDeleteQueryExtensions.OnlyDeleted{TEntity}"/>.</para>
    /// <para>Токен конкурентности задаётся отдельно и только там, где он нужен, через возвращаемый построитель:
    /// <c>builder.OwnsAudit(e => e.Audit).Property(a => a.UpdatedAt).IsConcurrencyToken()</c>.</para>
    /// </remarks>
    /// <typeparam name="TEntity">Тип сущности-владельца.</typeparam>
    /// <param name="builder">Построитель типа сущности-владельца.</param>
    /// <returns>Построитель вложенного типа отметок времени.</returns>
    public static OwnedNavigationBuilder<TEntity, AuditMetadata> OwnsAudit<TEntity>(
        this EntityTypeBuilder<TEntity> builder)
        where TEntity : class, ISoftDeletable
    {
        var owned = builder.OwnsOne(e => e.Audit);
        owned.Property(a => a.CreatedAt).HasColumnName("created_at");
        owned.Property(a => a.UpdatedAt).HasColumnName("updated_at");
        owned.Property(a => a.DeletedAt).HasColumnName("deleted_at");
        
        builder.HasQueryFilter(e => e.Audit.DeletedAt == null);

        return owned;
    }
}
