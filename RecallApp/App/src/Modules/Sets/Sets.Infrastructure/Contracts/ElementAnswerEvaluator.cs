using System.Text.Json;
using ErrorOr;
using Sets.Application.Abstractions;
using Sets.Domain;
using Sets.Domain.Elements;

namespace Sets.Infrastructure.Contracts;

/// <summary>
/// Читает сырой ответ по типу элемента и сверяет его с эталоном.
/// </summary>
/// <remarks>
/// <para>Адаптер транспорта: JSON-значение становится кандидатом - тем же VO, что эталон, -
/// и уходит в <c>Evaluate</c> самого элемента.</para>
/// <para>Новый проверяемый тип - наследник <see cref="AnswerableElement"/> со своим <c>Evaluate</c>,
/// свой читатель ответа и ветка здесь.</para>
/// </remarks>
internal sealed class ElementAnswerEvaluator : IElementAnswerEvaluator
{
    /// <inheritdoc />
    public ErrorOr<AnswerVerdict> Evaluate(Element element, JsonElement answer)
    {
        if (element is TextInputElement text)
        {
            if (IsBlank(answer))
                return AnswerVerdict.Rejected(text.Reference);

            return ReadText(answer).Then(text.Evaluate);
        }

        if (element is NumberInputElement number)
        {
            if (IsBlank(answer))
                return AnswerVerdict.Rejected(number.Reference);

            return ReadNumber(answer).Then(number.Evaluate);
        }

        return SetsDomainErrors.Element.NotAnswerable;
    }

    /// <summary>
    /// Проверяет, что ответ пуст: значения нет, строка из пробелов.
    /// </summary>
    /// <remarks>Пустой ответ - это попытка: он неверен, но не является ошибкой запроса.</remarks>
    private static bool IsBlank(JsonElement answer) =>
        answer.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined
        || (answer.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(answer.GetString()));

    private static ErrorOr<AcceptedAnswer> ReadText(JsonElement answer) =>
        answer.ValueKind == JsonValueKind.String
            ? AsAnswerInvalid(AcceptedAnswer.Create(answer.GetString() ?? string.Empty))
            : SetsDomainErrors.Element.AnswerInvalid("text answer must be a string");

    private static ErrorOr<NumberValue> ReadNumber(JsonElement answer) => answer.ValueKind switch
    {
        JsonValueKind.Number => AsAnswerInvalid(NumberValue.Create(answer.GetDecimal())),
        JsonValueKind.String => AsAnswerInvalid(NumberValue.Parse(answer.GetString()!)),
        _ => SetsDomainErrors.Element.AnswerInvalid("number answer must be a number or a numeric string"),
    };

    /// <summary>
    /// Переводит отказ фабрики кандидата в ошибку ответа с кодом фабрики.
    /// </summary>
    private static ErrorOr<TValue> AsAnswerInvalid<TValue>(ErrorOr<TValue> result) =>
        result.IsError ? SetsDomainErrors.Element.AnswerInvalid(result.FirstError.Code) : result.Value;
}
