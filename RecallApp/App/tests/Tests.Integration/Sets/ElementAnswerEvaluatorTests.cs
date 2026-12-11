using System.Text.Json;
using Sets.Domain;
using Sets.Domain.Elements;
using Sets.Infrastructure.Contracts;

namespace Tests.Integration.Sets;

/// <summary>
/// Диспетчер сверки: сырой ответ становится кандидатом своего типа либо ошибкой ответа.
/// </summary>
public sealed class ElementAnswerEvaluatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 0, 0, TimeSpan.Zero);

    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static TextInputElement TextElement() =>
        TextInputElement.Create(
            SetId.New(),
            Position.Create("0|a:").Value,
            TextInputPayload.Create("Столица Франции?", ["Париж"]).Value,
            Now).Value;

    private static NumberInputElement NumberElement() =>
        NumberInputElement.Create(
            SetId.New(),
            Position.Create("0|a:").Value,
            NumberInputPayload.Create("Сколько?", 3.14m, ToleranceType.Absolute, 0.02m).Value,
            Now).Value;

    private static FlashcardElement Card() =>
        FlashcardElement.Create(
            SetId.New(),
            Position.Create("0|a:").Value,
            FlashcardPayload.Create("кот", "cat").Value,
            Now).Value;

    [Fact]
    public void Text_AnswerString_BecomesCandidate()
    {
        var verdict = new ElementAnswerEvaluator().Evaluate(TextElement(), Json("\"париж\""));

        Assert.False(verdict.IsError);
        Assert.Equal(AnswerMatch.Accepted, verdict.Value.Match);
        Assert.Equal("Париж", verdict.Value.Reference);
    }

    [Theory]
    [InlineData("\"\"")]
    [InlineData("\"   \"")]
    [InlineData("null")]
    public void Text_BlankAnswer_IsRejectedNotError(string answer)
    {
        var verdict = new ElementAnswerEvaluator().Evaluate(TextElement(), Json(answer));

        Assert.False(verdict.IsError);
        Assert.Equal(AnswerMatch.Rejected, verdict.Value.Match);
    }

    [Theory]
    [InlineData("5", "text answer must be a string")]
    [InlineData("true", "text answer must be a string")]
    public void Text_AnswerOfWrongKind_IsAnswerInvalid(string answer, string reason)
    {
        var result = new ElementAnswerEvaluator().Evaluate(TextElement(), Json(answer));

        Assert.True(result.IsError);
        Assert.Equal("Element.AnswerInvalid", result.FirstError.Code);
        Assert.Contains(reason, result.FirstError.Description);
        Assert.Equal("body.answer", result.FirstError.Metadata!["target"]);
    }

    [Fact]
    public void Text_AnswerTooLong_IsAnswerInvalidWithFactoryCode()
    {
        var result = new ElementAnswerEvaluator().Evaluate(TextElement(), Json($"\"{new string('я', 50)}\""));

        Assert.True(result.IsError);
        Assert.Equal("Element.AnswerInvalid", result.FirstError.Code);
        Assert.Contains("Element.AnswerTooLong", result.FirstError.Description);
    }

    [Fact]
    public void Number_JsonNumberAndNumericString_BecomeCandidate()
    {
        var element = NumberElement();

        var fromNumber = new ElementAnswerEvaluator().Evaluate(element, Json("3.16"));
        var fromString = new ElementAnswerEvaluator().Evaluate(element, Json("\"3,16\""));

        Assert.Equal(AnswerMatch.Accepted, fromNumber.Value.Match);
        Assert.Equal(AnswerMatch.Accepted, fromString.Value.Match);
        Assert.Equal("+0.03", new ElementAnswerEvaluator().Evaluate(element, Json("3.17")).Value.Deviation);
    }

    [Theory]
    [InlineData("\"abc\"", "Element.AnswerInvalid")]
    [InlineData("\"3,14,15\"", "Element.AnswerInvalid")]
    [InlineData("1234567890123", "Element.ValueInvalid")]
    public void Number_AnswerThatIsNotAValue_IsAnswerInvalid(string answer, string factoryCode)
    {
        var result = new ElementAnswerEvaluator().Evaluate(NumberElement(), Json(answer));

        Assert.True(result.IsError);
        Assert.Equal("Element.AnswerInvalid", result.FirstError.Code);
        Assert.Contains(factoryCode, result.FirstError.Description);
    }

    [Fact]
    public void Number_AnswerOfWrongKind_IsAnswerInvalid()
    {
        var result = new ElementAnswerEvaluator().Evaluate(NumberElement(), Json("true"));

        Assert.True(result.IsError);
        Assert.Equal("Element.AnswerInvalid", result.FirstError.Code);
        Assert.Contains("number answer must be", result.FirstError.Description);
    }

    [Fact]
    public void Flashcard_HasNoReference_IsNotAnswerable()
    {
        var result = new ElementAnswerEvaluator().Evaluate(Card(), Json("\"кот\""));

        Assert.True(result.IsError);
        Assert.Equal("Element.NotAnswerable", result.FirstError.Code);
        Assert.Equal("body", result.FirstError.Metadata!["target"]);
    }
}
