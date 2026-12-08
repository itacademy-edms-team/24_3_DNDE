using System.Text.Json;
using Sets.Domain.Elements;

namespace Tests.Integration.Sets.Domain;

/// <summary>
/// Содержимое элемента "ввод текстового ответа": нормализация, границы длин и числа эталонов,
/// правило сверки по умолчанию, сравнение по значению и разбор JSON по схеме.
/// </summary>
public sealed class TextInputPayloadTests
{
    [Fact]
    public void Create_NormalizesValuesAndKeepsEmptyAnswers()
    {
        var result = TextInputPayload.Create("  Столица Франции?  ", [" Париж ", "  ", ""]);

        Assert.False(result.IsError);
        var payload = result.Value;
        Assert.Equal(ElementType.TextInput, payload.Type);
        Assert.Equal("Столица Франции?", payload.Question.Value);
        Assert.Equal(new[] { "Париж", "", "" }, payload.AcceptedAnswers.Select(answer => answer.Value).ToArray());
        Assert.Equal(TextInputMatchingRule.IgnoreCase, payload.MatchingRule);
    }

    [Fact]
    public void Create_Stub_IsValid()
    {
        var result = TextInputPayload.Create(null, [""]);

        Assert.False(result.IsError);
        Assert.Equal("", result.Value.Question.Value);
        Assert.Equal("", Assert.Single(result.Value.AcceptedAnswers).Value);
    }

    [Fact]
    public void Create_NineAnswers_IsAllowed()
    {
        var result = TextInputPayload.Create("Вопрос", Enumerable.Range(1, 9).Select(index => index.ToString()));

        Assert.False(result.IsError);
        Assert.Equal(9, result.Value.AcceptedAnswers.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    public void Create_AnswerCountOutOfRange_ReturnsAnswerCountInvalid(int count)
    {
        var result = TextInputPayload.Create("Вопрос", Enumerable.Range(1, count).Select(index => index.ToString()));

        var error = Assert.Single(result.Errors);
        Assert.Equal("Element.AnswerCountInvalid", error.Code);
        Assert.Equal("element.payload.acceptedAnswers", error.Metadata!["target"]);
        Assert.Contains($"{ElementConstraints.MinAcceptedAnswers}..{ElementConstraints.MaxAcceptedAnswers}", error.Description);
    }

    [Theory]
    [InlineData(49, false)]
    [InlineData(50, true)]
    public void Create_AnswerLength_LimitedTo49(int length, bool isError)
    {
        var result = TextInputPayload.Create("Вопрос", [new string('а', length)]);

        if (!isError)
        {
            Assert.False(result.IsError);
            return;
        }

        var error = Assert.Single(result.Errors);
        Assert.Equal("Element.AnswerTooLong", error.Code);
        Assert.Equal("element.payload.acceptedAnswers", error.Metadata!["target"]);
    }

    [Theory]
    [InlineData(999, false)]
    [InlineData(1000, true)]
    public void Create_QuestionLength_LimitedTo999(int length, bool isError)
    {
        var result = TextInputPayload.Create(new string('в', length), ["ответ"]);

        if (!isError)
        {
            Assert.False(result.IsError);
            return;
        }

        var error = Assert.Single(result.Errors);
        Assert.Equal("Element.QuestionTooLong", error.Code);
        Assert.Equal("element.payload.question", error.Metadata!["target"]);
    }

    [Fact]
    public void Create_UnknownMatchingRule_ReturnsMatchingRuleInvalid()
    {
        var result = TextInputPayload.Create("Вопрос", ["ответ"], (TextInputMatchingRule)42);

        var error = Assert.Single(result.Errors);
        Assert.Equal("Element.MatchingRuleInvalid", error.Code);
        Assert.Equal("element.payload.matchingRule", error.Metadata!["target"]);
    }

    [Fact]
    public void Create_ExplicitRule_IsKept()
    {
        var result = TextInputPayload.Create("Вопрос", ["ответ"], TextInputMatchingRule.Exact);

        Assert.Equal(TextInputMatchingRule.Exact, result.Value.MatchingRule);
    }

    [Fact]
    public void Create_CopiesAnswers_SoLaterChangesDoNotAffectPayload()
    {
        var source = new List<string?> { "первый" };
        var payload = TextInputPayload.Create("Вопрос", source).Value;

        source.Add("второй");
        source[0] = "изменён";

        Assert.Equal(new[] { "первый" }, payload.AcceptedAnswers.Select(answer => answer.Value).ToArray());
    }

    [Fact]
    public void Equals_ComparesByValue()
    {
        var left = TextInputPayload.Create("Вопрос", ["а", "б"], TextInputMatchingRule.Exact).Value;
        var same = TextInputPayload.Create(" Вопрос ", ["а", "б"], TextInputMatchingRule.Exact).Value;
        var otherRule = TextInputPayload.Create("Вопрос", ["а", "б"]).Value;
        var otherOrder = TextInputPayload.Create("Вопрос", ["б", "а"], TextInputMatchingRule.Exact).Value;
        var otherAnswers = TextInputPayload.Create("Вопрос", ["а"], TextInputMatchingRule.Exact).Value;

        Assert.Equal(left, same);
        Assert.Equal(left.GetHashCode(), same.GetHashCode());
        Assert.True(left == same);
        Assert.NotEqual(left, otherRule);
        Assert.NotEqual(left, otherOrder);
        Assert.NotEqual(left, otherAnswers);
        Assert.Equal(left, (object)same);
    }

    [Fact]
    public void ToStorageJson_WritesDiscriminatorRuleAndAnswers()
    {
        var payload = TextInputPayload.Create("Вопрос", ["а", ""], TextInputMatchingRule.Exact).Value;

        var root = JsonDocument.Parse(ElementPayloadJson.ToStorageJson(payload)).RootElement;

        Assert.Equal("TextInput", root.GetProperty("type").GetString());
        Assert.Equal("Вопрос", root.GetProperty("question").GetString());
        Assert.Equal(new[] { "а", "" }, root.GetProperty("acceptedAnswers").EnumerateArray().Select(item => item.GetString()).ToArray());
        Assert.Equal("exact", root.GetProperty("matchingRule").GetString());
    }

    [Fact]
    public void ToContractJson_HasNoDiscriminator()
    {
        var payload = TextInputPayload.Create("Вопрос", ["а"]).Value;

        var root = JsonDocument.Parse(ElementPayloadJson.ToContractJson(payload)).RootElement;

        Assert.False(root.TryGetProperty("type", out _));
        Assert.Equal("ignoreCase", root.GetProperty("matchingRule").GetString());
    }

    [Fact]
    public void FromStorageJson_RestoresEqualPayload()
    {
        var payload = TextInputPayload.Create("Столица Франции?", ["Париж", "Paris"]).Value;

        var restored = ElementPayloadJson.FromStorageJson(ElementPayloadJson.ToStorageJson(payload));

        Assert.Equal(payload, restored);
    }

    [Theory]
    [InlineData("\"строка\"")]
    [InlineData("{}")]
    [InlineData("{\"acceptedAnswers\":[\"а\"]}")]
    [InlineData("{\"question\":\"q\",\"acceptedAnswers\":\"Париж\"}")]
    [InlineData("{\"question\":\"q\",\"acceptedAnswers\":[\"Париж\",42]}")]
    [InlineData("{\"question\":42,\"acceptedAnswers\":[\"а\"]}")]
    [InlineData("{\"question\":\"q\",\"acceptedAnswers\":null}")]
    [InlineData("{\"question\":null,\"acceptedAnswers\":[\"а\"]}")]
    [InlineData("{\"question\":\"q\",\"acceptedAnswers\":[\"а\"],\"matchingRule\":5}")]
    public void Create_FromJson_BreaksSchema_ReturnsPayloadInvalid(string json)
    {
        var result = ElementPayloadJson.Create(ElementType.TextInput, Json(json));

        var error = Assert.Single(result.Errors);
        Assert.Equal("Element.PayloadInvalid", error.Code);
        Assert.Equal("element.payload", error.Metadata!["target"]);
    }

    [Theory]
    [InlineData(ElementType.TextInput, "{\"term\":\"a\",\"definition\":\"b\"}")]
    [InlineData(ElementType.Flashcard, "{\"question\":\"q\",\"acceptedAnswers\":[\"а\"]}")]
    public void Create_FromJson_BodyOfOtherType_ReturnsPayloadTypeConflict(ElementType type, string json)
    {
        var result = ElementPayloadJson.Create(type, Json(json));

        var error = Assert.Single(result.Errors);
        Assert.Equal("Element.PayloadTypeConflict", error.Code);
        Assert.Equal("element.payload", error.Metadata!["target"]);
    }

    [Theory]
    [InlineData("{\"question\":\"q\",\"acceptedAnswers\":[\"а\"],\"term\":\"ключ чужого типа\"}")]
    [InlineData("{\"question\":\"q\",\"acceptedAnswers\":[\"а\"],\"questionn\":\"опечатка в ключе\"}")]
    public void Create_FromJson_UnknownKeyAlongsideOwn_ReturnsPayloadInvalid(string json)
    {
        var result = ElementPayloadJson.Create(ElementType.TextInput, Json(json));

        var error = Assert.Single(result.Errors);
        Assert.Equal("Element.PayloadInvalid", error.Code);
        Assert.Equal("element.payload", error.Metadata!["target"]);
    }

    [Fact]
    public void Create_FromJson_UnknownRule_ReturnsMatchingRuleInvalid()
    {
        var result = ElementPayloadJson.Create(
            ElementType.TextInput,
            Json("{\"question\":\"q\",\"acceptedAnswers\":[\"а\"],\"matchingRule\":\"strict\"}"));

        var error = Assert.Single(result.Errors);
        Assert.Equal("Element.MatchingRuleInvalid", error.Code);
        Assert.Equal("element.payload.matchingRule", error.Metadata!["target"]);
    }

    [Fact]
    public void Create_FromJson_NoRule_DefaultsToIgnoreCase()
    {
        var result = ElementPayloadJson.Create(ElementType.TextInput, Json("{\"question\":\"q\",\"acceptedAnswers\":[\"а\"]}"));

        Assert.Equal(TextInputMatchingRule.IgnoreCase, ((TextInputPayload)result.Value).MatchingRule);
    }

    [Fact]
    public void Create_FromJson_EmptyAnswers_ReturnsAnswerCountInvalid()
    {
        var result = ElementPayloadJson.Create(ElementType.TextInput, Json("{\"question\":\"q\",\"acceptedAnswers\":[]}"));

        Assert.Equal("Element.AnswerCountInvalid", result.FirstError.Code);
    }

    [Theory]
    [InlineData("textinput", ElementType.TextInput)]
    [InlineData(" TEXTINPUT ", ElementType.TextInput)]
    [InlineData("Flashcard", ElementType.Flashcard)]
    [InlineData("flashcard", ElementType.Flashcard)]
    public void TryParse_TypeName_IgnoresCaseAndEdgeSpaces(string value, ElementType expected)
    {
        Assert.True(ElementTypeNames.TryParse(value, out var type));
        Assert.Equal(expected, type);
    }

    [Theory]
    [InlineData("text_input")]
    [InlineData("number")]
    [InlineData("")]
    [InlineData(null)]
    public void TryParse_UnknownTypeName_ReturnsFalse(string? value)
    {
        Assert.False(ElementTypeNames.TryParse(value, out _));
    }

    [Theory]
    [InlineData("ignoreCase", TextInputMatchingRule.IgnoreCase)]
    [InlineData("IGNORECASE", TextInputMatchingRule.IgnoreCase)]
    [InlineData(" exact ", TextInputMatchingRule.Exact)]
    public void TryParse_RuleName_IgnoresCaseAndEdgeSpaces(string value, TextInputMatchingRule expected)
    {
        Assert.True(TextInputMatchingRuleNames.TryParse(value, out var rule));
        Assert.Equal(expected, rule);
    }

    [Theory]
    [InlineData("strict")]
    [InlineData("")]
    [InlineData(null)]
    public void TryParse_UnknownRuleName_ReturnsFalse(string? value)
    {
        Assert.False(TextInputMatchingRuleNames.TryParse(value, out _));
    }

    [Theory]
    [InlineData(TextInputMatchingRule.IgnoreCase, "ignoreCase")]
    [InlineData(TextInputMatchingRule.Exact, "exact")]
    public void ToContractValue_Rule_RoundTrips(TextInputMatchingRule rule, string name)
    {
        Assert.Equal(name, rule.ToContractValue());
        Assert.Equal(rule, TextInputMatchingRuleNames.TryParse(name, out var parsed) ? parsed : default);
    }

    private static JsonElement Json(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
