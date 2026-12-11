using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace Tests.Integration.Sets;

/// <summary>
/// Элементы "ввод числа" (CORE-02) через API: свой маршрут, нормализация числа,
/// границы и коды ошибок, идемпотентность, обновление без смены типа, хранение в jsonb.
/// </summary>
[Collection("App")]
public sealed class NumberInputElementTests
{
    private const string NumberType = SetsApi.NumberInputType;

    private readonly AppFactory _factory;

    public NumberInputElementTests(AppFactory factory) => _factory = factory;

    [Fact]
    public async Task Create_NumberInput_Anonymous_Returns401()
    {
        var response = await _factory.CreateClient().PostAsync(
            SetsApi.NumberInputsUrl(Guid.NewGuid()),
            JsonContent.Create(new { question = "q", value = 4 }));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    /// <summary>NI-01: значение нормализуется, вид допуска приводится к каноническому имени.</summary>
    [DatabaseFact]
    public async Task Create_NumberInput_Returns201WithNormalizedPayload()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        var response = await PostAsync(client, SetsApi.NumberInputsUrl(setId),
            """{"question":"  Сколько будет 2 + 2?  ","value":4.000,"tolerance":{"type":"absolute","value":0.0}}""");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var element = await ReadAsync(response);
        Assert.Equal(NumberType, element.GetProperty("type").GetString());
        Assert.Equal("Сколько будет 2 + 2?", element.GetProperty("payload").GetProperty("question").GetString());
        Assert.Equal(4m, element.GetProperty("payload").GetProperty("value").GetDecimal());
        var tolerance = element.GetProperty("payload").GetProperty("tolerance");
        Assert.Equal("Absolute", tolerance.GetProperty("type").GetString());
        Assert.Equal(0m, tolerance.GetProperty("value").GetDecimal());
        Assert.False(element.GetProperty("payload").TryGetProperty("acceptedAnswers", out _));
        Assert.False(element.TryGetProperty("images", out _));
        Assert.Equal(element.GetProperty("createdAt").GetDateTimeOffset(), SetsApi.UpdatedAtOf(element));
        Assert.Equal($"/api/sets/{setId}/elements/{SetsApi.IdOf(element)}", response.Headers.Location?.ToString());
    }

    /// <summary>NI-02: допуск в процентах хранится как задан.</summary>
    [DatabaseFact]
    public async Task Create_NumberInput_WithoutTolerance_UsesAbsoluteZero()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        var implicitTolerance = await ReadAsync(await PostAsync(client, SetsApi.NumberInputsUrl(setId),
            """{"question":"q","value":200}"""));
        var percent = await ReadAsync(await PostAsync(client, SetsApi.NumberInputsUrl(setId),
            """{"question":"q","value":200,"tolerance":{"type":"Percent","value":1}}"""));

        var implicitType = implicitTolerance.GetProperty("payload").GetProperty("tolerance");
        Assert.Equal("Absolute", implicitType.GetProperty("type").GetString());
        Assert.Equal(0m, implicitType.GetProperty("value").GetDecimal());

        var percentTolerance = percent.GetProperty("payload").GetProperty("tolerance");
        Assert.Equal("Percent", percentTolerance.GetProperty("type").GetString());
        Assert.Equal(1m, percentTolerance.GetProperty("value").GetDecimal());
    }

    /// <summary>Заглушка: без эталонного числа элемент валиден.</summary>
    [DatabaseFact]
    public async Task Create_NumberInput_WithoutValue_CreatesStub()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        var response = await PostAsync(client, SetsApi.NumberInputsUrl(setId), """{"question":""}""");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var payload = (await ReadAsync(response)).GetProperty("payload");
        Assert.Equal(string.Empty, payload.GetProperty("question").GetString());
        Assert.Equal(JsonValueKind.Null, payload.GetProperty("value").ValueKind);
    }

    [DatabaseFact]
    public async Task Create_NumberInput_NegativeAndFractionalValues_AreKept()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        var negative = await ReadAsync(await PostAsync(client, SetsApi.NumberInputsUrl(setId),
            """{"question":"t","value":-40.5}"""));
        var small = await ReadAsync(await PostAsync(client, SetsApi.NumberInputsUrl(setId),
            """{"question":"n","value":0.0001}"""));

        Assert.Equal(-40.5m, negative.GetProperty("payload").GetProperty("value").GetDecimal());
        Assert.Equal(0.0001m, small.GetProperty("payload").GetProperty("value").GetDecimal());
    }

    /// <summary>Мусор, который не разбирается как JSON-число или схема: нарушение схемы, а не значения.</summary>
    [Theory]
    [InlineData("""{"question":"q","value":"abc"}""")]
    [InlineData("""{"question":"q","value":"3,14"}""")]
    [InlineData("""{"question":"q","value":"4"}""")]
    [InlineData("""{"question":"q","value":true}""")]
    [InlineData("""{"question":"q","value":[]}""")]
    [InlineData("""{"question":"q","value":"NaN"}""")]
    [InlineData("""{"question":"q","value":1e400}""")]
    [InlineData("""{"question":"q","tolerance":"abc"}""")]
    [InlineData("""{"question":"q","tolerance":{"type":1,"value":0}}""")]
    [InlineData("""{"question":"q","tolerance":{"type":"Absolute","value":"0"}}""")]
    [InlineData("""{"value":4}""")]
    [InlineData("")]
    public async Task Create_NumberInput_MalformedBody_Returns400WithPayloadInvalidCode(string json)
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        await SetsApi.AssertProblemAsync(
            await PostAsync(client, SetsApi.NumberInputsUrl(setId), json),
            HttpStatusCode.BadRequest, "Element.PayloadInvalid", "element.payload");
    }

    [Theory]
    [InlineData("""{"question":"q","value":1234567890123}""")]
    [InlineData("""{"question":"q","value":-1234567890}""")]
    [InlineData("""{"question":"q","value":1.00001}""")]
    public async Task Create_NumberInput_ValueOutsideDigitLimits_Returns400WithValueInvalidCode(string json)
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        await SetsApi.AssertProblemAsync(
            await PostAsync(client, SetsApi.NumberInputsUrl(setId), json),
            HttpStatusCode.BadRequest, "Element.ValueInvalid", "element.payload.value");
    }

    [Theory]
    [InlineData("""{"question":"q","tolerance":{"type":"Foo","value":0}}""")]
    [InlineData("""{"question":"q","tolerance":{"type":"","value":0}}""")]
    public async Task Create_NumberInput_UnknownToleranceType_Returns400WithToleranceTypeInvalidCode(string json)
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        await SetsApi.AssertProblemAsync(
            await PostAsync(client, SetsApi.NumberInputsUrl(setId), json),
            HttpStatusCode.BadRequest, "Element.ToleranceTypeInvalid", "element.payload.tolerance.type");
    }

    [Theory]
    [InlineData("""{"question":"q","tolerance":{"type":"Absolute","value":-0.1}}""")]
    [InlineData("""{"question":"q","tolerance":{"type":"Percent","value":101}}""")]
    [InlineData("""{"question":"q","tolerance":{"type":"Absolute","value":1234567890}}""")]
    public async Task Create_NumberInput_ToleranceValueInvalid_Returns400WithToleranceInvalidCode(string json)
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        await SetsApi.AssertProblemAsync(
            await PostAsync(client, SetsApi.NumberInputsUrl(setId), json),
            HttpStatusCode.BadRequest, "Element.ToleranceInvalid", "element.payload.tolerance.value");
    }

    [DatabaseFact]
    public async Task Create_NumberInput_TooLongQuestion_Returns400WithQuestionTooLongCode()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        await SetsApi.AssertProblemAsync(
            await PostAsync(client, SetsApi.NumberInputsUrl(setId),
                $$"""{"question":"{{new string('я', 1000)}}","value":4}"""),
            HttpStatusCode.BadRequest, "Element.QuestionTooLong", "element.payload.question");
    }

    [DatabaseFact]
    public async Task Update_NumberInput_ChangesValueAndKeepsTypeAndOrder()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var created = await ReadAsync(await PostAsync(client, SetsApi.NumberInputsUrl(setId),
            """{"question":"q","value":3.14}"""));
        var id = SetsApi.IdOf(created);

        var response = await PutAsync(client, $"{SetsApi.NumberInputsUrl(setId)}/{id}",
            $$"""{"question":"Число пи?","value":3.1416,"tolerance":{"type":"Absolute","value":0.01},"updatedAt":"{{SetsApi.UpdatedAtOf(created):O}}"}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var element = await ReadAsync(response);
        Assert.Equal(NumberType, element.GetProperty("type").GetString());
        Assert.Equal("Число пи?", element.GetProperty("payload").GetProperty("question").GetString());
        Assert.Equal(3.1416m, element.GetProperty("payload").GetProperty("value").GetDecimal());

        var page = await SetsApi.ReadPageAsync(client, setId);
        var single = Assert.Single(page.Items);
        Assert.Equal(id, SetsApi.IdOf(single));
    }

    [DatabaseFact]
    public async Task Update_NumberInput_StaleVersion_Returns409WithStaleVersionCode()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var created = await ReadAsync(await PostAsync(client, SetsApi.NumberInputsUrl(setId),
            """{"question":"q","value":4}"""));
        var id = SetsApi.IdOf(created);
        var stale = SetsApi.UpdatedAtOf(created).AddSeconds(-1);

        var response = await PutAsync(client, $"{SetsApi.NumberInputsUrl(setId)}/{id}",
            $$$"""{"question":"q2","value":5,"updatedAt":"{{{stale:o}}}"}""");

        await SetsApi.AssertProblemAsync(response, HttpStatusCode.Conflict, "Element.StaleVersion", "body.updatedAt");
    }

    /// <summary>При замене числа тоже должны быть JSON-числами: строка с числом - нарушение схемы, элемент не меняется.</summary>
    [Theory]
    [InlineData("""{"question":"q2","value":"5"}""")]
    [InlineData("""{"question":"q2","value":5,"tolerance":{"type":"Absolute","value":"0.01"}}""")]
    public async Task Update_NumberInput_NumberAsString_Returns400WithPayloadInvalidCode(string json)
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var created = await ReadAsync(await PostAsync(client, SetsApi.NumberInputsUrl(setId),
            """{"question":"q","value":4}"""));
        var id = SetsApi.IdOf(created);

        await SetsApi.AssertProblemAsync(
            await PutAsync(client, $"{SetsApi.NumberInputsUrl(setId)}/{id}", json),
            HttpStatusCode.BadRequest, "Element.PayloadInvalid", "element.payload");

        var page = await SetsApi.ReadPageAsync(client, setId);
        var single = Assert.Single(page.Items);
        Assert.Equal(id, SetsApi.IdOf(single));
        Assert.Equal(4m, single.GetProperty("payload").GetProperty("value").GetDecimal());
        Assert.Equal(SetsApi.UpdatedAtOf(created), SetsApi.UpdatedAtOf(single));
    }

    /// <summary>Элемент есть, но другого типа: по чужому маршруту он "не найден".</summary>
    [DatabaseFact]
    public async Task Update_NumberInput_ThroughOtherTypeRoute_Returns404WithTypeMismatchCode()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var numberId = SetsApi.IdOf(await ReadAsync(await PostAsync(client, SetsApi.NumberInputsUrl(setId),
            """{"question":"q","value":4}""")));
        var flashcardId = SetsApi.IdOf(await SetsApi.CreateFlashcardAsync(client, setId, "кот", "cat"));

        var numberAsTextInput = await PutAsync(client, $"{SetsApi.TextInputsUrl(setId)}/{numberId}",
            """{"question":"q","acceptedAnswers":["а"]}""");
        var flashcardAsNumber = await PutAsync(client, $"{SetsApi.NumberInputsUrl(setId)}/{flashcardId}",
            """{"question":"q","value":4}""");

        await SetsApi.AssertProblemAsync(numberAsTextInput, HttpStatusCode.NotFound, "Element.TypeMismatch");
        await SetsApi.AssertProblemAsync(flashcardAsNumber, HttpStatusCode.NotFound, "Element.TypeMismatch");
    }

    [DatabaseFact]
    public async Task Delete_NumberInput_RemovesItFromList()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var id = SetsApi.IdOf(await ReadAsync(await PostAsync(client, SetsApi.NumberInputsUrl(setId),
            """{"question":"q","value":4}""")));

        var response = await SetsApi.DeleteAsync(client, $"{SetsApi.ElementsUrl(setId)}/{id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty((await SetsApi.ReadPageAsync(client, setId)).Items);
    }

    [DatabaseFact]
    public async Task Create_NumberInput_SameKeyReplaysResponse_AndDifferentBodyConflicts()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var key = Guid.NewGuid().ToString();
        const string body = """{"question":"q","value":4.000,"tolerance":{"type":"Absolute","value":0}}""";

        var first = await PostAsync(client, SetsApi.NumberInputsUrl(setId), body, key);
        var replay = await PostAsync(client, SetsApi.NumberInputsUrl(setId), body, key);
        var conflict = await PostAsync(client, SetsApi.NumberInputsUrl(setId), """{"question":"q","value":5}""", key);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, replay.StatusCode);
        Assert.Equal(SetsApi.IdOf(await ReadAsync(first)), SetsApi.IdOf(await ReadAsync(replay)));

        await SetsApi.AssertProblemAsync(conflict, HttpStatusCode.Conflict, "Idempotency.KeyReused", "header.Idempotency-Key");
        Assert.Single((await SetsApi.ReadPageAsync(client, setId)).Items);
    }

    [DatabaseFact]
    public async Task Create_NumberInput_StoresNumberInJsonbWithoutTypeKey()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var id = SetsApi.IdOf(await ReadAsync(await PostAsync(client, SetsApi.NumberInputsUrl(setId),
            """{"question":"q","value":3.1400,"tolerance":{"type":"Percent","value":1.0}}""")));

        await using var connection = new NpgsqlConnection(Environment.GetEnvironmentVariable("ConnectionStrings__SetsMigrations"));
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT type, payload ? 'type', payload->>'value', jsonb_typeof(payload->'value'), payload->>'tolerance'
            FROM sets.elements WHERE id = @id
            """;
        command.Parameters.AddWithValue("@id", id);

        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal(NumberType, reader.GetString(0));
        Assert.False(reader.GetBoolean(1));
        Assert.Equal("3.14", reader.GetString(2));
        Assert.Equal("number", reader.GetString(3));
        Assert.Equal("""{"type": "Percent", "value": 1}""", reader.GetString(4));
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string url, string json, string? idempotencyKey = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("Idempotency-Key", idempotencyKey ?? Guid.NewGuid().ToString());
        return client.SendAsync(request);
    }

    private static Task<HttpResponseMessage> PutAsync(HttpClient client, string url, string json) =>
        client.PutAsync(url, new StringContent(json, Encoding.UTF8, "application/json"));

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();
}
