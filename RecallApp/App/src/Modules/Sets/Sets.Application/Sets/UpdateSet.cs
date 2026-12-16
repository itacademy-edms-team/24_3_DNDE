using Common.Application.Provisioning;
using ErrorOr;
using MediatR;
using Sets.Application.Abstractions;
using Sets.Domain;
using Sets.Domain.Sets;

namespace Sets.Application.Sets;

/// <summary>
/// Заменяет название и описание набора целиком.
/// </summary>
/// <param name="Id">Идентификатор набора.</param>
/// <param name="Title">Новое название; обязательно.</param>
/// <param name="Description">Новое описание; <see langword="null"/> и пробельная строка
/// означают отсутствие описания.</param>
/// <param name="UpdatedAt">Момент последнего изменения в UTC, прочитанный клиентом;
/// <see langword="null"/> - проверка версии не нужна.</param>
/// <remarks>
/// <para>Запрос присылает полное состояние набора: непереданное поле не сохраняется, а заменяется.</para>
/// </remarks>
public sealed record UpdateSetCommand(SetId Id, string? Title, string? Description, DateTimeOffset? UpdatedAt)
    : IRequest<ErrorOr<SetResponse>>;

public sealed class UpdateSetHandler(
    ISetRepository repository,
    IElementRepository elements,
    ICurrentUser currentUser,
    TimeProvider clock)
    : IRequestHandler<UpdateSetCommand, ErrorOr<SetResponse>>
{
    public async Task<ErrorOr<SetResponse>> Handle(UpdateSetCommand command, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } ownerId)
            return SetsDomainErrors.Set.UserUnresolved;

        var set = await repository.FindOwnedAsync(command.Id, ownerId, cancellationToken);
        if (set is null)
            return SetsDomainErrors.Set.NotFound;

        var title = SetTitle.Create(command.Title ?? string.Empty);
        if (title.IsError)
            return title.Errors;

        var description = SetDescription.Create(command.Description ?? string.Empty);
        if (description.IsError)
            return description.Errors;

        var replaced = set.Replace(title.Value, description.Value, command.UpdatedAt, clock.GetUtcNow());
        if (replaced.IsError)
            return replaced.Errors;

        var saved = await repository.SaveChangesAsync(cancellationToken);
        if (saved.IsError)
            return saved.Errors;

        var elementCount = await elements.CountActiveAsync(set.Id, cancellationToken);
        return SetResponse.From(set, elementCount);
    }
}
