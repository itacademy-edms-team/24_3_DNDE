using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Accounts.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tests.Integration.Sets;

/// <summary>
/// Общие помощники HTTP-тестов Sets: клиенты от имени нового пользователя,
/// создание наборов и элементов, чтение страниц и ProblemDetails.
/// </summary>
internal static class SetsApi
{
    public const string FlashcardType = "flashcard";

    public const string TextInputType = "TextInput";

    public const string NumberInputType = "NumberInput";

    public static HttpClient CreateUserClient(this AppFactory factory)
        => factory.CreateUserClient(out _);

    /// <summary>Клиент нового пользователя; ownerId - идентификатор доменного пользователя (sub).</summary>
    public static HttpClient CreateUserClient(this AppFactory factory, out Guid ownerId)
    {
        ownerId = Guid.NewGuid();
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(AppFactory.TestAuthHeader, "true");
        client.DefaultRequestHeaders.Add(AppFactory.TestSubHeader, ownerId.ToString());
        return client;
    }

    /// <summary>Доменный идентификатор пользователя по sub: JIT-провижининг выдаёт свой id, отличный от токена.
    /// Работает только после первого запроса клиента - до него доменного пользователя нет.</summary>
    public static async Task<Guid> ResolveOwnerIdAsync(this AppFactory factory, Guid keycloakSub)
    {
        using var scope = factory.Services.CreateScope();
        var accounts = scope.ServiceProvider.GetRequiredService<AccountsDbContext>();
        return await accounts.Users
            .Where(user => user.KeycloakSub == keycloakSub)
            .Select(user => user.Id)
            .SingleAsync();
    }
    
    public static string ElementsUrl(Guid setId) => $"/api/sets/{setId}/elements";

    public static string FlashcardsUrl(Guid setId) => $"{ElementsUrl(setId)}/flashcards";

    public static string TextInputsUrl(Guid setId) => $"{ElementsUrl(setId)}/text-inputs";

    public static string NumberInputsUrl(Guid setId) => $"{ElementsUrl(setId)}/number-inputs";

    public static Guid IdOf(JsonElement item) => item.GetProperty("id").GetGuid();

    public static DateTimeOffset UpdatedAtOf(JsonElement item) => item.GetProperty("updatedAt").GetDateTimeOffset();

    /// <summary>POST набора с обязательным Idempotency-Key: каждый вызов получает свой ключ.</summary>
    public static async Task<JsonElement> CreateSetAsync(HttpClient client, string title = "Набор")
    {
        var response = await PostAsync(client, "/api/sets", new { title, description = (string?)null });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    /// <summary>POST с обязательным Idempotency-Key: каждый вызов получает свой ключ.</summary>
    public static Task<HttpResponseMessage> PostAsync(HttpClient client, string url, object? body) =>
        SendAsync(client, HttpMethod.Post, url, body, idempotencyKey: Guid.NewGuid().ToString());

    public static Task<HttpResponseMessage> PostAsync(HttpClient client, string url, object? body, string idempotencyKey) =>
        SendAsync(client, HttpMethod.Post, url, body, idempotencyKey);

    public static Task<HttpResponseMessage> PutAsync(HttpClient client, string url, object? body) =>
        SendAsync(client, HttpMethod.Put, url, body, idempotencyKey: null);

    /// <summary>DELETE с необязательным телом (known updatedAt) и без тела.</summary>
    public static Task<HttpResponseMessage> DeleteAsync(HttpClient client, string url, object? body = null) =>
        SendAsync(client, HttpMethod.Delete, url, body, idempotencyKey: null);

    private static Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string url,
        object? body,
        string? idempotencyKey)
    {
        var request = new HttpRequestMessage(method, url);
        if (body is not null)
            request.Content = JsonContent.Create(body);

        if (idempotencyKey is not null)
            request.Headers.Add("Idempotency-Key", idempotencyKey);

        return client.SendAsync(request);
    }

    public static async Task<JsonElement> CreateFlashcardAsync(
        HttpClient client,
        Guid setId,
        string term,
        string definition,
        Guid? frontImageId = null,
        Guid? backImageId = null)
    {
        var response = await PostAsync(
            client, FlashcardsUrl(setId), new { term, definition, frontImageId, backImageId });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<JsonElement> CreateTextInputAsync(
        HttpClient client,
        Guid setId,
        string question,
        params string[] acceptedAnswers)
    {
        var response = await PostAsync(client, TextInputsUrl(setId), new { question, acceptedAnswers });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<JsonElement> CreateNumberInputAsync(
        HttpClient client,
        Guid setId,
        string question,
        decimal? value,
        string toleranceType = "Absolute",
        decimal toleranceValue = 0)
    {
        var response = await PostAsync(
            client, NumberInputsUrl(setId),
            new { question, value, tolerance = new { type = toleranceType, value = toleranceValue } });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    /// <summary>Читает ProblemDetails: код - в title, путь к полю - в target.</summary>
    public static async Task<JsonElement> ReadProblemAsync(HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    /// <summary>Проверяет статус, код и путь к полю; возвращает документ с деталями.</summary>
    public static async Task<JsonElement> AssertProblemAsync(
        HttpResponseMessage response,
        HttpStatusCode status,
        string title,
        string? target = null)
    {
        Assert.Equal(status, response.StatusCode);
        var problem = await ReadProblemAsync(response);
        Assert.Equal(title, problem.GetProperty("title").GetString());
        if (target is not null)
            Assert.Equal(target, problem.GetProperty("target").GetString());

        return problem;
    }

    public static async Task<Page> ReadPageAsync(HttpClient client, Guid setId, int? pageSize = null, string? cursor = null)
    {
        var query = new List<string>();
        if (pageSize is not null) query.Add($"pageSize={pageSize}");
        if (cursor is not null) query.Add($"cursor={Uri.EscapeDataString(cursor)}");

        var url = query.Count == 0 ? ElementsUrl(setId) : $"{ElementsUrl(setId)}?{string.Join("&", query)}";
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return new Page(
            body.GetProperty("items").EnumerateArray().ToArray(),
            body.GetProperty("nextCursor").ValueKind == JsonValueKind.Null
                ? null
                : body.GetProperty("nextCursor").GetString());
    }

    public static string ToBase64Url(string value) =>
        Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(value))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    public sealed record Page(JsonElement[] Items, string? NextCursor);
}
