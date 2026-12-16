using Common.Domain;
using Microsoft.EntityFrameworkCore;

namespace Common.Infrastructure.Persistence;

/// <summary>
/// Предоставляет запросы к мягко удалённым объектам.
/// </summary>
public static class SoftDeleteQueryExtensions
{
    /// <summary>
    /// Возвращает только мягко удалённые объекты, снимая глобальные фильтры запросов.
    /// </summary>
    /// <remarks>
    /// Глобальный фильтр скрывает удалённые строки; для их чтения необходимо снять фильтр.
    /// Условие идёт по <see cref="AuditMetadata.DeletedAt"/> вложенного типа.
    /// </remarks>
    /// <typeparam name="TEntity">Тип сущности с мягким удалением.</typeparam>
    /// <param name="query">Исходный запрос.</param>
    /// <returns>Запрос удалённых объектов.</returns>
    public static IQueryable<TEntity> OnlyDeleted<TEntity>(this IQueryable<TEntity> query)
        where TEntity : class, ISoftDeletable
        => query.IgnoreQueryFilters().Where(entity => entity.Audit.DeletedAt != null);
}
