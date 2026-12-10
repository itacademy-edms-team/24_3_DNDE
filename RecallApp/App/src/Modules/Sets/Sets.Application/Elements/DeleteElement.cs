using Common.Application.Provisioning;
using ErrorOr;
using MediatR;
using Media.Contracts;
using Sets.Application.Abstractions;
using Sets.Domain;
using Sets.Domain.Elements;

namespace Sets.Application.Elements;

/// <summary>
/// Удаляет элемент набора любого типа.
/// </summary>
/// <param name="SetId">Идентификатор набора.</param>
/// <param name="ElementId">Идентификатор элемента.</param>
/// <param name="UpdatedAt">Момент последнего изменения в UTC, прочитанный клиентом;
/// <see langword="null"/> - проверка версии не нужна.</param>
/// <remarks>
/// <para>Удаление мягкое: элемент исчезает из выдачи, но строка остаётся до фоновой чистки.</para>
/// <para>Позиции соседей не меняются - в порядке остаётся пропуск;
/// плотная перенумерация не нужна (онтология §6.5).</para>
/// <para>Устаревшая версия клиента - <c>Element.StaleVersion</c>, а не тихое удаление чужого изменения.</para>
/// </remarks>
public sealed record DeleteElementCommand(SetId SetId, ElementId ElementId, DateTimeOffset? UpdatedAt)
    : IRequest<ErrorOr<Deleted>>;

public sealed class DeleteElementHandler(
    ISetRepository sets,
    IElementRepository elements,
    ICurrentUser currentUser,
    TimeProvider clock)
    : IRequestHandler<DeleteElementCommand, ErrorOr<Deleted>>
{
    public async Task<ErrorOr<Deleted>> Handle(DeleteElementCommand command, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } ownerId)
            return SetsDomainErrors.Set.UserUnresolved;

        var set = await sets.FindOwnedAsync(command.SetId, ownerId, cancellationToken);
        if (set is null)
            return SetsDomainErrors.Set.NotFound;

        var now = clock.GetUtcNow();

        return await elements.ExecuteLockedAsync<ErrorOr<Deleted>>(
            command.SetId,
            async (_, token) =>
            {
                var element = await elements.FindAsync(command.SetId, command.ElementId, token);
                if (element is null)
                    return SetsDomainErrors.Element.NotFound;

                var deleted = element.MarkDeleted(now, command.UpdatedAt);
                if (deleted.IsError)
                    return deleted.Errors;

                // Элемент исчезает - его слоты надо снять: пустой набор означает «отвязать всё».
                element.RegisterDomainEvent(new MediaReferencesChanged(
                    ownerId, ElementMediaSlots.ElementScope(command.SetId, element.Id), []));

                set.MarkUpdated(now);

                var saved = await elements.SaveChangesAsync(token);
                if (saved.IsError)
                    return saved.Errors;

                return Result.Deleted;
            },
            cancellationToken);
    }
}
