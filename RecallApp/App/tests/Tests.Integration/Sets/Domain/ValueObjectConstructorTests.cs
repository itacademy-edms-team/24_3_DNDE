using System.Reflection;
using Sets.Domain;
using Sets.Domain.Elements;
using Sets.Domain.Sets;

namespace Tests.Integration.Sets.Domain;

/// <summary>
/// Приватные конструкторы value objects - источник правил:
/// на невозможных значениях бросают исключение с кодом правила,
/// а публичные фабрики повторяют те же правила доменной ошибкой.
/// </summary>
public sealed class ValueObjectConstructorTests
{
    [Theory]
    [InlineData(typeof(SetTitle), "", "Set.TitleRequired")]
    [InlineData(typeof(SetTitle), "   ", "Set.TitleRequired")]
    [InlineData(typeof(Position), "", "Element.PositionRequired")]
    [InlineData(typeof(Position), null, "Element.PositionRequired")]
    public void Constructor_MissingTextValue_ThrowsRuleCode(Type type, string? value, string code)
    {
        var exception = InvokeTextConstructor(type, value);

        Assert.IsType<InvalidOperationException>(exception);
        Assert.Contains(code, exception.Message);
    }

    [Theory]
    [InlineData(typeof(SetTitle), SetConstraints.TitleMaxLength, "Set.TitleTooLong")]
    [InlineData(typeof(SetDescription), SetConstraints.DescriptionMaxLength, "Set.DescriptionTooLong")]
    [InlineData(typeof(CardTerm), ElementConstraints.TermMaxLength, "Element.TermTooLong")]
    [InlineData(typeof(CardDefinition), ElementConstraints.DefinitionMaxLength, "Element.DefinitionTooLong")]
    [InlineData(typeof(TextInputQuestion), ElementConstraints.QuestionMaxLength, "Element.QuestionTooLong")]
    [InlineData(typeof(AcceptedAnswer), ElementConstraints.AcceptedAnswerMaxLength, "Element.AnswerTooLong")]
    public void Constructor_TooLongTextValue_ThrowsRuleCode(Type type, int maxLength, string code)
    {
        var exception = InvokeTextConstructor(type, new string('я', maxLength + 1));

        Assert.IsType<InvalidOperationException>(exception);
        Assert.Contains(code, exception.Message);
    }

    [Theory]
    [InlineData(typeof(SetDescription))]
    [InlineData(typeof(TextInputQuestion))]
    [InlineData(typeof(AcceptedAnswer))]
    [InlineData(typeof(CardTerm))]
    [InlineData(typeof(CardDefinition))]
    public void Constructor_NullText_ThrowsArgumentNullException(Type type) =>
        Assert.IsType<ArgumentNullException>(InvokeTextConstructor(type, null));

    // Заглушка: пустой или пробельный текст - это пустая строка, а не ошибка.
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" \t ")]
    public void Create_EmptyOrWhitespaceCardText_GivesEmptyValue(string raw)
    {
        Assert.Equal(string.Empty, CardTerm.Create(raw).Value.Value);
        Assert.Equal(string.Empty, CardDefinition.Create(raw).Value.Value);
        Assert.False(CardTerm.Create(raw).IsError);
        Assert.False(CardDefinition.Create(raw).IsError);
    }

    [Fact]
    public void Create_FlashcardStub_IsValidPayload()
    {
        var payload = FlashcardPayload.Create(string.Empty, "  ").Value;

        Assert.Equal(string.Empty, payload.Term.Value);
        Assert.Equal(string.Empty, payload.Definition.Value);
        Assert.Null(payload.FrontImageId);
        Assert.Null(payload.BackImageId);
    }

    [Fact]
    public void FlashcardPayload_Constructor_ThrowsOnEmptyImageId()
    {
        var ctor = FindConstructor(
            typeof(FlashcardPayload),
            typeof(CardTerm), typeof(CardDefinition), typeof(Guid?), typeof(Guid?));

        var exception = Invoke(ctor, CardTerm.Create("кот").Value, CardDefinition.Create("cat").Value, Guid.Empty, null);

        var inner = Assert.IsType<InvalidOperationException>(exception);
        Assert.Contains(SetsDomainErrors.Element.ImageInvalid.Code, inner.Message);
    }

    [Fact]
    public void TextInputPayload_Constructor_ThrowsOnBrokenParts()
    {
        var ctor = FindConstructor(
            typeof(TextInputPayload),
            typeof(TextInputQuestion), typeof(IReadOnlyList<AcceptedAnswer>), typeof(TextInputMatchingRule));
        var question = TextInputQuestion.Create("Вопрос").Value;
        List<AcceptedAnswer> noAnswers = [];
        var tenAnswers = Enumerable.Range(1, 10).Select(index => AcceptedAnswer.Create(index.ToString()).Value).ToList();

        Assert.IsType<ArgumentNullException>(Invoke(ctor, question, null, TextInputMatchingRule.IgnoreCase));
        Assert.IsType<InvalidOperationException>(Invoke(ctor, question, noAnswers, TextInputMatchingRule.IgnoreCase));
        Assert.IsType<InvalidOperationException>(Invoke(ctor, question, tenAnswers, TextInputMatchingRule.IgnoreCase));
        Assert.IsType<InvalidOperationException>(Invoke(ctor, question, noAnswers, (TextInputMatchingRule)42));
    }

    private static Exception InvokeTextConstructor(Type type, string? value)
    {
        var ctor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null, [typeof(string)], null);
        Assert.NotNull(ctor);

        return Invoke(ctor, value);
    }

    private static ConstructorInfo FindConstructor(Type type, params Type[] parameterTypes)
    {
        var ctor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null, parameterTypes, null);
        Assert.NotNull(ctor);

        return ctor;
    }

    /// <summary>Вызывает конструктор и возвращает выброшенное исключение либо падает, если значение принято.</summary>
    private static Exception Invoke(ConstructorInfo constructor, params object?[] arguments)
    {
        try
        {
            Activator.CreateInstance(
                constructor.DeclaringType!,
                BindingFlags.Instance | BindingFlags.NonPublic,
                null,
                arguments,
                null);
        }
        catch (TargetInvocationException exception)
        {
            return exception.InnerException!;
        }

        throw new Xunit.Sdk.XunitException($"{constructor.DeclaringType!.Name} constructor accepted the arguments.");
    }
}
