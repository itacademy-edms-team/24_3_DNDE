using System.Text.Json;
using Sets.Domain.Elements;
using Xunit;

namespace Tests.Integration.Sets.Domain;

/// <summary>
/// Разбор JSON флеш-карточки: строгая схема (ключи и типы) и правила значений.
/// </summary>
public sealed class FlashcardPayloadJsonTests
{
    private static readonly Guid ImageId = Guid.Parse("11111111-2222-4333-8444-555555555555");

    [Theory]
    [InlineData("\"строка\"")]
    [InlineData("{}")]
    [InlineData("{\"term\":\"кот\"}")]
    [InlineData("{\"definition\":\"cat\"}")]
    [InlineData("{\"term\":42,\"definition\":\"cat\"}")]
    [InlineData("{\"term\":\"кот\",\"definition\":\"cat\",\"definiton\":\"опечатка\"}")]
    [InlineData("{\"term\":\"кот\",\"definition\":\"cat\",\"backImageId\":42}")]
    public void Create_FromJson_BreaksSchema_ReturnsPayloadInvalid(string json)
    {
        var result = ElementPayloadJson.Create(ElementType.Flashcard, Json(json));

        var error = Assert.Single(result.Errors);
        Assert.Equal("Element.PayloadInvalid", error.Code);
        Assert.Equal("element.payload", error.Metadata!["target"]);
    }

    [Fact]
    public void Create_FromJson_MissingTerm_ReturnsTermRequired()
    {
        var result = ElementPayloadJson.Create(ElementType.Flashcard, Json("{\"term\":\"  \",\"definition\":\"cat\"}"));

        Assert.Equal("Element.TermRequired", result.FirstError.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("\"\"")]
    public void Create_FromJson_ImagesAbsentOrEmpty_IsAllowed(string? imageValue)
    {
        var front = imageValue is null ? "" : $",\"frontImageId\":{imageValue}";
        var result = ElementPayloadJson.Create(
            ElementType.Flashcard,
            Json($"{{\"term\":\"кот\",\"definition\":\"cat\"{front}}}"));

        Assert.False(result.IsError);
        Assert.Null(((FlashcardPayload)result.Value).FrontImageId);
    }

    [Fact]
    public void Create_FromJson_ImagesAsGuidsAndNulls_AreRead()
    {
        var result = ElementPayloadJson.Create(
            ElementType.Flashcard,
            Json($"{{\"term\":\"кот\",\"definition\":\"cat\",\"frontImageId\":\"{ImageId}\",\"backImageId\":null}}"));

        var payload = Assert.IsType<FlashcardPayload>(result.Value);
        Assert.Equal(ImageId, payload.FrontImageId);
        Assert.Null(payload.BackImageId);
    }

    [Theory]
    [InlineData("{\"term\":\"кот\",\"definition\":\"cat\",\"frontImageId\":\"not-a-guid\"}")]
    [InlineData("{\"term\":\"кот\",\"definition\":\"cat\",\"backImageId\":\"00000000-0000-0000-0000-000000000000\"}")]
    public void Create_FromJson_InvalidImage_ReturnsImageInvalid(string json)
    {
        var result = ElementPayloadJson.Create(ElementType.Flashcard, Json(json));

        Assert.Equal("Element.ImageInvalid", result.FirstError.Code);
    }

    [Fact]
    public void Create_FromJson_BodyOfOtherType_ReturnsPayloadTypeConflict()
    {
        var result = ElementPayloadJson.Create(
            ElementType.Flashcard,
            Json("{\"question\":\"q\",\"acceptedAnswers\":[\"а\"]}"));

        Assert.Equal("Element.PayloadTypeConflict", result.FirstError.Code);
    }

    [Fact]
    public void FromStorageJson_UnknownKey_IsSkipped()
    {
        var payload = ElementPayloadJson.FromStorageJson(
            "{\"type\":\"flashcard\",\"term\":\"кот\",\"definition\":\"cat\",\"futureKey\":1}");

        Assert.Equal("кот", ((FlashcardPayload)payload).Term.Value);
    }

    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();
}
