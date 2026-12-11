using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Common.Domain;
using Sets.Domain;
using Sets.Domain.Elements;

namespace Sets.Infrastructure.Data.Configurations;

/// <summary>
/// Предоставляет конвертеры типизированных идентификаторов и позиции для хранения в PostgreSQL.
/// </summary>
/// <remarks>
/// <para>Идентификатор хранится как <c>uuid</c>; конвертер снимает и надевает обёртку типа.</para>
/// <para>Позиция хранится строкой и проверяется при чтении: повреждённое значение роняет чтение сразу
/// (<see cref="Common.Domain.ErrorOrPersistenceExtensions.UnwrapFromDb{TValue}"/>).</para>
/// </remarks>
internal static class SetsConverters
{
    /// <summary>
    /// Конвертер идентификатора набора: пустой в столбце роняет чтение сразу.
    /// </summary>
    public static readonly ValueConverter<SetId, Guid> SetIdConverter = new(
        id => id.Value,
        value => SetId.Create(value).UnwrapFromDb(value));

    /// <summary>
    /// Конвертер идентификатора элемента: пустой в столбце роняет чтение сразу.
    /// </summary>
    public static readonly ValueConverter<ElementId, Guid> ElementIdConverter = new(
        id => id.Value,
        value => ElementId.Create(value).UnwrapFromDb(value));

    /// <summary>
    /// Конвертер позиции: строка ранга и значение объекта сравниваются и сортируются побайтово.
    /// </summary>
    public static readonly ValueConverter<Position, string> PositionConverter = new(
        position => position.Value,
        value => Sets.Domain.Elements.Position.Create(value).UnwrapFromDb(value));
}
