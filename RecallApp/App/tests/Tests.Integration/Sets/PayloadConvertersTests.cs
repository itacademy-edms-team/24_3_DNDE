using Sets.Domain.Elements;
using Sets.Infrastructure.Data.Configurations;

namespace Tests.Integration.Sets;

/// <summary>
/// Хранение содержимого элемента в jsonb (инфраструктура): стабильный JSON без дискриминатора,
/// обратное чтение равно исходному значению, повреждённые данные ломают чтение сразу (Fail Fast).
/// </summary>
public sealed class PayloadConvertersTests
{
    [Fact]
    public void Flashcard_RoundTrips_WithoutTypeKey()
    {
        var front = Guid.NewGuid();
        var payload = FlashcardPayload.Create("кот", "cat", front).Value;

        var json = ToJson(PayloadConverters.FlashcardPayloadConverter, payload);

        Assert.DoesNotContain("type", json, StringComparison.Ordinal);
        var restored = FromJson(PayloadConverters.FlashcardPayloadConverter, json);
        Assert.Equal(payload, restored);
        Assert.Equal(front, restored.FrontImageId);
        Assert.Null(restored.BackImageId);
    }

    [Fact]
    public void Flashcard_WithoutImages_WritesNulls()
    {
        var payload = FlashcardPayload.Create("кот", "cat").Value;

        var json = ToJson(PayloadConverters.FlashcardPayloadConverter, payload);

        Assert.Contains("\"frontImageId\":null", json, StringComparison.Ordinal);
        Assert.Contains("\"backImageId\":null", json, StringComparison.Ordinal);
        Assert.Equal(payload, FromJson(PayloadConverters.FlashcardPayloadConverter, json));
    }

    [Fact]
    public void TextInput_RoundTrips_WithRuleAndEmptyAnswers()
    {
        var payload = TextInputPayload.Create("Вопрос", ["а", ""], TextInputMatchingRule.Exact).Value;

        var json = ToJson(PayloadConverters.TextInputPayloadConverter, payload);

        Assert.DoesNotContain("type", json, StringComparison.Ordinal);
        Assert.Contains("\"matchingRule\":\"exact\"", json, StringComparison.Ordinal);
        Assert.Equal(payload, FromJson(PayloadConverters.TextInputPayloadConverter, json));
    }

    [Fact]
    public void Flashcard_EmptyStub_RoundTrips()
    {
        var payload = FlashcardPayload.Create(string.Empty, "  ").Value;

        var json = ToJson(PayloadConverters.FlashcardPayloadConverter, payload);

        Assert.Contains("\"term\":\"\"", json, StringComparison.Ordinal);
        Assert.Contains("\"definition\":\"\"", json, StringComparison.Ordinal);
        Assert.Equal(payload, FromJson(PayloadConverters.FlashcardPayloadConverter, json));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{\"term\":\"a\"")]
    [InlineData("{\"term\":42,\"definition\":\"b\"}")]
    [InlineData("{\"term\":\"a\",\"definition\":\"b\",\"frontImageId\":\"not-a-guid\"}")]
    [InlineData("{\"term\":null,\"definition\":\"b\"}")]
    [InlineData("{\"term\":\"a\",\"definition\":null}")]
    [InlineData("{}")]
    public void Flashcard_CorruptedJson_Throws(string json)
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => FromJson(PayloadConverters.FlashcardPayloadConverter, json));

        Assert.Contains("Corrupted data in DB", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{\"question\":\"q\"}")]
    [InlineData("{\"question\":\"q\",\"acceptedAnswers\":[42]}")]
    [InlineData("{\"question\":\"q\",\"acceptedAnswers\":[\"а\"],\"matchingRule\":\"strict\"}")]
    [InlineData("{\"question\":\"q\",\"acceptedAnswers\":[]}")]
    [InlineData("{\"question\":null,\"acceptedAnswers\":[\"а\"]}")]
    [InlineData("{\"question\":\"q\",\"acceptedAnswers\":null}")]
    [InlineData("{\"question\":\"q\",\"acceptedAnswers\":[\"а\",null]}")]
    public void TextInput_CorruptedJson_Throws(string json)
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => FromJson(PayloadConverters.TextInputPayloadConverter, json));

        Assert.Contains("Corrupted data in DB", exception.Message, StringComparison.Ordinal);
    }

    private static string ToJson<TPayload>(Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<TPayload, string> converter, TPayload payload) =>
        converter.ConvertToProviderExpression.Compile()(payload);

    private static TPayload FromJson<TPayload>(Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<TPayload, string> converter, string json) =>
        converter.ConvertFromProviderExpression.Compile()(json);
}
