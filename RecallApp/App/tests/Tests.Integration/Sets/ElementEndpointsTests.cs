using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Sets.Domain;
using Sets.Domain.Elements;
using Sets.Domain.Sets;
using Sets.Infrastructure.Data;

namespace Tests.Integration.Sets;

/// <summary>
/// Флеш-карточки набора: свой маршрут создания и изменения, порядок рангами,
/// перестановка по соседям, курсорная выдача по позиции и оптимистичная блокировка по updatedAt.
/// </summary>
[Collection("App")]
public sealed class ElementEndpointsTests
{
    private readonly AppFactory _factory;

    public ElementEndpointsTests(AppFactory factory) => _factory = factory;

    [Fact]
    public async Task ListElements_Anonymous_Returns401()
    {
        var response = await _factory.CreateClient().GetAsync(SetsApi.ElementsUrl(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [DatabaseFact]
    public async Task CreateFlashcard_Valid_Returns201()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        var response = await SetsApi.PostAsync(
            client,
            SetsApi.FlashcardsUrl(setId),
            new { term = "  serendipity  ", definition = "  счастливая случайность  " });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var element = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(SetsApi.FlashcardType, element.GetProperty("type").GetString());
        var payload = element.GetProperty("payload");
        Assert.Equal("serendipity", payload.GetProperty("term").GetString());
        Assert.Equal("счастливая случайность", payload.GetProperty("definition").GetString());
        // Дискриминатор не дублируется в содержимом: тип уже есть отдельным полем.
        Assert.False(payload.TryGetProperty("type", out _));
        Assert.Equal(element.GetProperty("createdAt").GetDateTimeOffset(), SetsApi.UpdatedAtOf(element));
        Assert.Equal(
            $"{SetsApi.ElementsUrl(setId)}/{SetsApi.IdOf(element)}",
            response.Headers.Location?.ToString());
    }

    [DatabaseFact]
    public async Task CreateFlashcard_StoresTypeInColumnOnly()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var element = await SetsApi.CreateFlashcardAsync(client, setId, "кот", "cat");

        await using var connection = new NpgsqlConnection(
            Environment.GetEnvironmentVariable("ConnectionStrings__SetsMigrations"));
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT type, payload ? 'type', payload->>'term' FROM sets.elements WHERE id = @id",
            connection);
        command.Parameters.AddWithValue("id", SetsApi.IdOf(element));
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal(SetsApi.FlashcardType, reader.GetString(0));
        Assert.False(reader.GetBoolean(1));
        Assert.Equal("кот", reader.GetString(2));
    }

    [DatabaseFact]
    public async Task CreateFlashcard_SecondElement_AppendsAfterFirst()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        var first = await SetsApi.CreateFlashcardAsync(client, setId, "Первый", "Определение 1");
        var second = await SetsApi.CreateFlashcardAsync(client, setId, "Второй", "Определение 2");

        var page = await SetsApi.ReadPageAsync(client, setId);
        Assert.Equal(new[] { SetsApi.IdOf(first), SetsApi.IdOf(second) }, page.Items.Select(SetsApi.IdOf));
    }

    [DatabaseFact]
    public async Task CreateFlashcard_BlankTerm_CreatesStub()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        var response = await SetsApi.PostAsync(
            client, SetsApi.FlashcardsUrl(setId), new { term = "   ", definition = "определение" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var element = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(SetsApi.FlashcardType, element.GetProperty("type").GetString());
        Assert.Equal(string.Empty, element.GetProperty("payload").GetProperty("term").GetString());
        Assert.Equal("определение", element.GetProperty("payload").GetProperty("definition").GetString());
    }

    // Заглушка без текстов создаётся, читается списком и заполняется обычным сохранением.
    [DatabaseFact]
    public async Task CreateFlashcard_MissingTexts_CreatesEmptyStub()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        var created = await SetsApi.PostAsync(client, SetsApi.FlashcardsUrl(setId), new { });

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var stub = await created.Content.ReadFromJsonAsync<JsonElement>();
        var elementId = SetsApi.IdOf(stub);
        Assert.Equal(string.Empty, stub.GetProperty("payload").GetProperty("term").GetString());
        Assert.Equal(string.Empty, stub.GetProperty("payload").GetProperty("definition").GetString());

        var page = await SetsApi.ReadPageAsync(client, setId);
        Assert.Equal(string.Empty, Assert.Single(page.Items).GetProperty("payload").GetProperty("term").GetString());

        var filled = await SetsApi.PutAsync(
            client, $"{SetsApi.FlashcardsUrl(setId)}/{elementId}", new { term = "кот", definition = "cat" });

        Assert.Equal(HttpStatusCode.OK, filled.StatusCode);
        var updated = await filled.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("кот", updated.GetProperty("payload").GetProperty("term").GetString());
    }

    [DatabaseFact]
    public async Task CreateFlashcard_TooLongTerm_Returns400WithTermTooLongCode()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        var response = await SetsApi.PostAsync(
            client, SetsApi.FlashcardsUrl(setId),
            new { term = new string('я', 501), definition = "определение" });

        await SetsApi.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Element.TermTooLong", "element.payload.term");
    }

    [DatabaseFact]
    public async Task CreateFlashcard_ForeignSet_Returns404WithSetNotFoundCode()
    {
        using var owner = _factory.CreateUserClient();
        using var stranger = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(owner));

        var response = await SetsApi.PostAsync(
            client: stranger, SetsApi.FlashcardsUrl(setId), new { term = "a", definition = "b" });

        await SetsApi.AssertProblemAsync(response, HttpStatusCode.NotFound, "Set.NotFound");
    }

    [DatabaseFact]
    public async Task UpdateFlashcard_NewContent_KeepsTypeAndOrder()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var first = await SetsApi.CreateFlashcardAsync(client, setId, "Первый", "Определение 1");
        var second = await SetsApi.CreateFlashcardAsync(client, setId, "Второй", "Определение 2");

        var response = await SetsApi.PutAsync(
            client,
            $"{SetsApi.FlashcardsUrl(setId)}/{SetsApi.IdOf(second)}",
            new { term = "Второй, но переписан", definition = "Новое определение" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(SetsApi.FlashcardType, updated.GetProperty("type").GetString());
        Assert.Equal("Второй, но переписан", updated.GetProperty("payload").GetProperty("term").GetString());
        Assert.True(SetsApi.UpdatedAtOf(updated) > SetsApi.UpdatedAtOf(second));

        var page = await SetsApi.ReadPageAsync(client, setId);
        Assert.Equal(new[] { SetsApi.IdOf(first), SetsApi.IdOf(second) }, page.Items.Select(SetsApi.IdOf));
    }

    [DatabaseFact]
    public async Task UpdateFlashcard_SameContent_DoesNotBumpUpdatedAt()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var element = await SetsApi.CreateFlashcardAsync(client, setId, "Первый", "Определение 1");
        var setBefore = await client.GetFromJsonAsync<JsonElement>($"/api/sets/{setId}");

        var response = await SetsApi.PutAsync(
            client,
            $"{SetsApi.FlashcardsUrl(setId)}/{SetsApi.IdOf(element)}",
            new { term = "Первый", definition = "Определение 1" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(SetsApi.UpdatedAtOf(element), SetsApi.UpdatedAtOf(updated));

        var setAfter = await client.GetFromJsonAsync<JsonElement>($"/api/sets/{setId}");
        Assert.Equal(setBefore.GetProperty("updatedAt").GetDateTimeOffset(), setAfter.GetProperty("updatedAt").GetDateTimeOffset());
    }

    [DatabaseFact]
    public async Task UpdateFlashcard_OtherTypeElement_Returns404WithTypeMismatchCode()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var textInput = await SetsApi.CreateTextInputAsync(client, setId, "Столица Франции?", "Париж");

        var response = await SetsApi.PutAsync(
            client,
            $"{SetsApi.FlashcardsUrl(setId)}/{SetsApi.IdOf(textInput)}",
            new { term = "a", definition = "b" });

        await SetsApi.AssertProblemAsync(response, HttpStatusCode.NotFound, "Element.TypeMismatch");
    }

    [DatabaseFact]
    public async Task UpdateFlashcard_StaleUpdatedAt_Returns409WithStaleVersionCode()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var element = await SetsApi.CreateFlashcardAsync(client, setId, "Первый", "Определение 1");
        var knownUpdatedAt = SetsApi.UpdatedAtOf(element).AddSeconds(1);

        // Первое изменение прошло с версией клиента; следующее приходит с устаревшей версией.
        var first = await SetsApi.PutAsync(
            client,
            $"{SetsApi.FlashcardsUrl(setId)}/{SetsApi.IdOf(element)}",
            new { term = "Изменён", definition = "Определение 1", updatedAt = knownUpdatedAt });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var stale = await SetsApi.PutAsync(
            client,
            $"{SetsApi.FlashcardsUrl(setId)}/{SetsApi.IdOf(element)}",
            new { term = "Ещё раз", definition = "Определение 1", updatedAt = element.GetProperty("createdAt").GetDateTimeOffset() });

        await SetsApi.AssertProblemAsync(response: stale, HttpStatusCode.Conflict, "Element.StaleVersion", "body.updatedAt");
    }

    [DatabaseFact]
    public async Task UpdateFlashcard_UnknownElement_Returns404WithNotFoundCode()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        var response = await SetsApi.PutAsync(
            client, $"{SetsApi.FlashcardsUrl(setId)}/{Guid.NewGuid()}", new { term = "a", definition = "b" });

        await SetsApi.AssertProblemAsync(response, HttpStatusCode.NotFound, "Element.NotFound");
    }

    [DatabaseFact]
    public async Task DeleteElement_MiddleElement_KeepsOrderOfRemaining()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var first = await SetsApi.CreateFlashcardAsync(client, setId, "Первый", "1");
        var second = await SetsApi.CreateFlashcardAsync(client, setId, "Второй", "2");
        var third = await SetsApi.CreateFlashcardAsync(client, setId, "Третий", "3");

        var response = await SetsApi.DeleteAsync(client, $"{SetsApi.ElementsUrl(setId)}/{SetsApi.IdOf(second)}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var page = await SetsApi.ReadPageAsync(client, setId);
        Assert.Equal(new[] { SetsApi.IdOf(first), SetsApi.IdOf(third) }, page.Items.Select(SetsApi.IdOf));
    }

    [DatabaseFact]
    public async Task DeleteElement_StaleUpdatedAt_Returns409AndKeepsElement()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var element = await SetsApi.CreateFlashcardAsync(client, setId, "Первый", "1");
        var stale = SetsApi.UpdatedAtOf(element).AddSeconds(-1);

        var response = await SetsApi.DeleteAsync(
            client, $"{SetsApi.ElementsUrl(setId)}/{SetsApi.IdOf(element)}", new { updatedAt = stale });

        await SetsApi.AssertProblemAsync(response, HttpStatusCode.Conflict, "Element.StaleVersion", "body.updatedAt");
        var page = await SetsApi.ReadPageAsync(client, setId);
        Assert.Equal(SetsApi.IdOf(element), SetsApi.IdOf(Assert.Single(page.Items)));
    }

    [DatabaseFact]
    public async Task MoveElement_ToFront_PutsElementBeforeFirst()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var first = await SetsApi.CreateFlashcardAsync(client, setId, "Первый", "1");
        var second = await SetsApi.CreateFlashcardAsync(client, setId, "Второй", "2");
        var third = await SetsApi.CreateFlashcardAsync(client, setId, "Третий", "3");

        var response = await MoveAsync(client, setId, SetsApi.IdOf(third), previousId: null, nextId: SetsApi.IdOf(first));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await SetsApi.ReadPageAsync(client, setId);
        Assert.Equal(
            new[] { SetsApi.IdOf(third), SetsApi.IdOf(first), SetsApi.IdOf(second) },
            page.Items.Select(SetsApi.IdOf));
    }

    [DatabaseFact]
    public async Task MoveElement_BetweenNeighbours_PlacesElementBetween()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var first = await SetsApi.CreateFlashcardAsync(client, setId, "Первый", "1");
        var second = await SetsApi.CreateFlashcardAsync(client, setId, "Второй", "2");
        var third = await SetsApi.CreateFlashcardAsync(client, setId, "Третий", "3");

        var response = await MoveAsync(client, setId, SetsApi.IdOf(third), previousId: SetsApi.IdOf(first), nextId: SetsApi.IdOf(second));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await SetsApi.ReadPageAsync(client, setId);
        Assert.Equal(
            new[] { SetsApi.IdOf(first), SetsApi.IdOf(third), SetsApi.IdOf(second) },
            page.Items.Select(SetsApi.IdOf));
    }

    [DatabaseFact]
    public async Task MoveElement_ToEnd_PutsElementLast()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var first = await SetsApi.CreateFlashcardAsync(client, setId, "Первый", "1");
        var second = await SetsApi.CreateFlashcardAsync(client, setId, "Второй", "2");
        var third = await SetsApi.CreateFlashcardAsync(client, setId, "Третий", "3");

        var response = await MoveAsync(client, setId, SetsApi.IdOf(first), previousId: SetsApi.IdOf(third), nextId: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await SetsApi.ReadPageAsync(client, setId);
        Assert.Equal(
            new[] { SetsApi.IdOf(second), SetsApi.IdOf(third), SetsApi.IdOf(first) },
            page.Items.Select(SetsApi.IdOf));
    }

    [DatabaseFact]
    public async Task MoveElement_NoNeighbours_Returns400WithNeighboursRequiredCode()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var element = await SetsApi.CreateFlashcardAsync(client, setId, "Первый", "1");

        var response = await MoveAsync(client, setId, SetsApi.IdOf(element), previousId: null, nextId: null);

        await SetsApi.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Element.OrderNeighboursRequired");
    }

    [DatabaseFact]
    public async Task MoveElement_UnknownNeighbour_Returns400WithNeighbourNotFoundCode()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var element = await SetsApi.CreateFlashcardAsync(client, setId, "Первый", "1");

        var response = await MoveAsync(client, setId, SetsApi.IdOf(element), previousId: Guid.NewGuid(), nextId: null);

        await SetsApi.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Element.OrderNeighbourNotFound");
    }

    [DatabaseFact]
    public async Task MoveElement_ForeignSet_Returns404WithSetNotFoundCode()
    {
        using var owner = _factory.CreateUserClient();
        using var stranger = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(owner));
        var element = await SetsApi.CreateFlashcardAsync(owner, setId, "Первый", "1");

        var response = await MoveAsync(stranger, setId, SetsApi.IdOf(element), previousId: null, nextId: null);

        await SetsApi.AssertProblemAsync(response, HttpStatusCode.NotFound, "Set.NotFound");
    }

    [DatabaseFact]
    public async Task MoveElement_ChangesOrderAndBumpsSetKeepsElementTimestamps()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var first = await SetsApi.CreateFlashcardAsync(client, setId, "Первый", "1");
        var second = await SetsApi.CreateFlashcardAsync(client, setId, "Второй", "2");
        var third = await SetsApi.CreateFlashcardAsync(client, setId, "Третий", "3");

        var setBefore = await client.GetFromJsonAsync<JsonElement>($"/api/sets/{setId}");
        var beforeById = (await SetsApi.ReadPageAsync(client, setId))
            .Items.ToDictionary(SetsApi.IdOf, SetsApi.UpdatedAtOf);

        await MoveAsync(client, setId, SetsApi.IdOf(first), previousId: SetsApi.IdOf(third), nextId: null);

        var afterById = (await SetsApi.ReadPageAsync(client, setId))
            .Items.ToDictionary(SetsApi.IdOf, SetsApi.UpdatedAtOf);

        // Смена позиции - структурное изменение набора: метки элементов не двигаются.
        Assert.All(afterById, pair => Assert.Equal(beforeById[pair.Key], pair.Value));

        var setAfter = await client.GetFromJsonAsync<JsonElement>($"/api/sets/{setId}");
        Assert.True(setAfter.GetProperty("updatedAt").GetDateTimeOffset() > setBefore.GetProperty("updatedAt").GetDateTimeOffset());
    }

    [DatabaseFact]
    public async Task ListElements_PageSizeOne_ReturnsOrderWithoutOverlap()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var first = await SetsApi.CreateFlashcardAsync(client, setId, "Первый", "1");
        var second = await SetsApi.CreateFlashcardAsync(client, setId, "Второй", "2");

        var firstPage = await SetsApi.ReadPageAsync(client, setId, pageSize: 1);
        var secondPage = await SetsApi.ReadPageAsync(client, setId, pageSize: 1, cursor: firstPage.NextCursor);

        Assert.Equal(SetsApi.IdOf(first), SetsApi.IdOf(Assert.Single(firstPage.Items)));
        Assert.Equal(SetsApi.IdOf(second), SetsApi.IdOf(Assert.Single(secondPage.Items)));
        Assert.Null(secondPage.NextCursor);
    }

    [DatabaseFact]
    public async Task ListElements_CursorWithEmptyPayload_Returns400WithElementCursorCode()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var cursor = SetsApi.ToBase64Url("{}");

        var response = await client.GetAsync($"{SetsApi.ElementsUrl(setId)}?cursor={Uri.EscapeDataString(cursor)}");

        await SetsApi.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Element.CursorInvalid");
    }

    [DatabaseFact]
    public async Task DeleteSet_ThenListElements_Returns404AndHidesElements()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        await SetsApi.CreateFlashcardAsync(client, setId, "Первый", "1");

        Assert.Equal(HttpStatusCode.NoContent, (await SetsApi.DeleteAsync(client, $"/api/sets/{setId}")).StatusCode);

        var response = await client.GetAsync(SetsApi.ElementsUrl(setId));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [DatabaseFact]
    public async Task CreateFlashcard_BumpsSetUpdatedAt()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var before = await client.GetFromJsonAsync<JsonElement>($"/api/sets/{setId}");

        await SetsApi.CreateFlashcardAsync(client, setId, "Первый", "1");

        var after = await client.GetFromJsonAsync<JsonElement>($"/api/sets/{setId}");
        Assert.True(after.GetProperty("updatedAt").GetDateTimeOffset() > before.GetProperty("updatedAt").GetDateTimeOffset());
    }

    [DatabaseFact]
    public async Task CreateFlashcard_ParallelAppends_BothCreated()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        var responses = await Task.WhenAll(Enumerable.Range(0, 2).Select(index =>
            SetsApi.PostAsync(
                client, SetsApi.FlashcardsUrl(setId), new { term = $"Параллельный {index}", definition = "d" })));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));

        // Оба элемента получили своё место: порядок выдаётся без дублей.
        var page = await SetsApi.ReadPageAsync(client, setId);
        Assert.Equal(2, page.Items.Length);
        Assert.Equal(2, page.Items.Select(SetsApi.IdOf).Distinct().Count());
    }

    [DatabaseFact]
    public async Task CreateFlashcard_SetIsFull_Returns409WithElementLimitReachedCode()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        // Лимит проверяется под блокировкой набора по числу живых элементов; подготовка - напрямую в базе.
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<SetsDbContext>();
            var now = DateTimeOffset.UtcNow;
            context.Elements.AddRange(Enumerable.Range(0, SetConstraints.MaxElements).Select(index =>
                FlashcardElement.Create(
                    SetId.Create(setId).Value,
                    Position.Create($"0|{index:D12}:").Value,
                    FlashcardPayload.Create($"Термин {index}", $"Определение {index}").Value,
                    now).Value));
            await context.SaveChangesAsync();
        }

        var response = await SetsApi.PostAsync(
            client, SetsApi.FlashcardsUrl(setId), new { term = "Лишний", definition = "1" });

        await SetsApi.AssertProblemAsync(response, HttpStatusCode.Conflict, "Set.ElementLimitReached", "body");

        var after = await client.GetFromJsonAsync<JsonElement>($"/api/sets/{setId}");
        Assert.Equal(SetConstraints.MaxElements, after.GetProperty("elementCount").GetInt32());
    }

    /// <summary>Тело удаления необязательное; неверное тело - ошибка с кодом, элемент остаётся на месте.</summary>
    [DatabaseFact]
    public async Task Delete_Element_MalformedBody_Returns400WithPayloadInvalidCode()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var element = await SetsApi.CreateFlashcardAsync(client, setId, "кот", "cat");

        var response = await SetsApi.DeleteAsync(
            client, $"{SetsApi.ElementsUrl(setId)}/{SetsApi.IdOf(element)}", new { updatedAt = "not-a-date" });

        await SetsApi.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Element.PayloadInvalid", "element.payload");
        Assert.Single((await SetsApi.ReadPageAsync(client, setId)).Items);
    }

    /// <summary>Нулевой идентификатор в маршруте - ошибка с кодом, а не «не найдено».</summary>
    [Fact]
    public async Task EmptySetId_Returns400WithSetIdInvalidCode()
    {
        using var client = _factory.CreateUserClient();

        var response = await client.GetAsync(SetsApi.ElementsUrl(Guid.Empty));

        await SetsApi.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Set.IdInvalid");
    }

    [Fact]
    public async Task EmptyElementId_Returns400WithElementIdInvalidCode()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));

        var response = await client.DeleteAsync($"{SetsApi.ElementsUrl(setId)}/{Guid.Empty}");

        await SetsApi.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Element.IdInvalid");
    }

    [Fact]
    public async Task Move_WithEmptyNeighbourId_Returns400WithElementIdInvalidCode()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var elementId = SetsApi.IdOf(await SetsApi.CreateFlashcardAsync(client, setId, "кот", "cat"));

        var response = await MoveAsync(client, setId, elementId, Guid.Empty, null);

        await SetsApi.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Element.IdInvalid");
    }

    private static Task<HttpResponseMessage> MoveAsync(
        HttpClient client,
        Guid setId,
        Guid elementId,
        Guid? previousId,
        Guid? nextId) =>
        SetsApi.PostAsync(client, $"{SetsApi.ElementsUrl(setId)}/{elementId}/move", new { previousId, nextId });
}
