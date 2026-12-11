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
/// <c>created_at</c>, <c>updated_at</c>, <c>deleted_at</c> таблицы владельца.
/// <para>Временные метки хранятся в <see cref="DateTimeOffset"/> в UTC с нулевым смещением.</para>
/// </remarks>
public sealed class AuditMetadata
{
    /// <summary>Возвращает момент создания объекта в UTC.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Возвращает момент последнего изменения объекта в UTC.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Возвращает момент мягкого удаления объекта в UTC; <see langword="null"/> - объект не удалён.</summary>
    public DateTimeOffset? DeletedAt { get; private set; }

    /// <summary>Возвращает признак мягкого удаления объекта.</summary>
    public bool IsDeleted => DeletedAt.HasValue;

    /// <summary>
    /// Инициализирует временные метки заданными значениями.
    /// </summary>
    /// <remarks>
    /// <para>Конструктор единственный: его вызывает и Entity Framework Core при чтении из БД,
    /// поэтому невозможный порядок меток проверяется здесь исключением, а не доменной ошибкой.</para>
    /// <para>Параметры названы по свойствам: Entity Framework Core привязывает их к свойствам по имени.</para>
    /// </remarks>
    /// <param name="createdAt">Момент создания в UTC.</param>
    /// <param name="updatedAt">Момент последнего изменения в UTC.</param>
    /// <param name="deletedAt">Момент мягкого удаления в UTC; <see langword="null"/> - объект не удалён.</param>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="updatedAt"/> или <paramref name="deletedAt"/> раньше <paramref name="createdAt"/>.
    /// </exception>
    private AuditMetadata(DateTimeOffset createdAt, DateTimeOffset updatedAt, DateTimeOffset? deletedAt)
    {
        if (updatedAt < createdAt)
            throw new InvalidOperationException(
                $"{CommonErrors.Audit.UpdatedBeforeCreated.Code}: UpdatedAt ({updatedAt:o}) is earlier than CreatedAt ({createdAt:o}).");

        if (deletedAt < createdAt)
            throw new InvalidOperationException(
                $"{CommonErrors.Audit.DeletedBeforeCreated.Code}: DeletedAt ({deletedAt:o}) is earlier than CreatedAt ({createdAt:o}).");

        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
        DeletedAt = deletedAt;
    }

    /// <summary>
    /// Создаёт временные метки нового объекта.
    /// </summary>
    /// <param name="utcNow">Момент создания в UTC.</param>
    /// <returns>Отметки времени нового объекта.</returns>
    public static AuditMetadata Create(DateTimeOffset utcNow) => new(utcNow, utcNow, null);

    /// <summary>
    /// Фиксирует момент последнего изменения.
    /// </summary>
    /// <remarks>
    /// Момент раньше <see cref="CreatedAt"/> невозможен и приводит к исключению конструктора.
    /// </remarks>
    /// <param name="utcNow">Момент изменения в UTC.</param>
    /// <returns>Новый экземпляр с обновлённым <see cref="UpdatedAt"/>.</returns>
    public AuditMetadata MarkUpdated(DateTimeOffset utcNow) => new(CreatedAt, utcNow, DeletedAt);

    /// <summary>
    /// Фиксирует момент мягкого удаления.
    /// </summary>
    /// <remarks>
    /// Момент раньше <see cref="CreatedAt"/> невозможен и приводит к исключению конструктора.
    /// </remarks>
    /// <param name="utcNow">Момент удаления в UTC.</param>
    /// <returns>Новый экземпляр с заполненным <see cref="DeletedAt"/> и <see cref="UpdatedAt"/>,
    /// равными моменту удаления, либо этот же экземпляр, если объект уже удалён (повторная пометка дату не меняет).</returns>
    public AuditMetadata MarkDeleted(DateTimeOffset utcNow) => DeletedAt.HasValue ? this : new(CreatedAt, utcNow, utcNow);

    /// <summary>
    /// Возвращает строковое представление объекта служебных временных меток.
    /// </summary>
    /// <remarks>
    /// Значения отметок времени в формате ISO 8601.
    /// </remarks>
    public override string ToString() =>
        $"AuditMetadata {{ CreatedAt = {CreatedAt:o}; UpdatedAt = {UpdatedAt:o}; DeletedAt = {(DeletedAt is null ? "null" : DeletedAt.Value.ToString("o"))} }}";
}
