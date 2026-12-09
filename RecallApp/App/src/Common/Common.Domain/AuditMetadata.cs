using ErrorOr;

namespace Common.Domain;

/// <summary>
/// Представляет служебные временные метки объекта: создание, последнее изменение, мягкое удаление.
/// </summary>
/// <remarks>
/// <para>Публичный метод, изменяющий состояние объекта,
/// возвращает новый экземпляр с тем же <see cref="CreatedAt"/>.</para>
/// <para><see cref="UpdatedAt"/> всегда имеет значение и при создании равен <see cref="CreatedAt"/>.
/// Пренебрегаем нелогичностью во благо индексирования</para>
/// <para>Маппится через <c>OwnsOne</c> в колонки
/// <c>created_at</c>, <c>updated_at</c>, <c>deleted_at</c> таблицы владельца,
/// при чтении срабатывает <see cref="IValidatableFromDb.EnsureValid"/> для Fail Fast.</para>
/// <para>Временные метки хранятся в <see cref="DateTimeOffset"/> с нулевым смещением.</para>
/// </remarks>
public sealed class AuditMetadata : IValidatableFromDb
{
    /// <summary>Возвращает момент создания объекта.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Возвращает момент последнего изменения объекта.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Возвращает момент мягкого удаления объекта; <see langword="null"/> - объект не удалён.</summary>
    public DateTimeOffset? DeletedAt { get; private set; }

    /// <summary>Возвращает признак мягкого удаления объекта.</summary>
    public bool IsDeleted => DeletedAt.HasValue;

    /// <summary>
    /// Инициализирует пустой объект для Entity Framework Core.
    /// </summary>
    private AuditMetadata() { }

    private AuditMetadata(DateTimeOffset createdAt, DateTimeOffset updatedAt, DateTimeOffset? deletedAt)
    {
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
        DeletedAt = deletedAt;
    }

    /// <summary>
    /// Создаёт временные метки нового объекта.
    /// </summary>
    /// <param name="now">Момент создания.</param>
    /// <returns>Отметки времени нового объекта.</returns>
    public static AuditMetadata Create(DateTimeOffset now) => new(now, now, null);

    /// <summary>
    /// Фиксирует момент последнего изменения.
    /// </summary>
    /// <param name="now">Момент изменения.</param>
    /// <returns>Новый экземпляр с обновлённым <see cref="UpdatedAt"/>.</returns>
    public AuditMetadata MarkUpdated(DateTimeOffset now) => new(CreatedAt, now, DeletedAt);

    /// <summary>
    /// Фиксирует момент мягкого удаления.
    /// </summary>
    /// <param name="now">Момент удаления.</param>
    /// <returns>Новый экземпляр с заполненным <see cref="DeletedAt"/>,
    /// либо этот же экземпляр, если объект уже удалён: повторная пометка дату не меняет.</returns>
    public AuditMetadata MarkDeleted(DateTimeOffset now) => DeletedAt.HasValue ? this : new(CreatedAt, UpdatedAt, now);

    /// <summary>
    /// Проверяет правила для свойств объекта.
    /// </summary>
    private static ErrorOr<Success> Validate(DateTimeOffset createdAt, DateTimeOffset updatedAt, DateTimeOffset? deletedAt)
    {
        List<Error>? errors = null;

        if (updatedAt < createdAt)
            (errors ??= []).Add(CommonErrors.Audit.UpdatedBeforeCreated);

        if (deletedAt is not null && deletedAt < createdAt)
            (errors ??= []).Add(CommonErrors.Audit.DeletedBeforeCreated);

        return errors is null ? Result.Success : errors;
    }

    /// <inheritdoc />
    void IValidatableFromDb.EnsureValid() => Validate(CreatedAt, UpdatedAt, DeletedAt).UnwrapFromDb(this);

    /// <summary>
    /// Возвращает строкове представление объекта служебных временных меток.
    /// </summary>
    /// <remarks>
    /// Значения отметок времени в формате ISO 8601.
    /// </remarks>
    public override string ToString() =>
        $"AuditMetadata {{ CreatedAt = {CreatedAt:o}; UpdatedAt = {UpdatedAt:o}; DeletedAt = {(DeletedAt is null ? "null" : DeletedAt.Value.ToString("o"))} }}";
}
