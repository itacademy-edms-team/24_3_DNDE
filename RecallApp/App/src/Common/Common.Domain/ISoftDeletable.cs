namespace Common.Domain;

/// <summary>
/// Определяет контракт объекта с мягким удалением.
/// </summary>
/// <remarks>
/// <para>Реализуется агрегатами и сущностями, у которых отметки времени лежат в <see cref="Audit"/>.
/// Признак удаления и его момент читаются через <see cref="AuditMetadata.IsDeleted"/>
/// и <see cref="AuditMetadata.DeletedAt"/>.</para>
/// </remarks>
public interface ISoftDeletable
{
    /// <summary>Возвращает отметки времени объекта, включая момент мягкого удаления.</summary>
    AuditMetadata Audit { get; }
}
