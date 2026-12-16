using Common.Application.Pagination;
using Common.Application.Provisioning;
using ErrorOr;
using MediatR;
using Sets.Application.Abstractions;
using Sets.Domain;
using Sets.Domain.Sets;

namespace Sets.Application.Sets;

/// <summary>
/// Возвращает страницу наборов текущего пользователя.
/// </summary>
/// <remarks>
/// Порядок - от новых к старым (<c>created_at DESC, id DESC</c>, ADR 0039).
/// Битый курсор и размер вне диапазона возвращают ошибки
/// <see cref="SetsDomainErrors.Set.CursorInvalid"/> и <see cref="SetsDomainErrors.Set.PageSizeInvalid"/>.
/// </remarks>
/// <param name="Cursor">Непрозрачный курсор предыдущей страницы; <see langword="null"/> - первая страница.</param>
/// <param name="PageSize">Размер страницы; <see langword="null"/> - значение по умолчанию.</param>
public sealed record ListSetsQuery(string? Cursor, int? PageSize)
    : IRequest<ErrorOr<KeysetPage<SetSummaryResponse>>>;

public sealed class ListSetsHandler(ISetRepository repository, ICurrentUser currentUser)
    : IRequestHandler<ListSetsQuery, ErrorOr<KeysetPage<SetSummaryResponse>>>
{
    public async Task<ErrorOr<KeysetPage<SetSummaryResponse>>> Handle(
        ListSetsQuery query,
        CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } ownerId)
            return SetsDomainErrors.Set.UserUnresolved;

        var pageSize = query.PageSize ?? SetPaginationConstraints.DefaultPageSize;
        if (pageSize is < SetPaginationConstraints.MinPageSize or > SetPaginationConstraints.MaxPageSize)
            return SetsDomainErrors.Set.PageSizeInvalid(pageSize);

        SetCursor? cursor = null;
        if (query.Cursor is not null)
        {
            cursor = SetCursor.TryDecode(query.Cursor);
            if (cursor is null)
                return SetsDomainErrors.Set.CursorInvalid;
        }

        // Запрашиваем на одну строчку больше, чтобы убедиться, что это не последняя страница
        var rows = await repository.ListOwnedAsync(ownerId, cursor, pageSize + 1, cancellationToken);

        var hasMore = rows.Count > pageSize;
        var items = hasMore ? rows.Take(pageSize).ToList() : rows;
        var nextCursor = hasMore ? new SetCursor(items[^1].Audit.CreatedAt, items[^1].Id.Value).Encode() : null;

        return new KeysetPage<SetSummaryResponse>(items.Select(SetSummaryResponse.From).ToList(), nextCursor);
    }
}
