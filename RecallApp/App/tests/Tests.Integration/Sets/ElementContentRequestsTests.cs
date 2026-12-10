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
