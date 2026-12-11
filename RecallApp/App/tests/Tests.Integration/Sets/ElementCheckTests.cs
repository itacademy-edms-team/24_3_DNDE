using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Sets.Contracts;

namespace Tests.Integration.Sets;

/// <summary>
/// Проверка ответа в предпросмотре владельца (POST .../elements/{id}/check): общий маршрут
/// для проверяемых типов, вердикт с эталоном, коды ошибок. Без сессии и записей.
/// </summary>
[Collection("App")]
public sealed class ElementCheckTests
{
    private readonly AppFactory _factory;

    public ElementCheckTests(AppFactory factory) => _factory = factory;

    private static string CheckUrl(Guid setId, Guid elementId) => $"/api/sets/{setId}/elements/{elementId}/check";

    [Fact]
    public async Task Check_Anonymous_Returns401()
    {
        var response = await _factory.CreateClient().PostAsync(
            CheckUrl(Guid.NewGuid(), Guid.NewGuid()),
            JsonContent.Create(new { answer = "x" }));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [DatabaseFact]
    public async Task Check_TextInput_ReturnsVerdictWithReference()
    {
        using var client = _factory.CreateUserClient();
        var setId = (await SetsApi.CreateSetAsync(client)).GetProperty("id").GetGuid();
        var element = await SetsApi.CreateTextInputAsync(client, setId, "Столица Франции?", "Париж", "Paris");

        var response = await SetsApi.PostAsync(
            client, CheckUrl(setId, SetsApi.IdOf(element)), new { answer = "  париж " });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // Степень совпадения уходит строкой: клиент разбирает ответ без знания C#-типов.
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Accepted", document.RootElement.GetProperty("match").GetString());

        var verdict = document.RootElement.Deserialize<ElementVerdict>(
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Equal(AnswerMatch.Accepted, verdict!.Match);
        Assert.True(verdict.IsPassed);
        Assert.Equal("Париж / Paris", verdict.Reference);
        Assert.Null(verdict.Deviation);
    }

    [DatabaseFact]
    public async Task Check_NumberInput_WrongAnswer_ReturnsReferenceAndDeviation()
    {
        using var client = _factory.CreateUserClient();
        var setId = (await SetsApi.CreateSetAsync(client)).GetProperty("id").GetGuid();
        var element = await SetsApi.CreateNumberInputAsync(client, setId, "π?", 3.14m, "Absolute", 0.02m);

        var response = await SetsApi.PostAsync(
            client, CheckUrl(setId, SetsApi.IdOf(element)), new { answer = "3,2" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var verdict = await response.Content.ReadFromJsonAsync<ElementVerdict>();
        Assert.Equal(AnswerMatch.Rejected, verdict!.Match);
        Assert.False(verdict.IsPassed);
        Assert.Equal("3,14 ± 0,02", verdict.Reference);
        Assert.Equal("+0,06", verdict.Deviation);
    }

    [DatabaseFact]
    public async Task Check_BlankAnswer_IsRejectedNotError()
    {
        using var client = _factory.CreateUserClient();
        var setId = (await SetsApi.CreateSetAsync(client)).GetProperty("id").GetGuid();
        var element = await SetsApi.CreateNumberInputAsync(client, setId, "π?", 3.14m);

        var blanks = new object?[] { new { answer = "   " }, new { answer = (string?)null }, new { } };

        foreach (var body in blanks)
        {
            var response = await SetsApi.PostAsync(client, CheckUrl(setId, SetsApi.IdOf(element)), body);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var verdict = await response.Content.ReadFromJsonAsync<ElementVerdict>();
            Assert.Equal(AnswerMatch.Rejected, verdict!.Match);
            Assert.Equal("3,14 ± 0", verdict.Reference);
        }
    }

    [DatabaseFact]
    public async Task Check_AnswerIsNotAValue_Returns400WithAnswerInvalid()
    {
        using var client = _factory.CreateUserClient();
        var setId = (await SetsApi.CreateSetAsync(client)).GetProperty("id").GetGuid();
        var number = await SetsApi.CreateNumberInputAsync(client, setId, "π?", 3.14m);
        var text = await SetsApi.CreateTextInputAsync(client, setId, "Столица?", "Париж");

        var letters = await SetsApi.PostAsync(client, CheckUrl(setId, SetsApi.IdOf(number)), new { answer = "abc" });
        await SetsApi.AssertProblemAsync(letters, HttpStatusCode.BadRequest, "Element.AnswerInvalid", "body.answer");

        // Число вместо строки для текстового элемента - тоже не кандидат.
        var wrongKind = await SetsApi.PostAsync(client, CheckUrl(setId, SetsApi.IdOf(text)), new { answer = 4 });
        await SetsApi.AssertProblemAsync(wrongKind, HttpStatusCode.BadRequest, "Element.AnswerInvalid", "body.answer");
    }

    [DatabaseFact]
    public async Task Check_Flashcard_Returns400NotAnswerable()
    {
        using var client = _factory.CreateUserClient();
        var setId = (await SetsApi.CreateSetAsync(client)).GetProperty("id").GetGuid();
        var card = await SetsApi.CreateFlashcardAsync(client, setId, "кот", "cat");

        var response = await SetsApi.PostAsync(client, CheckUrl(setId, SetsApi.IdOf(card)), new { answer = "cat" });

        await SetsApi.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Element.NotAnswerable", "body");
    }

    [DatabaseFact]
    public async Task Check_ForeignSetOrMissingElement_Returns404()
    {
        using var owner = _factory.CreateUserClient(out var ownerId);
        var setId = (await SetsApi.CreateSetAsync(owner)).GetProperty("id").GetGuid();
        var element = await SetsApi.CreateTextInputAsync(owner, setId, "q", "a");

        using var stranger = _factory.CreateUserClient();
        var foreign = await SetsApi.PostAsync(
            stranger, CheckUrl(setId, SetsApi.IdOf(element)), new { answer = "a" });
        await SetsApi.AssertProblemAsync(foreign, HttpStatusCode.NotFound, "Set.NotFound");

        var missing = await SetsApi.PostAsync(owner, CheckUrl(setId, Guid.NewGuid()), new { answer = "a" });
        await SetsApi.AssertProblemAsync(missing, HttpStatusCode.NotFound, "Element.NotFound");

        Assert.NotEqual(Guid.Empty, ownerId);
    }

    [DatabaseFact]
    public async Task Check_DoesNotTouchElementVersion()
    {
        using var client = _factory.CreateUserClient();
        var setId = (await SetsApi.CreateSetAsync(client)).GetProperty("id").GetGuid();
        var element = await SetsApi.CreateNumberInputAsync(client, setId, "π?", 3.14m);
        var elementId = SetsApi.IdOf(element);

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var response = await SetsApi.PostAsync(client, CheckUrl(setId, elementId), new { answer = "3,2" });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        var page = await SetsApi.ReadPageAsync(client, setId);
        var stored = Assert.Single(page.Items);
        Assert.Equal(SetsApi.UpdatedAtOf(element), stored.GetProperty("updatedAt").GetDateTimeOffset());
    }

    [DatabaseFact]
    public async Task Check_MalformedRouteIds_Returns400()
    {
        using var client = _factory.CreateUserClient();

        var badSet = await client.PostAsync(
            $"/api/sets/{Guid.Empty}/elements/{Guid.NewGuid()}/check",
            JsonContent.Create(new { answer = "a" }));
        await SetsApi.AssertProblemAsync(badSet, HttpStatusCode.BadRequest, "Set.IdInvalid");
    }
}
