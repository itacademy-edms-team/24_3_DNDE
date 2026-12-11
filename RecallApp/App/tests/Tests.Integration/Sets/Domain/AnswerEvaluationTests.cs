using Sets.Domain;
using Sets.Domain.Elements;

namespace Tests.Integration.Sets.Domain;

/// <summary>
/// Сверка ответа с эталоном: правило живёт рядом с данными и не зависит от хранилища.
/// </summary>
public sealed class AnswerEvaluationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 0, 0, TimeSpan.Zero);

    private static TextInputElement TextElement(
        string[] acceptedAnswers,
        TextInputMatchingRule rule = TextInputMatchingRule.IgnoreCase) =>
        TextInputElement.Create(
            SetId.New(),
            Position.Create("0|a:").Value,
            TextInputPayload.Create("Столица Франции?", acceptedAnswers, rule).Value,
            Now).Value;

    private static NumberInputElement NumberElement(decimal? value, ToleranceType type, decimal tolerance) =>
        NumberInputElement.Create(
            SetId.New(),
            Position.Create("0|a:").Value,
            NumberInputPayload.Create("Сколько?", value, type, tolerance).Value,
            Now).Value;

    private static AcceptedAnswer Answer(string raw) => AcceptedAnswer.Create(raw).Value;

    private static NumberValue Number(decimal value) => NumberValue.Create(value).Value;

    // ----- Текст: правило сверки рядом с эталонами.

    [Fact]
    public void Text_IgnoreCase_AcceptsOtherRegisterAndExactMatchWins()
    {
        var element = TextElement(["Париж", "Paris"]);

        var exact = element.Evaluate(Answer("Париж"));
        var byCase = element.Evaluate(Answer("париж"));
        var other = element.Evaluate(Answer("п ариж"));

        Assert.Equal(AnswerMatch.Exact, exact.Match);
        Assert.Equal(AnswerMatch.Accepted, byCase.Match);
        Assert.True(byCase.IsPassed);
        Assert.Equal(AnswerMatch.Rejected, other.Match);
        Assert.False(other.IsPassed);
    }

    [Fact]
    public void Text_IgnoreCase_IgnoresInnerSpaces()
    {
        var element = TextElement(["Нью   Йорк"]);

        var verdict = element.Evaluate(Answer("нью йорк"));

        Assert.Equal(AnswerMatch.Accepted, verdict.Match);
    }

    [Fact]
    public void Text_ExactRule_RejectsOtherRegister()
    {
        var element = TextElement(["Париж"], TextInputMatchingRule.Exact);

        Assert.Equal(AnswerMatch.Exact, element.Evaluate(Answer("Париж")).Match);
        Assert.Equal(AnswerMatch.Rejected, element.Evaluate(Answer("париж")).Match);
    }

    [Fact]
    public void Text_EmptyCandidateOrReference_NeverMatch()
    {
        var withReference = TextElement(["Париж"]);
        var stub = TextElement(["", ""]);

        Assert.Equal(AnswerMatch.Rejected, withReference.Evaluate(Answer("")).Match);
        Assert.Equal(AnswerMatch.Rejected, withReference.Evaluate(Answer("   ")).Match);

        var verdict = stub.Evaluate(Answer("Париж"));
        Assert.Equal(AnswerMatch.Rejected, verdict.Match);
        Assert.Null(verdict.Reference);
    }

    [Fact]
    public void Text_Reference_JoinsNonEmptyAnswers()
    {
        Assert.Equal("Париж / Paris", TextElement(["Париж", "Paris"]).Reference);
        Assert.Equal("Париж", TextElement(["Париж", ""]).Reference);
    }

    // ----- Число: окно допуска включительное.

    [Fact]
    public void Number_AbsoluteTolerance_WindowIsInclusive()
    {
        var element = NumberElement(3.14m, ToleranceType.Absolute, 0.02m);

        Assert.Equal(AnswerMatch.Exact, element.Evaluate(Number(3.14m)).Match);
        Assert.Equal(AnswerMatch.Accepted, element.Evaluate(Number(3.16m)).Match);
        Assert.Equal(AnswerMatch.Accepted, element.Evaluate(Number(3.12m)).Match);

        var rejected = element.Evaluate(Number(3.17m));
        Assert.Equal(AnswerMatch.Rejected, rejected.Match);
        Assert.Equal("3,14 ± 0,02", rejected.Reference);
        Assert.Equal("+0,03", rejected.Deviation);
    }

    [Fact]
    public void Number_PercentTolerance_WindowIsShareOfReference()
    {
        var element = NumberElement(200m, ToleranceType.Percent, 1m);

        Assert.Equal(AnswerMatch.Exact, element.Evaluate(Number(200m)).Match);
        Assert.Equal(AnswerMatch.Accepted, element.Evaluate(Number(202m)).Match);

        var rejected = element.Evaluate(Number(202.1m));
        Assert.Equal(AnswerMatch.Rejected, rejected.Match);
        Assert.Equal("200 ± 1 %", rejected.Reference);
        Assert.Equal("+2,1 (1,05 %)", rejected.Deviation);
    }

    [Fact]
    public void Number_PercentToleranceWithZeroReference_RequiresExactMatch()
    {
        var element = NumberElement(0m, ToleranceType.Percent, 10m);

        Assert.Equal(AnswerMatch.Exact, element.Evaluate(Number(0m)).Match);
        Assert.Equal(AnswerMatch.Rejected, element.Evaluate(Number(0.5m)).Match);
    }

    [Fact]
    public void Number_NegativeReference_DeviationKeepsSign()
    {
        var element = NumberElement(-40m, ToleranceType.Absolute, 1m);

        Assert.Equal(AnswerMatch.Accepted, element.Evaluate(Number(-39.5m)).Match);

        var rejected = element.Evaluate(Number(-41.5m));
        Assert.Equal(AnswerMatch.Rejected, rejected.Match);
        Assert.Equal("-1,5", rejected.Deviation);
    }

    [Fact]
    public void Number_StubWithoutReference_RejectsEverything()
    {
        var element = NumberElement(null, ToleranceType.Absolute, 0m);

        var verdict = element.Evaluate(Number(4m));

        Assert.Equal(AnswerMatch.Rejected, verdict.Match);
        Assert.Null(verdict.Reference);
        Assert.Null(verdict.Deviation);
    }

    // ----- Разбор ответа числом.

    [Theory]
    [InlineData("3.14", 3.14)]
    [InlineData("3,14", 3.14)]
    [InlineData("  +4 ", 4)]
    [InlineData("-40,5", -40.5)]
    [InlineData("4.00000", 4)]
    public void NumberValue_Parse_ReadsHumanNotation(string raw, decimal expected)
    {
        var parsed = NumberValue.Parse(raw);

        Assert.False(parsed.IsError);
        Assert.Equal(expected, parsed.Value.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("3.14 кг")]
    [InlineData("а 3.14")]
    [InlineData("3,14,15")]
    [InlineData("1e3")]
    [InlineData("1 000")]
    public void NumberValue_Parse_RejectsNotANumber(string raw)
    {
        var parsed = NumberValue.Parse(raw);

        Assert.True(parsed.IsError);
        Assert.Equal("Element.AnswerInvalid", parsed.FirstError.Code);
    }

    [Theory]
    [InlineData("1234567890123")]
    [InlineData("1.00001")]
    public void NumberValue_Parse_KeepsDigitLimits(string raw)
    {
        var parsed = NumberValue.Parse(raw);

        Assert.True(parsed.IsError);
        Assert.Equal("Element.ValueInvalid", parsed.FirstError.Code);
    }

    // ----- Заглушка не входит в прохождение.

    [Fact]
    public void Flashcard_IsStub_UntilTermAndDefinitionAreFilled()
    {
        Position position = Position.Create("0|a:").Value;

        FlashcardElement Create(string term, string definition) =>
            FlashcardElement.Create(SetId.New(), position, FlashcardPayload.Create(term, definition).Value, Now).Value;

        Assert.True(Create("", "").IsStub);
        Assert.True(Create("кот", "").IsStub);
        Assert.True(Create("", "cat").IsStub);
        Assert.False(Create("кот", "cat").IsStub);
    }

    [Fact]
    public void TextInput_IsStub_WithoutQuestionOrWithOnlyEmptyAnswers()
    {
        Assert.False(TextElement(["Париж"], TextInputMatchingRule.Exact).IsStub);
        Assert.True(TextElement([""]).IsStub);

        var noQuestion = TextInputElement.Create(
            SetId.New(),
            Position.Create("0|a:").Value,
            TextInputPayload.Create("", ["Париж"]).Value,
            Now).Value;
        Assert.True(noQuestion.IsStub);
    }

    [Fact]
    public void NumberInput_IsStub_WithoutQuestionOrReference()
    {
        Assert.False(NumberElement(4m, ToleranceType.Absolute, 0m).IsStub);
        Assert.True(NumberElement(null, ToleranceType.Absolute, 0m).IsStub);

        var noQuestion = NumberInputElement.Create(
            SetId.New(),
            Position.Create("0|a:").Value,
            NumberInputPayload.Create("", 4m, ToleranceType.Absolute, 0m).Value,
            Now).Value;
        Assert.True(noQuestion.IsStub);
    }
}
