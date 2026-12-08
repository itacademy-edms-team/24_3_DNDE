using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace Tests.Integration.Sets;

/// <summary>
/// Элементы "ввод текстового ответа" (CORE-02) через API: создание с нормализацией,
/// границы и коды ошибок, идемпотентность, обновление без смены типа, хранение в jsonb.
/// </summary>
public sealed class TextInputElementTests : IClassFixture<AppFactory>
{
    private const string TextType = "TextInput";

    private readonly AppFactory _factory;

    public TextInputElementTests(AppFactory factory) => _factory = factory;

    [Fact]
    public async Task Create_TextInput_Anonymous_Returns401()
    {
        var response = await _factory.CreateClient().PostAsync(
            $"/api/sets/{Guid.NewGuid()}/elements",
            JsonContent.Create(new { type = TextType, payload = new { question = "q", acceptedAnswers = new[] { "a" } } }));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    /// <summary>TI-01: новый тип принимается, значения нормализуются, контракт ответа без лишнего.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_Returns201WithNormalizedPayload()
    {
        using var client = CreateClientForNewUser();
        var setId = await CreateSetAsync(client);
        var flashcardId = await CreateFlashcardAsync(client, setId);

        var response = await PostAsync(client, ElementsUrl(setId),
            """{"type":"TextInput","payload":{"question":"  Столица Франции?  ","acceptedAnswers":[" Париж ","Paris"]}}""");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var element = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = element.GetProperty("id").GetGuid();
        Assert.EndsWith($"/api/sets/{setId}/elements/{id}", response.Headers.Location?.ToString());
        Assert.Equal(TextType, element.GetProperty("type").GetString());

        var payload = element.GetProperty("payload");
        Assert.Equal("Столица Франции?", payload.GetProperty("question").GetString());
        Assert.Equal(
            new[] { "Париж", "Paris" },
            payload.GetProperty("acceptedAnswers").EnumerateArray().Select(item => item.GetString()).ToArray());
        Assert.Equal("ignoreCase", payload.GetProperty("matchingRule").GetString());
        Assert.False(payload.TryGetProperty("type", out _));
        Assert.Equal(JsonValueKind.Null, element.GetProperty("images").ValueKind);

        var items = await ReadItemsAsync(client, setId);
        Assert.Equal(new[] { flashcardId, id }, items.Select(IdOf).ToArray());
    }

    /// <summary>TI-02: явно заданное правило сверки переживает запись и чтение.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_ExplicitExactRule_RoundTrips()
    {
        using var client = CreateClientForNewUser();
        var setId = await CreateSetAsync(client);

        var element = await CreateTextAsync(client, setId,
            """{"question":"Формула воды?","acceptedAnswers":["H2O"],"matchingRule":"exact"}""");
        Assert.Equal("exact", element.GetProperty("payload").GetProperty("matchingRule").GetString());

        var items = await ReadItemsAsync(client, setId);
        Assert.Equal("exact", Assert.Single(items).GetProperty("payload").GetProperty("matchingRule").GetString());
    }

    /// <summary>TI-03: неизвестное правило сверки - ошибка с путём к полю, элемент не создаётся.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_UnknownMatchingRule_Returns400WithMatchingRuleInvalidCode()
    {
        using var client = CreateClientForNewUser();
        var setId = await CreateSetAsync(client);

        var response = await PostAsync(client, ElementsUrl(setId),
            """{"type":"TextInput","payload":{"question":"q","acceptedAnswers":["a"],"matchingRule":"strict"}}""");

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "Element.MatchingRuleInvalid", "element.payload.matchingRule");
        Assert.Empty(await ReadItemsAsync(client, setId));
    }

    /// <summary>TI-04: без эталонов элемент не создаётся, в описании - допустимый диапазон.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_NoAnswers_Returns400WithAnswerCountInvalidCode()
    {
        using var client = CreateClientForNewUser();
        var setId = await CreateSetAsync(client);

        var response = await PostAsync(client, ElementsUrl(setId),
            """{"type":"TextInput","payload":{"question":"q","acceptedAnswers":[]}}""");

        var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "Element.AnswerCountInvalid", "element.payload.acceptedAnswers");
        Assert.Contains("1..9", problem.GetProperty("detail").GetString());
    }

    /// <summary>TI-05: девять эталонов допустимы, десять - ошибка.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_TenAnswers_Returns400WithAnswerCountInvalidCode()
    {
        using var client = CreateClientForNewUser();
        var setId = await CreateSetAsync(client);
        var ok = await PostAsync(client, ElementsUrl(setId),
            Body(question: "q", answers: Enumerable.Range(1, 9).Select(i => i.ToString())));
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);

        var response = await PostAsync(client, ElementsUrl(setId),
            Body(question: "q", answers: Enumerable.Range(1, 10).Select(i => i.ToString())));

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "Element.AnswerCountInvalid", "element.payload.acceptedAnswers");
        Assert.Single(await ReadItemsAsync(client, setId));
    }

    /// <summary>TI-06: пустые эталоны после trim хранятся как пустые строки.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_EmptyAnswers_AreKeptAsEmptyStrings()
    {
        using var client = CreateClientForNewUser();
        var setId = await CreateSetAsync(client);

        var mixed = await CreateTextAsync(client, setId,
            """{"question":"q","acceptedAnswers":["Париж","  ",""]}""");
        Assert.Equal(
            new[] { "Париж", "", "" },
            mixed.GetProperty("payload").GetProperty("acceptedAnswers").EnumerateArray().Select(item => item.GetString()).ToArray());

        var only = await CreateTextAsync(client, setId, """{"question":"q","acceptedAnswers":["   "]}""");
        Assert.Equal(
            new[] { "" },
            only.GetProperty("payload").GetProperty("acceptedAnswers").EnumerateArray().Select(item => item.GetString()).ToArray());
    }

    /// <summary>TI-07: эталон 49 символов проходит, 50 - ошибка.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_AnswerLengthBoundary()
    {
        using var client = CreateClientForNewUser();
        var setId = await CreateSetAsync(client);

        var ok = await PostAsync(client, ElementsUrl(setId), Body(question: "q", answers: [new string('а', 49)]));
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);

        var rejected = await PostAsync(client, ElementsUrl(setId), Body(question: "q", answers: [new string('а', 50)]));
        await AssertProblemAsync(rejected, HttpStatusCode.BadRequest, "Element.AnswerTooLong", "element.payload.acceptedAnswers");
    }

    /// <summary>TI-08: вопрос 999 символов проходит, 1000 - ошибка.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_QuestionLengthBoundary()
    {
        using var client = CreateClientForNewUser();
        var setId = await CreateSetAsync(client);

        var ok = await PostAsync(client, ElementsUrl(setId), Body(question: new string('в', 999), answers: ["a"]));
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);

        var rejected = await PostAsync(client, ElementsUrl(setId), Body(question: new string('в', 1000), answers: ["a"]));
        await AssertProblemAsync(rejected, HttpStatusCode.BadRequest, "Element.QuestionTooLong", "element.payload.question");
    }

    /// <summary>TI-09: пустой вопрос и заглушка допустимы; отсутствие ключа вопроса - ошибка схемы.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_EmptyQuestionAndStub_AreCreated()
    {
        using var client = CreateClientForNewUser();
        var setId = await CreateSetAsync(client);

        var empty = await CreateTextAsync(client, setId, """{"question":"","acceptedAnswers":["а"]}""");
        Assert.Equal("", empty.GetProperty("payload").GetProperty("question").GetString());

        var stub = await CreateTextAsync(client, setId, """{"question":"","acceptedAnswers":[""]}""");
        Assert.Equal("", stub.GetProperty("payload").GetProperty("question").GetString());
        Assert.Equal("", stub.GetProperty("payload").GetProperty("acceptedAnswers")[0].GetString());

        var rejected = await PostAsync(client, ElementsUrl(setId), """{"type":"TextInput","payload":{"acceptedAnswers":["а"]}}""");
        await AssertProblemAsync(rejected, HttpStatusCode.BadRequest, "Element.PayloadInvalid", "element.payload");
    }

    /// <summary>TI-10: схема обязательна - неверный тип документа или значения поля даёт PayloadInvalid.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_InvalidPayloadShape_Returns400WithPayloadInvalidCode()
    {
        using var client = CreateClientForNewUser();
        var setId = await CreateSetAsync(client);
        var bodies = new[]
        {
            """{"type":"TextInput","payload":"строка"}""",
            """{"type":"TextInput","payload":{"question":"q","acceptedAnswers":"Париж"}}""",
            """{"type":"TextInput","payload":{"question":"q","acceptedAnswers":["Париж",42]}}""",
            """{"type":"TextInput","payload":{"question":42,"acceptedAnswers":["а"]}}""",
            """{"type":"TextInput","payload":{"question":"q","acceptedAnswers":null}}""",
        };

        foreach (var body in bodies)
        {
            var response = await PostAsync(client, ElementsUrl(setId), body);
            await AssertProblemAsync(response, HttpStatusCode.BadRequest, "Element.PayloadInvalid", "element.payload");
        }

        Assert.Empty(await ReadItemsAsync(client, setId));
    }

    [DatabaseFact]
    public async Task Create_TextInput_MissingPayload_Returns400WithPayloadRequiredCode()
    {
        using var client = CreateClientForNewUser();
        var setId = await CreateSetAsync(client);

        var response = await PostAsync(client, ElementsUrl(setId), """{"type":"TextInput"}""");

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "Element.PayloadRequired", "element.payload");
    }

    /// <summary>TI-11: имя типа разбирается без учёта регистра и крайних пробелов, в ответе - каноническое.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_TypeNameInOtherCase_ReturnsCanonicalType()
    {
        using var client = CreateClientForNewUser();
        var setId = await CreateSetAsync(client);

        foreach (var type in new[] { "textinput", " TextInput " })
        {
            var element = await CreateTextAsync(client, setId, """{"question":"q","acceptedAnswers":["а"]}""", type);
            Assert.Equal(TextType, element.GetProperty("type").GetString());
        }
    }

    /// <summary>TI-12: неизвестные типы по-прежнему отклоняются, флеш-карточка работает как раньше.</summary>
    [DatabaseFact]
    public async Task Create_UnknownTypes_Returns400WithTypeUnsupportedCode()
    {
        using var client = CreateClientForNewUser();
        var setId = await CreateSetAsync(client);

        foreach (var type in new[] { "text_input", "number" })
        {
            var response = await PostAsync(client, ElementsUrl(setId),
                $$$"""{"type":"{{{type}}}","payload":{"question":"q","acceptedAnswers":["а"]}}""");

            await AssertProblemAsync(response, HttpStatusCode.BadRequest, "Element.TypeUnsupported", "element.type");
        }

        var flashcard = await CreateFlashcardAsync(client, setId);
        var items = await ReadItemsAsync(client, setId);
        Assert.Equal(new[] { flashcard }, items.Select(IdOf).ToArray());
        Assert.Equal("flashcard", Assert.Single(items).GetProperty("type").GetString());
    }

    /// <summary>TI-13: тот же конвейер идемпотентности, что у флеш-карточек.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_IdempotencyKey_IsEnforced()
    {
        using var client = CreateClientForNewUser();
        var setId = await CreateSetAsync(client);
        var url = ElementsUrl(setId);
        var body = """{"type":"TextInput","payload":{"question":"Повтор","acceptedAnswers":["а"]}}""";

        var withoutKey = await client.PostAsync(url, new StringContent(body, Encoding.UTF8, "application/json"));
        await AssertProblemAsync(withoutKey, HttpStatusCode.BadRequest, "Idempotency.KeyRequired", "header.Idempotency-Key");

        var key = Guid.NewGuid().ToString();
        var first = await PostAsync(client, url, body, key);
        var second = await PostAsync(client, url, body, key);
        var firstId = (await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var secondId = (await second.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(firstId, secondId);
        Assert.Equal(firstId, Assert.Single(await ReadItemsAsync(client, setId)).GetProperty("id").GetGuid());

        var reused = await PostAsync(client, url,
            """{"type":"TextInput","payload":{"question":"Другой","acceptedAnswers":["а"]}}""", key);
        await AssertProblemAsync(reused, HttpStatusCode.Conflict, "Idempotency.KeyReused", "header.Idempotency-Key");
    }

    /// <summary>TI-14: обновление меняет содержимое своего типа, тип и позиция не меняются.</summary>
    [DatabaseFact]
    public async Task Update_TextInput_NewContent_KeepsTypeAndPosition()
    {
        using var client = CreateClientForNewUser();
        var setId = await CreateSetAsync(client);
        var flashcardId = await CreateFlashcardAsync(client, setId);
        var element = await CreateTextAsync(client, setId, """{"question":"Старый","acceptedAnswers":["а"]}""");
        var id = IdOf(element);
        var createdAt = (await ReadItemsAsync(client, setId))[1].GetProperty("createdAt").GetDateTime();

        var response = await client.PutAsync($"{ElementsUrl(setId)}/{id}",
            new StringContent("""{"payload":{"question":"Новый вопрос","acceptedAnswers":["А"],"matchingRule":"exact"}}""", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(TextType, updated.GetProperty("type").GetString());
        Assert.Equal("Новый вопрос", updated.GetProperty("payload").GetProperty("question").GetString());
        Assert.Equal("exact", updated.GetProperty("payload").GetProperty("matchingRule").GetString());

        var items = await ReadItemsAsync(client, setId);
        Assert.Equal(new[] { flashcardId, id }, items.Select(IdOf).ToArray());
        var stored = items[1];
        Assert.Equal(createdAt, stored.GetProperty("createdAt").GetDateTime());
        Assert.True(stored.GetProperty("updatedAt").GetDateTime() > createdAt);
    }

    [DatabaseFact]
    public async Task Update_TextInput_SameContent_DoesNotBumpUpdatedAt()
    {
        using var client = CreateClientForNewUser();
        var setId = await CreateSetAsync(client);
        var element = await CreateTextAsync(client, setId, """{"question":"  Вопрос  ","acceptedAnswers":[" а ","б"]}""");
        var updatedAt = Assert.Single(await ReadItemsAsync(client, setId)).GetProperty("updatedAt").GetDateTime();

        var response = await client.PutAsync($"{ElementsUrl(setId)}/{IdOf(element)}",
            new StringContent("""{"payload":{"question":"Вопрос","acceptedAnswers":["а","б"],"matchingRule":"ignoreCase"}}""", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stored = Assert.Single(await ReadItemsAsync(client, setId));
        Assert.Equal(updatedAt, stored.GetProperty("updatedAt").GetDateTime());
    }

    /// <summary>TI-15: тело другого типа отклоняется в обе стороны, содержимое не меняется.</summary>
    [DatabaseFact]
    public async Task Update_WithBodyOfAnotherType_Returns400WithPayloadTypeConflictCode()
    {
        using var client = CreateClientForNewUser();
        var setId = await CreateSetAsync(client);
        var flashcardId = await CreateFlashcardAsync(client, setId);
        var textId = IdOf(await CreateTextAsync(client, setId, """{"question":"Вопрос","acceptedAnswers":["а"]}"""));

        var textResponse = await client.PutAsync($"{ElementsUrl(setId)}/{textId}",
            new StringContent("""{"payload":{"term":"a","definition":"b"}}""", Encoding.UTF8, "application/json"));
        await AssertProblemAsync(textResponse, HttpStatusCode.BadRequest, "Element.PayloadTypeConflict", "element.payload");

        var flashcardResponse = await client.PutAsync($"{ElementsUrl(setId)}/{flashcardId}",
            new StringContent("""{"payload":{"question":"q","acceptedAnswers":["а"]}}""", Encoding.UTF8, "application/json"));
        await AssertProblemAsync(flashcardResponse, HttpStatusCode.BadRequest, "Element.PayloadTypeConflict", "element.payload");

        var items = await ReadItemsAsync(client, setId);
        Assert.Equal("Вопрос", items[1].GetProperty("payload").GetProperty("question").GetString());
        Assert.True(items[0].GetProperty("payload").TryGetProperty("term", out _));
    }

    /// <summary>TI-16: удаление идёт по общему конвейеру.</summary>
    [DatabaseFact]
    public async Task Delete_TextInput_RemovesItFromList()
    {
        using var client = CreateClientForNewUser();
        var setId = await CreateSetAsync(client);
        var element = await CreateTextAsync(client, setId, """{"question":"q","acceptedAnswers":["а"]}""");

        var response = await client.DeleteAsync($"{ElementsUrl(setId)}/{IdOf(element)}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await ReadItemsAsync(client, setId));
    }

    /// <summary>TI-17: в jsonb лежит дискриминатор, правило сверки и массив эталонов.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_StoresDiscriminatorAndRuleInJsonb()
    {
        using var client = CreateClientForNewUser();
        var setId = await CreateSetAsync(client);
        var element = await CreateTextAsync(client, setId, """{"question":"q","acceptedAnswers":["а","б"]}""");

        await using var connection = new NpgsqlConnection(
            Environment.GetEnvironmentVariable("ConnectionStrings__SetsMigrations"));
        await connection.OpenAsync();

        await using var command = new NpgsqlCommand(
            """
            SELECT type, payload->>'type', payload->>'matchingRule', jsonb_typeof(payload->'acceptedAnswers')
            FROM sets.elements WHERE id = @id
            """,
            connection);
        command.Parameters.AddWithValue("id", IdOf(element));

        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal(TextType, reader.GetString(0));
        Assert.Equal(TextType, reader.GetString(1));
        Assert.Equal("ignoreCase", reader.GetString(2));
        Assert.Equal("array", reader.GetString(3));
    }

    /// <summary>TI-18: Unicode, переносы строк и внутренние пробелы переживают запись и чтение.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_UnicodeAndLineBreaks_RoundTrip()
    {
        using var client = CreateClientForNewUser();
        var setId = await CreateSetAsync(client);
        var question = "Первая строка\nВторая «строка» 😀 \"с кавычками\"";
        var answer = "Лев   Толстой";

        await CreateTextAsync(client, setId, Payload(question: question, answers: [answer, "  " + answer + "  "]));

        var payload = Assert.Single(await ReadItemsAsync(client, setId)).GetProperty("payload");
        Assert.Equal(question, payload.GetProperty("question").GetString());
        Assert.Equal(
            new[] { answer, answer },
            payload.GetProperty("acceptedAnswers").EnumerateArray().Select(item => item.GetString()).ToArray());
    }

    /// <summary>TI-19: тело чужого типа - конфликт типа, посторонние ключи - ошибка схемы.</summary>
    [DatabaseFact]
    public async Task Create_WithBodyOfAnotherType_ReturnsTypeConflictOrPayloadInvalid()
    {
        using var client = CreateClientForNewUser();
        var setId = await CreateSetAsync(client);

        var textWithFlashcardBody = await PostAsync(client, ElementsUrl(setId),
            """{"type":"TextInput","payload":{"term":"a","definition":"b"}}""");
        await AssertProblemAsync(textWithFlashcardBody, HttpStatusCode.BadRequest, "Element.PayloadTypeConflict", "element.payload");

        var flashcardWithTextBody = await PostAsync(client, ElementsUrl(setId),
            """{"type":"flashcard","payload":{"question":"q","acceptedAnswers":["а"]}}""");
        await AssertProblemAsync(flashcardWithTextBody, HttpStatusCode.BadRequest, "Element.PayloadTypeConflict", "element.payload");

        var unknownKeys = await PostAsync(client, ElementsUrl(setId), """{"type":"TextInput","payload":{"foo":1}}""");
        await AssertProblemAsync(unknownKeys, HttpStatusCode.BadRequest, "Element.PayloadInvalid", "element.payload");

        Assert.Empty(await ReadItemsAsync(client, setId));
    }

    private static string Payload(string question, IEnumerable<string> answers) =>
        JsonSerializer.Serialize(new { question, acceptedAnswers = answers });

    private static string Body(string question, IEnumerable<string> answers) =>
        $$$"""{"type":"{{{TextType}}}","payload":{{{Payload(question, answers)}}}}""";

    private static async Task<JsonElement> CreateTextAsync(
        HttpClient client, Guid setId, string payloadJson, string type = TextType)
    {
        var response = await PostAsync(client, ElementsUrl(setId),
            $$$"""{"type":"{{{type}}}","payload":{{{payloadJson}}}}""");
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<Guid> CreateFlashcardAsync(HttpClient client, Guid setId)
    {
        var response = await PostAsync(client, ElementsUrl(setId),
            """{"type":"flashcard","payload":{"term":"кот","definition":"cat"}}""");
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return IdOf(await response.Content.ReadFromJsonAsync<JsonElement>());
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

    private static async Task<JsonElement> AssertProblemAsync(
        HttpResponseMessage response,
        HttpStatusCode status,
        string title,
        string target)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(title, problem.GetProperty("title").GetString());
        Assert.Equal(target, problem.GetProperty("target").GetString());
        return problem;
    }

    private static async Task<JsonElement[]> ReadItemsAsync(HttpClient client, Guid setId)
    {
        var response = await client.GetAsync(ElementsUrl(setId));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("items").EnumerateArray().ToArray();
    }

    private HttpClient CreateClientForNewUser()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(AppFactory.TestAuthHeader, "true");
        client.DefaultRequestHeaders.Add(AppFactory.TestSubHeader, Guid.NewGuid().ToString());
        return client;
    }

    private static async Task<Guid> CreateSetAsync(HttpClient client)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/sets")
        {
            Content = JsonContent.Create(new { title = "Набор", description = (string?)null }),
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());

        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var set = await response.Content.ReadFromJsonAsync<JsonElement>();
        return set.GetProperty("id").GetGuid();
    }

    private static string ElementsUrl(Guid setId) => $"/api/sets/{setId}/elements";

    private static Guid IdOf(JsonElement item) => item.GetProperty("id").GetGuid();
}
