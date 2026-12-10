using Common.Application.Provisioning;
using ErrorOr;
using MediatR;
using Sets.Application.Abstractions;
using Sets.Domain;
using Sets.Domain.Elements;

namespace Sets.Application.Elements;

/// <summary>
/// Перемещает элемент любого типа между указанными соседями.
/// </summary>
/// <param name="SetId">Идентификатор набора.</param>
/// <param name="ElementId">Идентификатор перемещаемого элемента.</param>
/// <param name="PreviousId">Сосед перед элементом; <see langword="null"/> - начало набора.</param>
/// <param name="NextId">Сосед после элемента; <see langword="null"/> - конец набора.</param>
/// <remarks>
/// <para>Новый ранг вычисляется между соседями: остальные элементы набора не меняются.</para>
/// <para>Хотя бы один сосед обязателен. Некорректная пара, отсутствующий сосед и отсутствие
/// соседей возвращают <see cref="SetsDomainErrors.Element.OrderNeighboursRequired"/>,
/// <see cref="SetsDomainErrors.Element.OrderInvalid"/> и <see cref="SetsDomainErrors.Element.OrderNeighbourNotFound"/>.</para>
/// <para>Повтор команды с теми же соседями даёт тот же ранг, поэтому ключ идемпотентности не нужен.
/// В случае изменения соседей (например в другом окне) получим ошибку, а не тихий сдвиг элемента.</para>
/// </remarks>
public sealed record MoveElementCommand(SetId SetId, ElementId ElementId, ElementId? PreviousId, ElementId? NextId)
    : IRequest<ErrorOr<ElementResponse>>;

public sealed class MoveElementHandler(
    ISetRepository sets,
    IElementRepository elements,
    IPositionGenerator positionGenerator,
    ICurrentUser currentUser,
    TimeProvider clock)
    : IRequestHandler<MoveElementCommand, ErrorOr<ElementResponse>>
{
    public async Task<ErrorOr<ElementResponse>> Handle(
        MoveElementCommand command,
        CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } ownerId)
            return SetsDomainErrors.Set.UserUnresolved;

        var set = await sets.FindOwnedAsync(command.SetId, ownerId, cancellationToken);
        if (set is null)
            return SetsDomainErrors.Set.NotFound;

        var now = clock.GetUtcNow();

        return await elements.ExecuteLockedAsync<ErrorOr<ElementResponse>>(
            command.SetId,
            async (_, token) =>
            {
                // Мутируемый элемент должен быть в трекинге: список для соседей приходит без отслеживания.
                var element = await elements.FindAsync(command.SetId, command.ElementId, token);
                if (element is null)
                    return SetsDomainErrors.Element.NotFound;

                var current = await elements.ListForOrderingAsync(command.SetId, token);

                var position = SetOrdering.PositionFor(
                    positionGenerator, current, command.ElementId, command.PreviousId, command.NextId);
                if (position.IsError)
                    return position.Errors;

                if (element.Position.Equals(position.Value))
                    return ElementResponse.From(element);

                // Перестановка меняет состав набора, а не содержимое элемента: метка двигается у набора.
                element.MoveTo(position.Value);
                set.MarkUpdated(now);

                var saved = await elements.SaveChangesAsync(token);
                if (saved.IsError)
                    return saved.Errors;

                return ElementResponse.From(element);
            },
            cancellationToken);
    }
}
