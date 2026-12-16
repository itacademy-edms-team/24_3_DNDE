using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Tests.Integration.Sets;

/// <summary>
/// Идемпотентность создания элемента: ключ проверяется под локом набора (внутри транзакции),
/// повтор отдаёт сохранённый ответ, другое тело - 409. Ошибка операции ключ не «съедает».
/// </summary>
[Collection("App")]
public sealed class ElementIdempotencyTests
{
    private readonly AppFactory _factory;

    public ElementIdempotencyTests(AppFactory factory) => _factory = factory;

    [Fact]
    public async Task CreateFlashcard_WithoutKey_Returns400WithKeyRequiredCode()
    {
        using var client = _factory.CreateUserClient();
        var setId = Guid.NewGuid();

        var response = await client.PostAsJsonAsync(
            SetsApi.FlashcardsUrl(setId),
            new { term = "a", definition = "b" });

        await SetsApi.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Idempotency.KeyRequired", "header.Idempotency-Key");
    }

    [DatabaseFact]
    public async Task CreateFlashcard_SameKeyAndBodyTwice_CreatesSingleElementAndReplaysResponse()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var key = Guid.NewGuid().ToString();
        const string body = """{"term":"Повтор","definition":"тело"}""";

        var first = await PostAsync(client, SetsApi.FlashcardsUrl(setId), key, body);
        var second = await PostAsync(client, SetsApi.FlashcardsUrl(setId), key, body);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        var firstId = SetsApi.IdOf(await first.Content.ReadFromJsonAsync<JsonElement>());
        Assert.Equal(firstId, SetsApi.IdOf(await second.Content.ReadFromJsonAsync<JsonElement>()));

        var item = Assert.Single((await SetsApi.ReadPageAsync(client, setId)).Items);
        Assert.Equal(firstId, SetsApi.IdOf(item));
    }

    /// <summary>Тот же конвейер работает и для второго типа: повтор возвращает элемент своего типа.</summary>
    [DatabaseFact]
    public async Task CreateTextInput_SameKeyAndBodyTwice_ReplaysTextInputResponse()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var key = Guid.NewGuid().ToString();
        const string body = """{"question":"Повтор","acceptedAnswers":["а"]}""";

        var first = await PostAsync(client, SetsApi.TextInputsUrl(setId), key, body);
        var second = await PostAsync(client, SetsApi.TextInputsUrl(setId), key, body);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var replayed = await second.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(SetsApi.TextInputType, replayed.GetProperty("type").GetString());
        Assert.Equal("Повтор", replayed.GetProperty("payload").GetProperty("question").GetString());
        Assert.Single((await SetsApi.ReadPageAsync(client, setId)).Items);
    }

    [DatabaseFact]
    public async Task CreateFlashcard_SameKeyDifferentBody_Returns409WithKeyReusedCode()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var key = Guid.NewGuid().ToString();

        var first = await PostAsync(client, SetsApi.FlashcardsUrl(setId), key, """{"term":"Первый","definition":"1"}""");
        var second = await PostAsync(client, SetsApi.FlashcardsUrl(setId), key, """{"term":"Другой","definition":"2"}""");

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        await SetsApi.AssertProblemAsync(second, HttpStatusCode.Conflict, "Idempotency.KeyReused", "header.Idempotency-Key");
        Assert.Single((await SetsApi.ReadPageAsync(client, setId)).Items);
    }

    /// <summary>Неудачная попытка создания не должна сжигать ключ: следующий корректный запрос выполняется.</summary>
    [DatabaseFact]
    public async Task CreateFlashcard_FailedAttempt_DoesNotBurnKey()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var key = Guid.NewGuid().ToString();

        // Термин длиннее лимита: операция падает, ключ должен освободиться (откат транзакции).
        var failed = await PostAsync(
            client, SetsApi.FlashcardsUrl(setId), key,
            JsonSerializer.Serialize(new { term = new string('я', 501), definition = "d" }));
        await SetsApi.AssertProblemAsync(failed, HttpStatusCode.BadRequest, "Element.TermTooLong", "element.payload.term");

        // Повтор с тем же ключом, но корректным телом: 201, а не 409 KeyReused.
        var retried = await PostAsync(client, SetsApi.FlashcardsUrl(setId), key, """{"term":"Позиция","definition":"d"}""");
        Assert.Equal(HttpStatusCode.Created, retried.StatusCode);

        Assert.Single((await SetsApi.ReadPageAsync(client, setId)).Items);
    }

    [DatabaseFact]
    public async Task CreateFlashcard_ParallelRequestsWithSameKey_CreateSingleElement()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var key = Guid.NewGuid().ToString();
        const string body = """{"term":"Параллельный","definition":"d"}""";

        var responses = await Task.WhenAll(
            PostAsync(client, SetsApi.FlashcardsUrl(setId), key, body),
            PostAsync(client, SetsApi.FlashcardsUrl(setId), key, body));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
        var ids = await Task.WhenAll(responses.Select(async response =>
            SetsApi.IdOf(await response.Content.ReadFromJsonAsync<JsonElement>())));
        Assert.Single(ids.Distinct());
        Assert.Single((await SetsApi.ReadPageAsync(client, setId)).Items);
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string url, string key, string json)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("Idempotency-Key", key);
        return client.SendAsync(request);
    }
}
