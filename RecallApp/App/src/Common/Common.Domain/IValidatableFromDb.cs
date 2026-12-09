namespace Common.Domain;

/// <summary>
/// Определяет контракт проверки объекта после материализации из БД.
/// </summary>
/// <remarks>
/// <para>Реализуется агрегатами, дочерними сущностями и составными VO - тем,
/// что хранится в БД несколькими полями и после чтения собирается обратно в объект.</para>
/// <para>Проверку вызывает <c>DbValidationInterceptor</c> из Common.Infrastructure:
/// после того как EF Core заполнил свойства объекта.
/// Испорченные данные сразу выбрасывают исключение - тихо работать с объектом, нарушившим инварианты, нельзя.</para>
/// </remarks>
public interface IValidatableFromDb
{
    /// <summary>
    /// Проверяет инварианты объекта, восстановленного из БД.
    /// </summary>
    /// <exception cref="InvalidOperationException">Прочитанные данные нарушают инварианты объекта.</exception>
    void EnsureValid();
}
