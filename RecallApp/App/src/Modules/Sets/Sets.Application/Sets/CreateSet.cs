using Common.Application.Idempotency;
using Common.Application.Provisioning;
using ErrorOr;
using MediatR;
using Sets.Application.Abstractions;
using Sets.Domain;
using Sets.Domain.Sets;

namespace Sets.Application.Sets;

/// <summary>
/// Создаёт пустой набор текущего пользователя.
/// </summary>
/// <param name="Title">Название набора; обязательно.</param>
/// <param name="Description">Описание; <see langword="null"/> и пробельная строка
/// означают отсутствие описания.</param>
/// <param name="IdempotencyKey">Значение заголовка Idempotency-Key; проверяется на HTTP-слое.</param>
public sealed record CreateSetCommand(string? Title, string? Description, string IdempotencyKey)
    : IRequest<ErrorOr<SetResponse>>
{
    /// <summary>
    /// Идентификатор операции в хранилище идемпотентности (столбец <c>operation</c>).
    /// Значение стабильно: оно уже записано в БД и не должно меняться при переименовании класса.
    /// </summary>
    public const string Operation = "sets.create";
}

public sealed class CreateSetHandler(
    ISetRepository repository,
    ISetsIdempotencyStore idempotency,
    ICurrentUser currentUser,
    TimeProvider clock)
    : IRequestHandler<CreateSetCommand, ErrorOr<SetResponse>>
{
    public async Task<ErrorOr<SetResponse>> Handle(CreateSetCommand command, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } ownerId)
            return SetsDomainErrors.Set.UserUnresolved;

        var title = SetTitle.Create(command.Title ?? string.Empty);
        if (title.IsError)
            return title.Errors;

        var description = SetDescription.Create(command.Description ?? string.Empty);
        if (description.IsError)
            return description.Errors;

        // Повтор с тем же ключом и телом вернёт сохранённый ответ, с другим телом - 409 (ADR 0038, ontology §8).
        return await idempotency.ExecuteAsync<SetResponse>(
            ownerId,
            command.IdempotencyKey,
            operation: CreateSetCommand.Operation,
            requestHash: CreateSetRequestHash.Compute(command.Title, command.Description),
            operationBody: async token =>
            {
                var created = Set.Create(ownerId, title.Value, description.Value, clock.GetUtcNow());
                if (created.IsError)
                    return created.Errors;

                repository.Add(created.Value);
                var saved = await repository.SaveChangesAsync(token);
                if (saved.IsError)
                    return saved.Errors;

                return SetResponse.From(created.Value, elementCount: 0);
            },
            cancellationToken);
    }
}
