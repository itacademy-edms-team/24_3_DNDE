using System.Text.Json;
using Sets.Application.Elements;
using Sets.Domain;
using Sets.Domain.Elements;

namespace Tests.Integration.Sets;

/// <summary>
/// Конвертер ответа элемента: дискриминатор <c>type</c> пишется первым,
/// а при чтении ищется в любом месте - так ответ переживает хранение в <c>jsonb</c>.
/// </summary>
public sealed class ElementResponseJsonConverterTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public void Write_AsBaseType_KeepsTypeField()
    {
        var json = JsonSerializer.Serialize<ElementResponse>(Card(), Web);
        using var document = JsonDocument.Parse(json);

        Assert.Equal(ElementTypes.Flashcard, document.RootElement.GetProperty("type").GetString());
        Assert.Equal("кот", document.RootElement.GetProperty("payload").GetProperty("term").GetString());
    }

    /// <summary>Minimal API пишет ответ типом значения во время выполнения - поле type должно быть и там.</summary>
    [Fact]
    public void Write_AsDerivedType_KeepsTypeField()
    {
        var json = JsonSerializer.Serialize(Card(), Web);

        Assert.Equal(ElementTypes.Flashcard, JsonDocument.Parse(json).RootElement.GetProperty("type").GetString());
    }

    [Fact]
    public void Read_TypeIsNotFirst_ReturnsDerivedResponse()
    {
        // Порядок ключей, в котором jsonb отдаёт документ ответа.
        const string json =
            """{"id":"b5870ca9-8630-4ce5-8623-c1957926544b","type":"flashcard","images":null,"payload":{"term":"кот","definition":"cat","frontImageId":null,"backImageId":null},"createdAt":"2026-12-10T14:07:24.7534558+00:00","updatedAt":"2026-12-10T14:07:24.7534558+00:00"}""";

        var response = JsonSerializer.Deserialize<ElementResponse>(json, Web);

        var flashcard = Assert.IsType<FlashcardResponse>(response);
        Assert.Equal("кот", flashcard.Payload.Term);
        Assert.Equal(new Guid("b5870ca9-8630-4ce5-8623-c1957926544b"), flashcard.Id);
    }

    [Fact]
    public void Roundtrip_TextInput_KeepsTypeAndPayload()
    {
        var element = TextInputElement.Create(
            SetId.New(),
            Position.Create("0|hzzzzz:").Value,
            TextInputPayload.Create("Вопрос", ["а"], TextInputMatchingRule.Exact).Value,
            DateTimeOffset.UtcNow).Value;

        var json = JsonSerializer.Serialize(ElementResponse.From(element), Web);
        var restored = JsonSerializer.Deserialize<ElementResponse>(json, Web);

        var textInput = Assert.IsType<TextInputResponse>(restored);
        Assert.Equal(ElementTypes.TextInput, JsonDocument.Parse(json).RootElement.GetProperty("type").GetString());
        Assert.Equal("Вопрос", textInput.Payload.Question);
        Assert.Equal("exact", textInput.Payload.MatchingRule);
    }

    [Fact]
    public void Roundtrip_NumberInput_KeepsTypeValueAndTolerance()
    {
        var element = NumberInputElement.Create(
            SetId.New(),
            Position.Create("0|hzzzzz:").Value,
            NumberInputPayload.Create("Сколько?", 3.1400m, ToleranceType.Percent, 1.0m).Value,
            DateTimeOffset.UtcNow).Value;

        var json = JsonSerializer.Serialize(ElementResponse.From(element), Web);
        var restored = JsonSerializer.Deserialize<ElementResponse>(json, Web);

        var numberInput = Assert.IsType<NumberInputResponse>(restored);
        Assert.Equal(ElementTypes.NumberInput, JsonDocument.Parse(json).RootElement.GetProperty("type").GetString());
        Assert.Equal("Сколько?", numberInput.Payload.Question);
        Assert.Equal(3.14m, numberInput.Payload.Value);
        Assert.Equal("Percent", numberInput.Payload.Tolerance.Type);
        Assert.Equal(1m, numberInput.Payload.Tolerance.Value);
    }

    [Fact]
    public void Read_UnknownType_ThrowsJsonException()
    {
        const string json = """{"type":"number-input","payload":{}}""";

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ElementResponse>(json, Web));
    }

    [Fact]
    public void Read_WithoutType_ThrowsJsonException()
    {
        const string json = """{"payload":{"term":"кот","definition":"cat"}}""";

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ElementResponse>(json, Web));
    }

    [Fact]
    public void Read_NotObject_ThrowsJsonException()
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ElementResponse>("""["flashcard"]""", Web));
    }

    private static FlashcardResponse Card() => FlashcardResponse.From(FlashcardElement.Create(
        SetId.New(),
        Position.Create("0|hzzzzz:").Value,
        FlashcardPayload.Create("кот", "cat").Value,
        DateTimeOffset.UtcNow).Value);
}
