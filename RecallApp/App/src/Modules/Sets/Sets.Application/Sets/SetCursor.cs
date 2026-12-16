using Common.Application.Pagination;
using Sets.Domain;

namespace Sets.Application.Sets;

/// <summary>
/// Представляет курсор постраничной выдачи списка наборов.
/// </summary>
/// <remarks>
/// Хранит ключ сортировки <c>created_at DESC, id DESC</c> (ADR 0039).
/// Идентификатор нужен как tie-breaker для наборов, созданных в одну микросекунду.
/// Клиент получает курсор непрозрачно и не занимается его разбором.
/// </remarks>
/// <param name="CreatedAt">Момент создания курсора в UTC.</param>
/// <param name="Id">Идентификатор набора, по которому работает курсор; в курсоре хранится как <see cref="Guid"/>.</param>
public sealed record SetCursor(DateTimeOffset CreatedAt, Guid Id)
{
    /// <summary>
    /// Кодирует курсор в непрозрачную строку для клиента.
    /// </summary>
    /// <returns>Строка курсора.</returns>
    public string Encode() => CursorCodec.Encode(this);

    /// <summary>
    /// Разбирает курсор и проверяет его содержимое.
    /// </summary>
    /// <param name="cursor">Непрозрачная строка от клиента.</param>
    /// <returns>Курсор или <see langword="null"/>, если строка повреждена, обязательные поля
    /// отсутствуют или время в ней не в UTC (смещение не <c>+00:00</c>).</returns>
    /// <remarks>
    /// Возвращается <see langword="null"/>, а не пустая страница:
    /// чтобы отличить отсутствие данных от испорченного курсора.
    /// </remarks>
    public static SetCursor? TryDecode(string? cursor)
    {
        if (!CursorCodec.TryDecode<SetCursor>(cursor, out var decoded) || decoded is null)
            return null;

        return decoded.IsValid ? decoded : null;
    }

    private bool IsValid =>
        Id != Guid.Empty
        && CreatedAt != default
        && CreatedAt.Offset == TimeSpan.Zero;
}
