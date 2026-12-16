using Sets.Domain;
using Sets.Domain.Elements;

namespace Tests.Integration.Sets.Domain;

/// <summary>
/// Содержимое элемента «ввод числа»: заглушка, нормализация числа, лимиты цифр, допуск.
/// </summary>
public sealed class NumberInputPayloadTests
{
    // Заглушка: вопрос и эталон пустые, допуск по умолчанию.
    [Fact]
    public void Create_WithoutValue_GivesStubWithDefaultTolerance()
    {
        var result = NumberInputPayload.Create("   ", null, ToleranceType.Absolute, 0m);

        Assert.False(result.IsError);
        Assert.Equal(string.Empty, result.Value.Question.Value);
        Assert.Null(result.Value.Value);
        Assert.Equal(ToleranceType.Absolute, result.Value.Tolerance.Type);
        Assert.Equal(0m, result.Value.Tolerance.Value);
    }

    [Theory]
    [InlineData(4.00000, 4)]
    [InlineData(3.1400, 3.14)]
    [InlineData(-40.500, -40.5)]
    [InlineData(0.0, 0)]
    public void Create_NormalizesTrailingZeros(decimal raw, decimal expected)
    {
        var result = NumberInputPayload.Create("Сколько?", raw, ToleranceType.Absolute, 0m);

        Assert.False(result.IsError);
        Assert.Equal(expected, result.Value.Value!.Value.Value);
    }

    [Fact]
    public void Create_KeepsIntegerAndNegativeValues()
    {
        var negative = NumberInputPayload.Create("t", -40m, ToleranceType.Absolute, 2m).Value;
        var integer = NumberInputPayload.Create("n", 999999999m, ToleranceType.Percent, 100m).Value;

        Assert.Equal(-40m, negative.Value!.Value.Value);
        Assert.Equal(2m, negative.Tolerance.Value);
        Assert.Equal(999999999m, integer.Value!.Value.Value);
        Assert.Equal(ToleranceType.Percent, integer.Tolerance.Type);
        Assert.Equal(100m, integer.Tolerance.Value);
    }

    [Theory]
    [InlineData(1234567890)]
    [InlineData(0.00001)]
    [InlineData(-1234567890)]
    public void Create_NumberOutsideDigitLimits_ReturnsValueInvalid(decimal value)
    {
        var result = NumberInputPayload.Create("Сколько?", value, ToleranceType.Absolute, 0m);

        Assert.True(result.IsError);
        Assert.Equal("Element.ValueInvalid", result.FirstError.Code);
        Assert.Equal("element.payload.value", result.FirstError.Metadata!["target"]);
    }

    [Theory]
    [InlineData(ToleranceType.Absolute, -0.1)]
    [InlineData(ToleranceType.Percent, 101)]
    [InlineData(ToleranceType.Absolute, 1234567890)]
    public void Create_ToleranceValueInvalid_ReturnsToleranceInvalid(ToleranceType type, decimal tolerance)
    {
        var result = NumberInputPayload.Create("Сколько?", 4m, type, tolerance);

        Assert.True(result.IsError);
        Assert.Equal("Element.ToleranceInvalid", result.FirstError.Code);
        Assert.Equal("element.payload.tolerance.value", result.FirstError.Metadata!["target"]);
    }

    [Fact]
    public void Create_UndefinedToleranceType_ReturnsToleranceTypeInvalid()
    {
        var result = NumberInputPayload.Create("Сколько?", 4m, (ToleranceType)42, 0m);

        Assert.Equal("Element.ToleranceTypeInvalid", result.FirstError.Code);
        Assert.Equal("element.payload.tolerance.type", result.FirstError.Metadata!["target"]);
    }

    [Fact]
    public void Create_TooLongQuestion_ReturnsQuestionTooLong()
    {
        var result = NumberInputPayload.Create(new string('я', 1000), 4m, ToleranceType.Absolute, 0m);

        Assert.Equal("Element.QuestionTooLong", result.FirstError.Code);
    }

    [Fact]
    public void Create_IgnoresTrailingZerosWhenCountingFractionDigits()
    {
        var result = NumberInputPayload.Create("Сколько?", 1.230000m, ToleranceType.Absolute, 0m);

        Assert.False(result.IsError);
        Assert.Equal(1.23m, result.Value.Value!.Value.Value);
    }

    [Fact]
    public void ToleranceTypeNames_ParseCaseInsensitivelyAndWriteCanonicalName()
    {
        Assert.True(ToleranceTypeNames.TryParse(" percent ", out var parsed));
        Assert.Equal(ToleranceType.Percent, parsed);

        Assert.False(ToleranceTypeNames.TryParse("Foo", out _));
        Assert.False(ToleranceTypeNames.TryParse(null, out _));

        Assert.Equal("Absolute", ToleranceType.Absolute.ToContractValue());
        Assert.Equal("Percent", ToleranceType.Percent.ToContractValue());
    }

    [Fact]
    public void Equals_ComparesQuestionValueAndTolerance()
    {
        var left = NumberInputPayload.Create("Сколько?", 4.000m, ToleranceType.Absolute, 0m).Value;
        var same = NumberInputPayload.Create("Сколько?", 4m, ToleranceType.Absolute, 0.0m).Value;
        var otherValue = NumberInputPayload.Create("Сколько?", 5m, ToleranceType.Absolute, 0m).Value;
        var otherTolerance = NumberInputPayload.Create("Сколько?", 4m, ToleranceType.Percent, 0m).Value;
        var stub = NumberInputPayload.Create("Сколько?", null, ToleranceType.Absolute, 0m).Value;

        Assert.Equal(left, same);
        Assert.Equal(left.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(left, otherValue);
        Assert.NotEqual(left, otherTolerance);
        Assert.NotEqual(left, stub);
    }
}
