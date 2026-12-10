using Sets.Domain.Elements;

namespace Tests.Integration.Sets.Domain;

/// <summary>
/// Содержимое элемента "ввод текстового ответа": нормализация, границы длин и числа эталонов,
/// правило сверки по умолчанию, сравнение по значению.
/// </summary>
public sealed class TextInputPayloadTests
{
    [Fact]
    public void Create_NormalizesValuesAndKeepsEmptyAnswers()
    {
        var result = TextInputPayload.Create("  Столица Франции?  ", [" Париж ", "  ", ""]);

        Assert.False(result.IsError);
        var payload = result.Value;
        Assert.Equal("Столица Франции?", payload.Question.Value);
        Assert.Equal(new[] { "Париж", "", "" }, payload.AcceptedAnswers.Select(answer => answer.Value).ToArray());
        Assert.Equal(TextInputMatchingRule.IgnoreCase, payload.MatchingRule);
    }

    [Fact]
    public void Create_Stub_IsValid()
    {
        var result = TextInputPayload.Create("", [""]);

        Assert.False(result.IsError);
        Assert.Equal("", result.Value.Question.Value);
        Assert.Equal("", Assert.Single(result.Value.AcceptedAnswers).Value);
    }

    [Fact]
    public void Create_NineAnswers_IsAllowed()
    {
        var result = TextInputPayload.Create("Вопрос", Enumerable.Range(1, 9).Select(index => index.ToString()).ToArray());

        Assert.False(result.IsError);
        Assert.Equal(9, result.Value.AcceptedAnswers.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    public void Create_AnswerCountOutOfRange_ReturnsAnswerCountInvalid(int count)
    {
        var result = TextInputPayload.Create("Вопрос", Enumerable.Range(1, count).Select(index => index.ToString()).ToArray());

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

        Assert.Equal(isError, result.IsError);

        if (isError)
        {
            var error = Assert.Single(result.Errors);
            Assert.Equal("Element.AnswerTooLong", error.Code);
            Assert.Equal("element.payload.acceptedAnswers", error.Metadata!["target"]);
        }
    }

    [Theory]
    [InlineData(999, false)]
    [InlineData(1000, true)]
    public void Create_QuestionLength_LimitedTo999(int length, bool isError)
    {
        var result = TextInputPayload.Create(new string('в', length), ["ответ"]);

        Assert.Equal(isError, result.IsError);

        if (isError)
        {
            var error = Assert.Single(result.Errors);
            Assert.Equal("Element.QuestionTooLong", error.Code);
            Assert.Equal("element.payload.question", error.Metadata!["target"]);
        }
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
        var source = new List<string> { "первый" };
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
}
