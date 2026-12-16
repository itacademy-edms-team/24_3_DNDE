using System.Text.Json;
using ErrorOr;
using Sets.Application.Abstractions;
using Sets.Application.Elements;
using Sets.Contracts;
using Sets.Domain;
using Sets.Domain.Elements;

namespace Sets.Infrastructure.Contracts;

/// <summary>
/// Реализует чтение контента наборов для прохождения.
/// </summary>
/// <remarks>
/// <para>Эталон модуль не отдаёт: проекция проверяемых элементов содержит только вопрос,
/// а сверка выполняется здесь же по текущей версии элемента.</para>
/// <para>Чужой и удалённый набор (элемент) неотличимы: владение проверяется отбором.</para>
/// </remarks>
internal sealed class SetsPassingQuery(
    ISetRepository sets,
    IElementRepository elements,
    IElementAnswerEvaluator evaluator)
    : ISetsPassingQuery
{
    /// <inheritdoc />
    public async Task<ErrorOr<PassingSet>> GetForPassingAsync(
        Guid ownerId,
        Guid setId,
        CancellationToken cancellationToken)
    {
        var set = await sets.FindOwnedAsync(SetId.Create(setId).Value, ownerId, cancellationToken);
        if (set is null)
            return SetsDomainErrors.Set.NotFound;

        var ordered = await elements.ListForOrderingAsync(set.Id, cancellationToken);

        // Заглушки отсеиваются в памяти: признак зависит от содержимого payload, а не от столбца.
        var passing = ordered
            .Where(element => !element.IsStub)
            .Select(ToPassingElement)
            .ToList();

        return new PassingSet(set.Id.Value, set.Title.Value, passing);
    }

    /// <inheritdoc />
    public async Task<ErrorOr<ElementVerdict>> EvaluateAsync(
        Guid ownerId,
        Guid elementId,
        JsonElement answer,
        CancellationToken cancellationToken)
    {
        var id = ElementId.Create(elementId);
        if (id.IsError)
            return SetsDomainErrors.Element.NotFound;

        var element = await elements.FindForPassingAsync(ownerId, id.Value, cancellationToken);
        if (element is null)
            return SetsDomainErrors.Element.NotFound;

        return evaluator.Evaluate(element, answer).Then(verdict => verdict.ToContract());
    }

    private static PassingElement ToPassingElement(Element element) => element switch
    {
        FlashcardElement card => new PassingElement(
            card.Id.Value,
            ElementTypes.Flashcard,
            PassingKind.SelfAssessed,
            card.Payload.Term.Value,
            card.Payload.Definition.Value,
            ElementMediaSlots.ImageIds(card)),

        TextInputElement text => new PassingElement(
            text.Id.Value,
            ElementTypes.TextInput,
            PassingKind.ServerChecked,
            text.Payload.Question.Value,
            null,
            []),

        NumberInputElement number => new PassingElement(
            number.Id.Value,
            ElementTypes.NumberInput,
            PassingKind.ServerChecked,
            number.Payload.Question.Value,
            null,
            []),

        _ => throw new ArgumentOutOfRangeException(nameof(element), element.GetType(), "Unknown element type."),
    };
}
