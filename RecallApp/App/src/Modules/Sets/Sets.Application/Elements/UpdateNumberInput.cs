using Common.Application.Provisioning;
using ErrorOr;
using MediatR;
using Sets.Application.Abstractions;
using Sets.Domain;
using Sets.Domain.Elements;

namespace Sets.Application.Elements;

/// <summary>
/// Заменяет содержимое элемента "ввод числа" целиком.
/// </summary>
/// <param name="SetId">Идентификатор набора.</param>
/// <param name="ElementId">Идентификатор элемента.</param>
/// <param name="Content">Новое содержимое элемента из тела запроса; схему и значения проверяет
/// <see cref="NumberInputContentRequest.ToPayload"/>.</param>
/// <param name="UpdatedAt">Момент последнего изменения в UTC, прочитанный клиентом;
/// <see langword="null"/> - проверка версии не нужна.</param>
/// <remarks>
/// <para>Команда своего типа: элемент другого типа по этому идентификатору даёт <c>Element.TypeMismatch</c>.</para>
/// <para>Устаревшая версия клиента - <c>Element.StaleVersion</c>, а не тихая перезапись чужого изменения.</para>
/// </remarks>
public sealed record UpdateNumberInputCommand(
    SetId SetId,
    ElementId ElementId,
    NumberInputContentRequest Content,
    DateTimeOffset? UpdatedAt)
    : IRequest<ErrorOr<ElementResponse>>;

public sealed class UpdateNumberInputHandler(
    ISetRepository sets,
    IElementRepository elements,
    ICurrentUser currentUser,
    TimeProvider clock)
    : IRequestHandler<UpdateNumberInputCommand, ErrorOr<ElementResponse>>
{
    public async Task<ErrorOr<ElementResponse>> Handle(
        UpdateNumberInputCommand command,
        CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } ownerId)
            return SetsDomainErrors.Set.UserUnresolved;

        var set = await sets.FindOwnedAsync(command.SetId, ownerId, cancellationToken);
        if (set is null)
            return SetsDomainErrors.Set.NotFound;

        var found = await elements.FindAsync(command.SetId, command.ElementId, cancellationToken);
        if (found is null)
            return SetsDomainErrors.Element.NotFound;

        // Элемент есть, но другого типа.
        if (found is not NumberInputElement element)
            return SetsDomainErrors.Element.TypeMismatch;

        var payload = command.Content.ToPayload();
        if (payload.IsError)
            return payload.Errors;

        var isUnchanged = payload.Value == element.Payload;
        var now = clock.GetUtcNow();

        var replaced = element.ReplaceContent(payload.Value, command.UpdatedAt, now);
        if (replaced.IsError)
            return replaced.Errors;

        if (!isUnchanged)
            set.MarkUpdated(now);

        var saved = await elements.SaveChangesAsync(cancellationToken);
        if (saved.IsError)
            return saved.Errors;

        return ElementResponse.From(element);
    }
}
