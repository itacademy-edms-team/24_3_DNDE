using Common.Domain;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Common.Infrastructure.Persistence;

/// <summary>
/// Проверяет инварианты объектов при материализации их из БД.
/// </summary>
/// <remarks>
/// <para>Вызывает <see cref="IValidatableFromDb.EnsureValid"/> после того,
/// как EF Core заполнил свойства объекта. Подключается к контексту один раз - как interceptor.</para>
/// <para>Испорченные данные роняют чтение сразу:
/// тихо работать с объектом, нарушившим инварианты, нельзя.</para>
/// </remarks>
public sealed class DbValidationInterceptor : IMaterializationInterceptor
{
    /// <summary>
    /// Проверяет материализованный объект, если он поддерживает контракт <see cref="IValidatableFromDb"/>.
    /// </summary>
    /// <param name="interceptionData">Данные материализации.</param>
    /// <param name="entity">Объект с заполненными свойствами.</param>
    /// <returns>Тот же объект без изменений.</returns>
    public object InitializedInstance(MaterializationInterceptionData interceptionData, object entity)
    {
        if (entity is IValidatableFromDb validatable)
            validatable.EnsureValid();

        return entity;
    }
}
