using Common.Application.Provisioning;
using ErrorOr;
using MediatR;
using Media.Contracts;
using Sets.Application.Abstractions;
using Sets.Domain;
using Sets.Domain.Elements;

namespace Sets.Application.Elements;

/// <summary>
/// Заменяет содержимое флеш-карточки целиком.
/// </summary>
/// <param name="SetId">Идентификатор набора.</param>
/// <param name="ElementId">Идентификатор элемента.</param>
/// <param name="Content">Новое содержимое карточки из тела запроса; схему и значения проверяет
/// <see cref="FlashcardContentRequest.ToPayload"/>.</param>
/// <param name="UpdatedAt">Момент последнего изменения в UTC, прочитанный клиентом;
/// <see langword="null"/> - проверка версии не нужна.</param>
/// <remarks>
/// <para>Команда своего типа: элемент другого типа по этому идентификатору даёт <c>Element.TypeMismatch</c>.</para>
/// <para>Устаревшая версия клиента - <c>Element.StaleVersion</c>, а не тихая перезапись чужого изменения.</para>
/// <para>Изображения проверяются до записи. Старые файлы после замены остаются без ссылок
/// и удаляются фоновой чисткой.</para>
/// </remarks>
public sealed record UpdateFlashcardCommand(
    SetId SetId,
    ElementId ElementId,
    FlashcardContentRequest Content,
    DateTimeOffset? UpdatedAt)
    : IRequest<ErrorOr<ElementResponse>>;

public sealed class UpdateFlashcardHandler(
    ISetRepository sets,
    IElementRepository elements,
    IMediaReadiness mediaReadiness,
    ICurrentUser currentUser,
    TimeProvider clock)
    : IRequestHandler<UpdateFlashcardCommand, ErrorOr<ElementResponse>>
{
    public async Task<ErrorOr<ElementResponse>> Handle(
        UpdateFlashcardCommand command,
        CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } ownerId)
            return SetsDomainErrors.Set.UserUnresolved;

        var set = await sets.FindOwnedAsync(command.SetId, ownerId, cancellationToken);
        if (set is null)
            return SetsDomainErrors.Set.NotFound;

        var element = await elements.FindAsync(command.SetId, command.ElementId, cancellationToken);
        if (element is null)
            return SetsDomainErrors.Element.NotFound;

        // Элемент есть, но другого типа.
        if (element is not FlashcardElement card)
            return SetsDomainErrors.Element.TypeMismatch;

        var payload = command.Content.ToPayload();
        if (payload.IsError)
            return payload.Errors;

        // Файлы проверяются до записи: иначе плохая ссылка попадёт в БД и всплывёт позже.
        var ready = await mediaReadiness.EnsureReadyAsync(
            ownerId, ElementMediaSlots.ImageIds(payload.Value), cancellationToken);
        if (ready.IsError)
            return ready.Errors;

        var isUnchanged = payload.Value == card.Payload;
        var now = clock.GetUtcNow();

        var replaced = card.ReplaceContent(payload.Value, command.UpdatedAt, now);
        if (replaced.IsError)
            return replaced.Errors;

        if (!isUnchanged)
        {
            set.MarkUpdated(now);

            // Перезапись слота: тот же `reference`, другой файл.
            var scope = ElementMediaSlots.ElementScope(command.SetId, card.Id);
            card.RegisterDomainEvent(new MediaReferencesChanged(
                ownerId, scope, ElementMediaSlots.For(payload.Value, scope)));
        }

        var saved = await elements.SaveChangesAsync(cancellationToken);
        if (saved.IsError)
            return saved.Errors;

        return ElementResponse.From(card);
    }
}
