using Common.Application.Provisioning;
using ErrorOr;
using MediatR;
using Sets.Application.Abstractions;
using Sets.Domain;
using Sets.Domain.Elements;

namespace Sets.Application.Elements;

/// <summary>
/// Создаёт элемент "ввод числа" и ставит его в конец набора.
/// </summary>
/// <param name="SetId">Идентификатор набора.</param>
/// <param name="Content">Содержимое элемента из тела запроса; схему и значения проверяет
/// <see cref="NumberInputContentRequest.ToPayload"/>.</param>
/// <param name="IdempotencyKey">Значение заголовка Idempotency-Key; проверяется на HTTP-слое.</param>
/// <remarks>
/// <para>Элемент всегда встаёт в конец набора: ранг вычисляется после последнего элемента.</para>
/// <para>Лимит элементов и ключ идемпотентности проверяются под локом набора,
/// поэтому параллельные запросы не создают лишних элементов.</para>
/// </remarks>
public sealed record CreateNumberInputCommand(
    SetId SetId,
    NumberInputContentRequest Content,
    string IdempotencyKey)
    : IRequest<ErrorOr<ElementResponse>>
{
    /// <summary>
    /// Идентификатор операции в хранилище идемпотентности (столбец <c>operation</c>).
    /// Значение стабильно: оно уже записано в БД и не должно меняться при переименовании класса.
    /// </summary>
    public const string Operation = "elements.numberInputs.create";
}

public sealed class CreateNumberInputHandler(
    ISetRepository sets,
    IElementRepository elements,
    ISetsIdempotencyStore idempotency,
    IPositionGenerator positionGenerator,
    ICurrentUser currentUser,
    TimeProvider clock)
    : IRequestHandler<CreateNumberInputCommand, ErrorOr<ElementResponse>>
{
    public async Task<ErrorOr<ElementResponse>> Handle(
        CreateNumberInputCommand command,
        CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } ownerId)
            return SetsDomainErrors.Set.UserUnresolved;

        var set = await sets.FindOwnedAsync(command.SetId, ownerId, cancellationToken);
        if (set is null)
            return SetsDomainErrors.Set.NotFound;

        var payload = command.Content.ToPayload();
        if (payload.IsError)
            return payload.Errors;

        var requestHash = CreateElementRequestHash.Compute(payload.Value);
        var now = clock.GetUtcNow();

        return await elements.ExecuteLockedAsync<ErrorOr<ElementResponse>>(
            command.SetId,
            async (activeCount, token) => await idempotency.ExecuteAsync<ElementResponse>(
                ownerId,
                command.IdempotencyKey,
                CreateNumberInputCommand.Operation,
                requestHash,
                operationBody: async innerToken =>
                {
                    // Лимит элементов проверяется под локом набора: число активных элементов зафиксировано.
                    var limit = set.EnsureCanAddElement(activeCount);
                    if (limit.IsError)
                        return limit.Errors;

                    var last = await elements.GetLastAsync(command.SetId, innerToken);
                    var position = SetOrdering.PositionAtEnd(positionGenerator, last);

                    var created = NumberInputElement.Create(command.SetId, position, payload.Value, now);
                    if (created.IsError)
                        return created.Errors;

                    elements.Add(created.Value);
                    set.MarkUpdated(now);

                    var saved = await elements.SaveChangesAsync(innerToken);
                    if (saved.IsError)
                        return saved.Errors;

                    return ElementResponse.From(created.Value);
                },
                token),
            cancellationToken);
    }
}
