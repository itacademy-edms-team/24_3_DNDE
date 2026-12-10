using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace Tests.Integration.Sets;

/// <summary>
/// Элементы "ввод текстового ответа" (CORE-02) через API: свой маршрут, нормализация,
/// границы и коды ошибок, идемпотентность, обновление без смены типа, хранение в jsonb.
/// </summary>
[Collection("App")]
public sealed class TextInputElementTests
{
    private const string TextType = SetsApi.TextInputType;

    private readonly AppFactory _factory;

    public TextInputElementTests(AppFactory factory) => _factory = factory;

    [Fact]
    public async Task Create_TextInput_Anonymous_Returns401()
    {
        var response = await _factory.CreateClient().PostAsync(
            SetsApi.TextInputsUrl(Guid.NewGuid()),
            JsonContent.Create(new { question = "q", acceptedAnswers = new[] { "a" } }));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    /// <summary>TI-01: тип принимается, значения нормализуются, в ответе только поля своего типа.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_Returns201WithNormalizedPayload()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var flashcardId = SetsApi.IdOf(await SetsApi.CreateFlashcardAsync(client, setId, "кот", "cat"));

        var response = await PostAsync(client, SetsApi.TextInputsUrl(setId),
            """{"question":"  Столица Франции?  ","acceptedAnswers":[" Париж ","Paris"]}""");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var element = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = SetsApi.IdOf(element);
        Assert.Equal($"/api/sets/{setId}/elements/{id}", response.Headers.Location?.ToString());
        Assert.Equal(TextType, element.GetProperty("type").GetString());
        // Изображения есть только у карточки: у ввода текста этого поля нет.
        Assert.False(element.TryGetProperty("images", out _));

        var payload = element.GetProperty("payload");
        Assert.Equal("Столица Франции?", payload.GetProperty("question").GetString());
        Assert.Equal(
            new[] { "Париж", "Paris" },
            payload.GetProperty("acceptedAnswers").EnumerateArray().Select(item => item.GetString()).ToArray());
        Assert.Equal("ignoreCase", payload.GetProperty("matchingRule").GetString());
        Assert.False(payload.TryGetProperty("type", out _));

        var page = await SetsApi.ReadPageAsync(client, setId);
        Assert.Equal(new[] { flashcardId, id }, page.Items.Select(SetsApi.IdOf).ToArray());
        Assert.Equal(SetsApi.FlashcardType, page.Items[0].GetProperty("type").GetString());
        Assert.Equal(JsonValueKind.Null, page.Items[0].GetProperty("images").ValueKind);
    }

    /// <summary>TI-02: явно заданное правило сверки переживает запись и чтение.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_ExplicitExactRule_RoundTrips()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        await PostAsync(client, SetsApi.TextInputsUrl(setId),
            """{"question":"Формула воды?","acceptedAnswers":["H2O"],"matchingRule":"exact"}""");

        var element = Assert.Single((await SetsApi.ReadPageAsync(client, setId)).Items);
        Assert.Equal("exact", element.GetProperty("payload").GetProperty("matchingRule").GetString());
    }

    /// <summary>TI-03: неизвестное правило сверки - ошибка с путём к полю, элемент не создаётся.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_UnknownMatchingRule_Returns400WithMatchingRuleInvalidCode()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        var response = await PostAsync(client, SetsApi.TextInputsUrl(setId),
            """{"question":"q","acceptedAnswers":["a"],"matchingRule":"strict"}""");

        await SetsApi.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Element.MatchingRuleInvalid", "element.payload.matchingRule");
        Assert.Empty((await SetsApi.ReadPageAsync(client, setId)).Items);
    }

    /// <summary>TI-04: без эталонов элемент не создаётся; отсутствие ключа или null - ошибка схемы.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_WithoutAnswers_Returns400()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        var empty = await PostAsync(client, SetsApi.TextInputsUrl(setId),
            """{"question":"q","acceptedAnswers":[]}""");
        var problem = await SetsApi.AssertProblemAsync(empty, HttpStatusCode.BadRequest, "Element.AnswerCountInvalid", "element.payload.acceptedAnswers");
        Assert.Contains("1..9", problem.GetProperty("detail").GetString());

        var nullAnswers = await PostAsync(client, SetsApi.TextInputsUrl(setId),
            """{"question":"q","acceptedAnswers":null}""");
        await SetsApi.AssertProblemAsync(nullAnswers, HttpStatusCode.BadRequest, "Element.PayloadInvalid", "element.payload");

        var missingAnswers = await PostAsync(client, SetsApi.TextInputsUrl(setId), """{"question":"q"}""");
        await SetsApi.AssertProblemAsync(missingAnswers, HttpStatusCode.BadRequest, "Element.PayloadInvalid", "element.payload");

        // null внутри массива - та же ошибка схемы: домен значений без null не принимает.
        var nullItem = await PostAsync(client, SetsApi.TextInputsUrl(setId),
            """{"question":"q","acceptedAnswers":["а",null]}""");
        await SetsApi.AssertProblemAsync(nullItem, HttpStatusCode.BadRequest, "Element.PayloadInvalid", "element.payload");

        var nullQuestion = await PostAsync(client, SetsApi.TextInputsUrl(setId),
            """{"question":null,"acceptedAnswers":["а"]}""");
        await SetsApi.AssertProblemAsync(nullQuestion, HttpStatusCode.BadRequest, "Element.PayloadInvalid", "element.payload");

        Assert.Empty((await SetsApi.ReadPageAsync(client, setId)).Items);
    }

    /// <summary>TI-05: девять эталонов допустимы, десять - ошибка.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_TenAnswers_Returns400WithAnswerCountInvalidCode()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        var ok = await SetsApi.PostAsync(client, SetsApi.TextInputsUrl(setId), Body(Enumerable.Range(1, 9)));
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);

        var response = await SetsApi.PostAsync(client, SetsApi.TextInputsUrl(setId), Body(Enumerable.Range(1, 10)));

        await SetsApi.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Element.AnswerCountInvalid", "element.payload.acceptedAnswers");
        Assert.Single((await SetsApi.ReadPageAsync(client, setId)).Items);
    }

    /// <summary>TI-06: пустые эталоны после trim хранятся как пустые строки.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_EmptyAnswers_AreKeptAsEmptyStrings()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        var mixed = await PostAsync(client, SetsApi.TextInputsUrl(setId),
            """{"question":"q","acceptedAnswers":["Париж","  ",""]}""");
        var only = await PostAsync(client, SetsApi.TextInputsUrl(setId),
            """{"question":"q","acceptedAnswers":["   "]}""");

        Assert.Equal(new[] { "Париж", "", "" }, Answers(await ReadAsync(mixed)));
        Assert.Equal(new[] { "" }, Answers(await ReadAsync(only)));
    }

    /// <summary>TI-07: эталон 49 символов проходит, 50 - ошибка.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_AnswerLengthBoundary()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        var ok = await SetsApi.PostAsync(client, SetsApi.TextInputsUrl(setId), Body("q", [new string('а', 49)]));
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);

        var rejected = await SetsApi.PostAsync(client, SetsApi.TextInputsUrl(setId), Body("q", [new string('а', 50)]));
        await SetsApi.AssertProblemAsync(rejected, HttpStatusCode.BadRequest, "Element.AnswerTooLong", "element.payload.acceptedAnswers");
    }

    /// <summary>TI-08: вопрос 999 символов проходит, 1000 - ошибка.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_QuestionLengthBoundary()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        var ok = await SetsApi.PostAsync(client, SetsApi.TextInputsUrl(setId), Body(new string('в', 999), ["а"]));
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);

        var rejected = await SetsApi.PostAsync(client, SetsApi.TextInputsUrl(setId), Body(new string('в', 1000), ["а"]));
        await SetsApi.AssertProblemAsync(rejected, HttpStatusCode.BadRequest, "Element.QuestionTooLong", "element.payload.question");
    }

    /// <summary>TI-09: заглушка (пустой вопрос и пустой эталон) допустима.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_Stub_IsCreated()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        var stub = await SetsApi.CreateTextInputAsync(client, setId, "", "");

        var payload = stub.GetProperty("payload");
        Assert.Equal("", payload.GetProperty("question").GetString());
        Assert.Equal(new[] { "" }, payload.GetProperty("acceptedAnswers").EnumerateArray().Select(item => item.GetString()).ToArray());
        Assert.Equal("ignoreCase", payload.GetProperty("matchingRule").GetString());
    }

    /// <summary>TI-10: схема обязательна - неверный JSON, тип документа или тип значения поля даёт PayloadInvalid.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_InvalidBody_Returns400WithPayloadInvalidCode()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        string[] bodies =
        [
            """{"term":"a","definition":"b"}""",
            """"строка"""",
            """{"question":"q","acceptedAnswers":"Париж"}""",
            """{"question":"q","acceptedAnswers":["Париж",42]}""",
            """{"question":42,"acceptedAnswers":["а"]}""",
            """{"question":"q","acceptedAnswers":["а"],""",
            "",
        ];

        foreach (var body in bodies)
        {
            var response = await PostAsync(client, SetsApi.TextInputsUrl(setId), body);
            await SetsApi.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Element.PayloadInvalid", "element.payload");
        }

        var noBody = await PostAsync(client, SetsApi.TextInputsUrl(setId), null);
        await SetsApi.AssertProblemAsync(noBody, HttpStatusCode.BadRequest, "Element.PayloadInvalid", "element.payload");

        Assert.Empty((await SetsApi.ReadPageAsync(client, setId)).Items);
    }

    /// <summary>
    /// Тип задаётся маршрутом: неизвестный тип - несуществующий маршрут.
    /// Маршрутизатор отвечает 405, потому что путь подходит под маршруты других методов (DELETE, PUT).
    /// </summary>
    [DatabaseFact]
    public async Task Create_UnknownTypeRoute_IsNotRouted()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        var response = await SetsApi.PostAsync(
            client, $"{SetsApi.ElementsUrl(setId)}/number-inputs", new { question = "q", acceptedAnswers = new[] { "1" } });

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    /// <summary>TI-13: тот же конвейер идемпотентности, что у карточек.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_IdempotencyKey_IsEnforced()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var url = SetsApi.TextInputsUrl(setId);
        const string body = """{"question":"Повтор","acceptedAnswers":["а"]}""";

        var withoutKey = await client.PostAsync(url, new StringContent(body, Encoding.UTF8, "application/json"));
        await SetsApi.AssertProblemAsync(withoutKey, HttpStatusCode.BadRequest, "Idempotency.KeyRequired", "header.Idempotency-Key");

        var key = Guid.NewGuid().ToString();
        var first = await PostAsync(client, url, body, key);
        var second = await PostAsync(client, url, body, key);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        var firstId = SetsApi.IdOf(await ReadAsync(first));
        Assert.Equal(firstId, SetsApi.IdOf(await ReadAsync(second)));
        Assert.Equal(firstId, SetsApi.IdOf(Assert.Single((await SetsApi.ReadPageAsync(client, setId)).Items)));

        var reused = await PostAsync(client, url, """{"question":"Другой","acceptedAnswers":["а"]}""", key);
        await SetsApi.AssertProblemAsync(reused, HttpStatusCode.Conflict, "Idempotency.KeyReused", "header.Idempotency-Key");
    }

    /// <summary>TI-14: обновление меняет содержимое, тип и позиция не меняются.</summary>
    [DatabaseFact]
    public async Task Update_TextInput_NewContent_KeepsTypeAndPosition()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var flashcardId = SetsApi.IdOf(await SetsApi.CreateFlashcardAsync(client, setId, "кот", "cat"));
        var element = await SetsApi.CreateTextInputAsync(client, setId, "Старый", "а");
        var id = SetsApi.IdOf(element);

        var response = await SetsApi.PutAsync(client, $"{SetsApi.TextInputsUrl(setId)}/{id}",
            new { question = "Новый вопрос", acceptedAnswers = new[] { "А" }, matchingRule = "exact" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(TextType, updated.GetProperty("type").GetString());
        Assert.Equal("Новый вопрос", updated.GetProperty("payload").GetProperty("question").GetString());
        Assert.Equal("exact", updated.GetProperty("payload").GetProperty("matchingRule").GetString());
        Assert.Equal(element.GetProperty("createdAt").GetDateTimeOffset(), updated.GetProperty("createdAt").GetDateTimeOffset());
        Assert.True(SetsApi.UpdatedAtOf(updated) > SetsApi.UpdatedAtOf(element));

        var page = await SetsApi.ReadPageAsync(client, setId);
        Assert.Equal(new[] { flashcardId, id }, page.Items.Select(SetsApi.IdOf).ToArray());
    }

    [DatabaseFact]
    public async Task Update_TextInput_SameContent_DoesNotBumpUpdatedAt()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var element = await SetsApi.CreateTextInputAsync(client, setId, "  Вопрос  ", " а ", "б");
        var setBefore = await client.GetFromJsonAsync<JsonElement>($"/api/sets/{setId}");

        // Те же значения после нормализации: правила сверки не менялось.
        var response = await SetsApi.PutAsync(client, $"{SetsApi.TextInputsUrl(setId)}/{SetsApi.IdOf(element)}",
            new { question = "Вопрос", acceptedAnswers = new[] { "а", "б" }, matchingRule = "ignoreCase" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stored = Assert.Single((await SetsApi.ReadPageAsync(client, setId)).Items);
        Assert.Equal(SetsApi.UpdatedAtOf(element), SetsApi.UpdatedAtOf(stored));
        var setAfter = await client.GetFromJsonAsync<JsonElement>($"/api/sets/{setId}");
        Assert.Equal(
            setBefore.GetProperty("updatedAt").GetDateTimeOffset(),
            setAfter.GetProperty("updatedAt").GetDateTimeOffset());
    }

    /// <summary>TI-15: маршрут другого типа не меняет элемент, тип и содержимое на месте.</summary>
    [DatabaseFact]
    public async Task Update_ThroughOtherTypeRoute_Returns404WithTypeMismatchCode()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var flashcardId = SetsApi.IdOf(await SetsApi.CreateFlashcardAsync(client, setId, "кот", "cat"));
        var textId = SetsApi.IdOf(await SetsApi.CreateTextInputAsync(client, setId, "Вопрос", "а"));

        var textThroughFlashcards = await SetsApi.PutAsync(client, $"{SetsApi.FlashcardsUrl(setId)}/{textId}",
            new { term = "a", definition = "b" });
        await SetsApi.AssertProblemAsync(textThroughFlashcards, HttpStatusCode.NotFound, "Element.TypeMismatch");

        var flashcardThroughTextInputs = await SetsApi.PutAsync(client, $"{SetsApi.TextInputsUrl(setId)}/{flashcardId}",
            new { question = "q", acceptedAnswers = new[] { "а" } });
        await SetsApi.AssertProblemAsync(flashcardThroughTextInputs, HttpStatusCode.NotFound, "Element.TypeMismatch");

        var page = await SetsApi.ReadPageAsync(client, setId);
        Assert.Equal("кот", page.Items[0].GetProperty("payload").GetProperty("term").GetString());
        Assert.Equal("Вопрос", page.Items[1].GetProperty("payload").GetProperty("question").GetString());
    }

    /// <summary>TI-16: удаление идёт по общему конвейеру.</summary>
    [DatabaseFact]
    public async Task Delete_TextInput_RemovesItFromList()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var element = await SetsApi.CreateTextInputAsync(client, setId, "q", "а");

        var response = await SetsApi.DeleteAsync(client, $"{SetsApi.ElementsUrl(setId)}/{SetsApi.IdOf(element)}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty((await SetsApi.ReadPageAsync(client, setId)).Items);
    }

    /// <summary>TI-17: в jsonb лежат вопрос, правило сверки и массив эталонов; тип - только в столбце.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_StoresRuleAndAnswersInJsonb()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var element = await SetsApi.CreateTextInputAsync(client, setId, "q", "а", "б");

        await using var connection = new NpgsqlConnection(
            Environment.GetEnvironmentVariable("ConnectionStrings__SetsMigrations"));
        await connection.OpenAsync();

        await using var command = new NpgsqlCommand(
            """
            SELECT type, payload ? 'type', payload->>'matchingRule', jsonb_typeof(payload->'acceptedAnswers')
            FROM sets.elements WHERE id = @id
            """,
            connection);
        command.Parameters.AddWithValue("id", SetsApi.IdOf(element));

        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal(TextType, reader.GetString(0));
        Assert.False(reader.GetBoolean(1));
        Assert.Equal("ignoreCase", reader.GetString(2));
        Assert.Equal("array", reader.GetString(3));
    }

    /// <summary>TI-18: Unicode, переносы строк и внутренние пробелы переживают запись и чтение.</summary>
    [DatabaseFact]
    public async Task Create_TextInput_UnicodeAndLineBreaks_RoundTrip()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var question = "Первая строка\nВторая «строка» 😀 \"с кавычками\"";
        var answer = "Лев   Толстой";

        await SetsApi.CreateTextInputAsync(client, setId, question, answer, $"  {answer}  ");

        var payload = Assert.Single((await SetsApi.ReadPageAsync(client, setId)).Items).GetProperty("payload");
        Assert.Equal(question, payload.GetProperty("question").GetString());
        Assert.Equal(
            new[] { answer, answer },
            payload.GetProperty("acceptedAnswers").EnumerateArray().Select(item => item.GetString()).ToArray());
    }

    private static string?[] Answers(JsonElement element) =>
        element.GetProperty("payload").GetProperty("acceptedAnswers")
            .EnumerateArray().Select(item => item.GetString()).ToArray();

    private static object Body(string question = "q", string[]? answers = null) =>
        new { question, acceptedAnswers = answers };

    private static object Body(IEnumerable<int> answerNumbers) =>
        new { question = "q", acceptedAnswers = answerNumbers.Select(number => number.ToString()).ToArray() };

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<HttpResponseMessage> PostAsync(
        HttpClient client, string url, string? json, string? idempotencyKey = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = json is null ? null : new StringContent(json, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("Idempotency-Key", idempotencyKey ?? Guid.NewGuid().ToString());
        return await client.SendAsync(request);
    }
}
