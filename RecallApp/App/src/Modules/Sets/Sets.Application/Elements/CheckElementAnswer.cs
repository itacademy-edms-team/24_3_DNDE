using System.Text.Json;
using Common.Application.Provisioning;
using ErrorOr;
using MediatR;
using Sets.Application.Abstractions;
using Sets.Contracts;
using Sets.Domain;
using Sets.Domain.Elements;

namespace Sets.Application.Elements;

/// <summary>
/// Сверяет ответ с элементом без сессии и записей — для предпросмотра владельца.
/// </summary>
/// <param name="SetId">Идентификатор набора.</param>
/// <param name="ElementId">Идентификатор элемента.</param>
/// <param name="Answer">Ответ как JSON-значение; отсутствие значения - пустой ответ.</param>
/// <remarks>
/// <para>Чистая функция: прогресс и SRS не затрагивает, ключ идемпотентности не нужен.</para>
/// <para>Маршрут один для всех проверяемых типов: тип элемента берётся из хранилища.</para>
/// </remarks>
public sealed record CheckElementAnswerCommand(
    SetId SetId,
    ElementId ElementId,
    JsonElement Answer)
    : IRequest<ErrorOr<ElementVerdict>>;

public sealed class CheckElementAnswerHandler(
    ISetRepository sets,
    IElementRepository elements,
    ICurrentUser currentUser,
    IElementAnswerEvaluator evaluator)
    : IRequestHandler<CheckElementAnswerCommand, ErrorOr<ElementVerdict>>
{
    public async Task<ErrorOr<ElementVerdict>> Handle(
        CheckElementAnswerCommand command,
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

        return evaluator.Evaluate(element, command.Answer).Then(verdict => verdict.ToContract());
    }
}
