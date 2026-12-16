using System.Reflection;
using ErrorOr;
using Sets.Domain;

namespace Tests.Integration.Sets.Domain;

/// <summary>
/// Типизированные идентификаторы: пустое значение не создаётся фабрикой,
/// новое значение непусто, <see langword="default"/> распознаётся как пустое.
/// </summary>
public sealed class TypedIdTests
{
    [Fact]
    public void Create_FromGuid_ReturnsIdWithSameValue()
    {
        var value = Guid.NewGuid();

        var setId = SetId.Create(value);
        var elementId = ElementId.Create(value);

        Assert.False(setId.IsError);
        Assert.False(elementId.IsError);
        Assert.Equal(value, setId.Value.Value);
        Assert.Equal(value, elementId.Value.Value);
    }

    [Fact]
    public void Create_FromEmptyGuid_ReturnsIdInvalidCode()
    {
        var setId = SetId.Create(Guid.Empty);
        var elementId = ElementId.Create(Guid.Empty);

        Assert.True(setId.IsError);
        Assert.Equal("Set.IdInvalid", setId.FirstError.Code);
        Assert.Equal(ErrorType.Validation, setId.FirstError.Type);
        Assert.True(elementId.IsError);
        Assert.Equal("Element.IdInvalid", elementId.FirstError.Code);
        Assert.Equal(ErrorType.Validation, elementId.FirstError.Type);
    }

    [Fact]
    public void New_IsNotEmptyAndUnique()
    {
        var first = SetId.New();
        var second = SetId.New();

        Assert.False(first.IsEmpty);
        Assert.NotEqual(first, second);
        Assert.NotEqual(ElementId.New(), ElementId.New());
    }

    /// <summary>Инвариант держит конструктор: фабрика лишь превращает нарушение в доменную ошибку.</summary>
    [Theory]
    [InlineData(typeof(SetId), "Set.IdInvalid")]
    [InlineData(typeof(ElementId), "Element.IdInvalid")]
    public void Constructor_RejectsEmptyValue(Type idType, string expectedCode)
    {
        var constructor = idType.GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic,
            null,
            [typeof(Guid)],
            null);

        Assert.NotNull(constructor);

        // Конструктор структуры вызывается на экземпляре - Activator сам создаёт цель и оборачивает исключение.
        var exception = Assert.Throws<TargetInvocationException>(()
            => Activator.CreateInstance(idType, BindingFlags.Instance | BindingFlags.NonPublic, null, [Guid.Empty], null));

        var inner = Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.Contains(expectedCode, inner.Message);
    }

    [Fact]
    public void DefaultAndEmpty_AreEmpty()
    {
        Assert.True(default(SetId).IsEmpty);
        Assert.True(default(ElementId).IsEmpty);
        Assert.True(SetId.Empty.IsEmpty);
        Assert.True(ElementId.Empty.IsEmpty);
        Assert.Equal(SetId.Empty, default(SetId));
    }

    [Fact]
    public void ToString_ReturnsGuidValue()
    {
        var value = Guid.NewGuid();

        Assert.Equal(value.ToString(), SetId.Create(value).Value.ToString());
        Assert.Equal(value.ToString(), ElementId.Create(value).Value.ToString());
    }
}
