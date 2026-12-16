using Sets.Application.Elements;
using Sets.Domain.Elements;

namespace Tests.Integration.Sets;

/// <summary>
/// Граница HTTP для составных value objects: документы запроса проверяют схему
/// (ключи на месте, элементы массива - строки) и передают фабрике содержимого значения без null.
/// </summary>
public sealed class ElementContentRequestsTests
{
    [Fact]
    public void TextInputContentRequest_MissingQuestion_ReturnsPayloadInvalid()
    {
        var result = new TextInputContentRequest(null, ["Париж"], null).ToPayload();

        Assert.Equal("Element.PayloadInvalid", result.FirstError.Code);
        Assert.Equal("element.payload", result.FirstError.Metadata!["target"]);
    }

    [Fact]
    public void TextInputContentRequest_MissingAnswers_ReturnsPayloadInvalid()
    {
        var result = new TextInputContentRequest("Столица Франции?", null, null).ToPayload();

        Assert.Equal("Element.PayloadInvalid", result.FirstError.Code);
    }

    [Fact]
    public void TextInputContentRequest_NullAnswerItem_ReturnsPayloadInvalid()
    {
        var result = new TextInputContentRequest("Столица Франции?", ["Париж", null!], null).ToPayload();

        Assert.Equal("Element.PayloadInvalid", result.FirstError.Code);
    }

    [Fact]
    public void TextInputContentRequest_UnknownRule_ReturnsMatchingRuleInvalid()
    {
        var result = new TextInputContentRequest("Вопрос", ["ответ"], "strict").ToPayload();

        Assert.Equal("Element.MatchingRuleInvalid", result.FirstError.Code);
        Assert.Equal("element.payload.matchingRule", result.FirstError.Metadata!["target"]);
    }

    [Fact]
    public void TextInputContentRequest_ValueRuleBreak_ReturnsFactoryError()
    {
        var tenAnswers = Enumerable.Range(1, 10).Select(index => index.ToString()).ToArray();

        var result = new TextInputContentRequest("Вопрос", tenAnswers, null).ToPayload();

        Assert.Equal("Element.AnswerCountInvalid", result.FirstError.Code);
    }

    [Fact]
    public void TextInputContentRequest_ValidBody_CreatesNormalizedPayload()
    {
        var implicitRule = new TextInputContentRequest(" Столица Франции? ", [" Париж ", ""], null).ToPayload();
        var explicitRule = new TextInputContentRequest("Столица Франции?", ["Париж"], "Exact").ToPayload();

        Assert.False(implicitRule.IsError);
        Assert.Equal("Столица Франции?", implicitRule.Value.Question.Value);
        Assert.Equal(new[] { "Париж", "" }, implicitRule.Value.AcceptedAnswers.Select(answer => answer.Value).ToArray());
        Assert.Equal(TextInputMatchingRule.IgnoreCase, implicitRule.Value.MatchingRule);

        Assert.False(explicitRule.IsError);
        Assert.Equal(TextInputMatchingRule.Exact, explicitRule.Value.MatchingRule);
    }

    [Fact]
    public void UpdateTextInputRequest_Content_RepeatsBodyFields()
    {
        var request = new UpdateTextInputRequest("Вопрос", ["ответ"], "exact", DateTimeOffset.UnixEpoch);

        var content = request.Content;

        Assert.Equal(request.Question, content.Question);
        Assert.Equal(request.AcceptedAnswers, content.AcceptedAnswers);
        Assert.Equal(request.MatchingRule, content.MatchingRule);
    }

    [Fact]
    public void NumberInputContentRequest_MissingQuestion_ReturnsPayloadInvalid()
    {
        var result = new NumberInputContentRequest(null, 4m, null).ToPayload();

        Assert.Equal("Element.PayloadInvalid", result.FirstError.Code);
        Assert.Equal("element.payload", result.FirstError.Metadata!["target"]);
    }

    [Fact]
    public void NumberInputContentRequest_MissingTolerance_UsesAbsoluteZero()
    {
        var noTolerance = new NumberInputContentRequest("Сколько?", 4m, null).ToPayload();
        var noToleranceValue = new NumberInputContentRequest("Сколько?", 4m, new ToleranceRequest("Percent", null)).ToPayload();

        Assert.False(noTolerance.IsError);
        Assert.Equal(ToleranceType.Absolute, noTolerance.Value.Tolerance.Type);
        Assert.Equal(0m, noTolerance.Value.Tolerance.Value);

        Assert.False(noToleranceValue.IsError);
        Assert.Equal(ToleranceType.Percent, noToleranceValue.Value.Tolerance.Type);
        Assert.Equal(0m, noToleranceValue.Value.Tolerance.Value);
    }

    [Theory]
    [InlineData("Foo")]
    [InlineData("")]
    public void NumberInputContentRequest_UnknownToleranceType_ReturnsToleranceTypeInvalid(string? type)
    {
        var result = new NumberInputContentRequest("Сколько?", 4m, new ToleranceRequest(type, 0m)).ToPayload();

        Assert.Equal("Element.ToleranceTypeInvalid", result.FirstError.Code);
        Assert.Equal("element.payload.tolerance.type", result.FirstError.Metadata!["target"]);
    }

    [Fact]
    public void NumberInputContentRequest_ValueRuleBreak_ReturnsFactoryError()
    {
        var badValue = new NumberInputContentRequest("Сколько?", 1.00001m, null).ToPayload();
        var badTolerance = new NumberInputContentRequest("Сколько?", 4m, new ToleranceRequest("Absolute", -0.1m)).ToPayload();

        Assert.Equal("Element.ValueInvalid", badValue.FirstError.Code);
        Assert.Equal("Element.ToleranceInvalid", badTolerance.FirstError.Code);
    }

    [Fact]
    public void NumberInputContentRequest_ValidBody_CreatesNormalizedPayload()
    {
        var payload = new NumberInputContentRequest(" Сколько? ", 4.000m, new ToleranceRequest("percent", 1.0m)).ToPayload().Value;

        Assert.Equal("Сколько?", payload.Question.Value);
        Assert.Equal(4m, payload.Value!.Value.Value);
        Assert.Equal(ToleranceType.Percent, payload.Tolerance.Type);
        Assert.Equal(1m, payload.Tolerance.Value);
    }

    [Fact]
    public void UpdateNumberInputRequest_Content_RepeatsBodyFields()
    {
        var tolerance = new ToleranceRequest("Absolute", 0.5m);
        var request = new UpdateNumberInputRequest("Сколько?", 4m, tolerance, DateTimeOffset.UnixEpoch);

        var content = request.Content;

        Assert.Equal(request.Question, content.Question);
        Assert.Equal(request.Value, content.Value);
        Assert.Equal(tolerance, content.Tolerance);
    }

    [Fact]
    public void FlashcardContentRequest_MissingTexts_BecomeEmptyStub()
    {
        var noTerm = new FlashcardContentRequest(null, "cat", null, null).ToPayload();
        var noDefinition = new FlashcardContentRequest("кот", null, null, null).ToPayload();
        var stub = new FlashcardContentRequest("  ", " ", null, null).ToPayload();

        Assert.False(noTerm.IsError);
        Assert.Equal(string.Empty, noTerm.Value.Term.Value);
        Assert.Equal("cat", noTerm.Value.Definition.Value);

        Assert.False(noDefinition.IsError);
        Assert.Equal("кот", noDefinition.Value.Term.Value);
        Assert.Equal(string.Empty, noDefinition.Value.Definition.Value);

        Assert.False(stub.IsError);
        Assert.Equal(string.Empty, stub.Value.Term.Value);
        Assert.Equal(string.Empty, stub.Value.Definition.Value);
    }

    [Fact]
    public void FlashcardContentRequest_TooLongTerm_ReturnsTermTooLong()
    {
        var result = new FlashcardContentRequest(new string('я', ElementConstraints.TermMaxLength + 1), "cat", null, null).ToPayload();

        Assert.Equal("Element.TermTooLong", result.FirstError.Code);
    }

    [Fact]
    public void FlashcardContentRequest_EmptyGuidId_ReturnsImageInvalid()
    {
        var result = new FlashcardContentRequest("кот", "cat", Guid.Empty, null).ToPayload();

        Assert.Equal("Element.ImageInvalid", result.FirstError.Code);
    }

    [Fact]
    public void FlashcardContentRequest_ValidBody_CreatesNormalizedPayload()
    {
        var front = Guid.NewGuid();

        var payload = new FlashcardContentRequest(" кот ", " cat ", front, null).ToPayload().Value;

        Assert.Equal("кот", payload.Term.Value);
        Assert.Equal("cat", payload.Definition.Value);
        Assert.Equal(front, payload.FrontImageId);
        Assert.Null(payload.BackImageId);
    }

    [Fact]
    public void UpdateFlashcardRequest_Content_RepeatsBodyFields()
    {
        var front = Guid.NewGuid();
        var request = new UpdateFlashcardRequest("кот", "cat", front, null, DateTimeOffset.UnixEpoch);

        var content = request.Content;

        Assert.Equal(request.Term, content.Term);
        Assert.Equal(request.Definition, content.Definition);
        Assert.Equal(front, content.FrontImageId);
        Assert.Null(content.BackImageId);
    }
}
