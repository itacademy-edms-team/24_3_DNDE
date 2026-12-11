using Common.Application.Idempotency;
using Common.Application.Provisioning;
using ErrorOr;
using MediatR;
using Media.Contracts;
using Sets.Application.Abstractions;
using Sets.Domain;
using Sets.Domain.Elements;

namespace Sets.Application.Elements;

/// <summary>
/// Создаёт флеш-карточку и ставит её в конец набора.
/// </summary>
/// <param name="SetId">Идентификатор набора.</param>
/// <param name="Content">Содержимое карточки из тела запроса; схему и значения проверяет
/// <see cref="FlashcardContentRequest.ToPayload"/>.</param>
/// <param name="IdempotencyKey">Значение заголовка Idempotency-Key; проверяется на HTTP-слое.</param>
/// <remarks>
/// <para>Элемент всегда встаёт в конец набора: ранг вычисляется после последнего элемента.</para>
/// <para>Лимит элементов и ключ идемпотентности проверяются под локом набора,
/// поэтому параллельные запросы не создают лишних элементов.</para>
/// </remarks>
public sealed record CreateFlashcardCommand(
    SetId SetId,
    FlashcardContentRequest Content,
    string IdempotencyKey)
    : IRequest<ErrorOr<ElementResponse>>
{
    /// <summary>
    /// Идентификатор операции в хранилище идемпотентности (столбец <c>operation</c>).
    /// Значение стабильно: оно уже записано в БД и не должно меняться при переименовании класса.
    /// </summary>
    public const string Operation = "elements.flashcards.create";
}

public sealed class CreateFlashcardHandler(
    ISetRepository sets,
    IElementRepository elements,
    ISetsIdempotencyStore idempotency,
    IMediaReadiness mediaReadiness,
    IPositionGenerator positionGenerator,
    ICurrentUser currentUser,
    TimeProvider clock)
    : IRequestHandler<CreateFlashcardCommand, ErrorOr<ElementResponse>>
{
    public async Task<ErrorOr<ElementResponse>> Handle(
        CreateFlashcardCommand command,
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

        // Файлы проверяются до записи: иначе плохая ссылка попадёт в БД и всплывёт позже.
        var ready = await mediaReadiness.EnsureReadyAsync(
            ownerId, ElementMediaSlots.ImageIds(payload.Value), cancellationToken);
        if (ready.IsError)
            return ready.Errors;

        var requestHash = CreateElementRequestHash.Compute(payload.Value);
        var now = clock.GetUtcNow();

        return await elements.ExecuteLockedAsync<ErrorOr<ElementResponse>>(
            command.SetId,
            async (activeCount, token) => await idempotency.ExecuteAsync<ElementResponse>(
                ownerId,
                command.IdempotencyKey,
                CreateFlashcardCommand.Operation,
                requestHash,
                operationBody: async innerToken =>
                {
                    // Лимит элементов проверяется под локом набора: число активных элементов зафиксировано.
                    var limit = set.EnsureCanAddElement(activeCount);
                    if (limit.IsError)
                        return limit.Errors;

                    var last = await elements.GetLastAsync(command.SetId, innerToken);
                    var position = SetOrdering.PositionAtEnd(positionGenerator, last);

                    var created = FlashcardElement.Create(command.SetId, position, payload.Value, now);
                    if (created.IsError)
                        return created.Errors;

                    elements.Add(created.Value);
                    set.MarkUpdated(now);

                    // Событие регистрируется на сущность, а в outbox его превратит interceptor (ADR 0040).
                    var scope = ElementMediaSlots.ElementScope(command.SetId, created.Value.Id);
                    created.Value.RegisterDomainEvent(new MediaReferencesChanged(
                        ownerId, scope, ElementMediaSlots.For(payload.Value, scope)));

                    var saved = await elements.SaveChangesAsync(innerToken);
                    if (saved.IsError)
                        return saved.Errors;

                    return ElementResponse.From(created.Value);
                },
                token),
            cancellationToken);
    }
}
