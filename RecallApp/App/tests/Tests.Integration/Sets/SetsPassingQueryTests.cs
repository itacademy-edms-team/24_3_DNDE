using System.Text.Json;
using ErrorOr;
using Microsoft.Extensions.DependencyInjection;
using Sets.Contracts;
using Sets.Domain;

namespace Tests.Integration.Sets;

/// <summary>
/// Контракт Sets -> Study: проекция без эталона, заглушки отфильтрованы, сверка по текущей версии элемента.
/// </summary>
[Collection("App")]
public sealed class SetsPassingQueryTests(AppFactory factory)
{
    private const string Blank = "   ";

    [DatabaseFact]
    public async Task GetForPassing_ReturnsLiveElementsWithoutStubsAndWithoutReference()
    {
        using var client = factory.CreateUserClient(out var sub);
        var setId = (await SetsApi.CreateSetAsync(client, "Для прохождения")).GetProperty("id").GetGuid();
        var ownerId = await factory.ResolveOwnerIdAsync(sub);

        var cardId = SetsApi.IdOf(await SetsApi.CreateFlashcardAsync(client, setId, "кот", "cat"));
        await SetsApi.CreateFlashcardAsync(client, setId, "", "");
        var textId = SetsApi.IdOf(await SetsApi.CreateTextInputAsync(client, setId, "Столица Франции?", "Париж"));
        await SetsApi.CreateTextInputAsync(client, setId, "", "Париж");
        var numberId = SetsApi.IdOf(await SetsApi.CreateNumberInputAsync(client, setId, "Сколько?", 4));
        await SetsApi.CreateNumberInputAsync(client, setId, "", null);

        var set = await Query().GetForPassingAsync(ownerId, setId, CancellationToken.None);

        Assert.False(set.IsError);
        Assert.Equal([cardId, textId, numberId], set.Value.Elements.Select(element => element.Id).ToArray());
        Assert.Equal("Для прохождения", set.Value.Title);

        var card = set.Value.Elements[0];
        Assert.Equal(PassingKind.SelfAssessed, card.Kind);
        Assert.Equal("кот", card.Front);
        Assert.Equal("cat", card.Back);

        var text = set.Value.Elements[1];
        Assert.Equal(PassingKind.ServerChecked, text.Kind);
        Assert.Equal("Столица Франции?", text.Front);
        Assert.Null(text.Back);

        var number = set.Value.Elements[2];
        Assert.Equal(PassingKind.ServerChecked, number.Kind);
        Assert.Null(number.Back);
    }

    [DatabaseFact]
    public async Task GetForPassing_OnlyStubs_ReturnsEmptyList()
    {
        using var client = factory.CreateUserClient(out var sub);
        var setId = (await SetsApi.CreateSetAsync(client, "Только заглушки")).GetProperty("id").GetGuid();
        var ownerId = await factory.ResolveOwnerIdAsync(sub);

        await SetsApi.CreateFlashcardAsync(client, setId, "", "");
        await SetsApi.CreateTextInputAsync(client, setId, "", "");

        var set = await Query().GetForPassingAsync(ownerId, setId, CancellationToken.None);

        Assert.False(set.IsError);
        Assert.Empty(set.Value.Elements);
    }

    [DatabaseFact]
    public async Task GetForPassing_ForeignOrDeletedSet_ReturnsSetNotFound()
    {
        using var client = factory.CreateUserClient(out var sub);
        var setId = (await SetsApi.CreateSetAsync(client, "Чужой")).GetProperty("id").GetGuid();
        var ownerId = await factory.ResolveOwnerIdAsync(sub);
        await SetsApi.CreateFlashcardAsync(client, setId, "кот", "cat");

        var foreign = await Query().GetForPassingAsync(Guid.NewGuid(), setId, CancellationToken.None);
        Assert.Equal("Set.NotFound", foreign.FirstError.Code);

        var deleted = await client.DeleteAsync($"/api/sets/{setId}");
        Assert.Equal(System.Net.HttpStatusCode.NoContent, deleted.StatusCode);

        var gone = await Query().GetForPassingAsync(ownerId, setId, CancellationToken.None);
        Assert.Equal("Set.NotFound", gone.FirstError.Code);
    }

    [DatabaseFact]
    public async Task Evaluate_TextAnswer_ReturnsVerdictByCurrentVersion()
    {
        using var client = factory.CreateUserClient(out var sub);
        var setId = (await SetsApi.CreateSetAsync(client, "Сверка")).GetProperty("id").GetGuid();
        var ownerId = await factory.ResolveOwnerIdAsync(sub);
        var elementId = (await SetsApi.CreateTextInputAsync(client, setId, "Столица Франции?", "Париж")).GetProperty("id").GetGuid();

        var accepted = await Query().EvaluateAsync(ownerId, elementId, Json("\"париж\""), CancellationToken.None);
        Assert.Equal(AnswerMatch.Accepted, accepted.Value.Match);

        // Эталон поправили посреди «сессии»: сверка идёт с новой версией.
        var updated = await SetsApi.PutAsync(
            client,
            $"/api/sets/{setId}/elements/text-inputs/{elementId}",
            new { question = "Столица Франции?", acceptedAnswers = new[] { "Лондон" } });
        Assert.Equal(System.Net.HttpStatusCode.OK, updated.StatusCode);

        var stale = await Query().EvaluateAsync(ownerId, elementId, Json("\"париж\""), CancellationToken.None);
        Assert.Equal(AnswerMatch.Rejected, stale.Value.Match);
    }

    [DatabaseFact]
    public async Task Evaluate_NumberAnswer_ReturnsVerdictWithDeviation()
    {
        using var client = factory.CreateUserClient(out var sub);
        var setId = (await SetsApi.CreateSetAsync(client, "Сверка числа")).GetProperty("id").GetGuid();
        var ownerId = await factory.ResolveOwnerIdAsync(sub);
        var elementId = SetsApi.IdOf(await SetsApi.CreateNumberInputAsync(client, setId, "Сколько?", 3.14m, "Absolute", 0.02m));

        var verdict = await Query().EvaluateAsync(ownerId, elementId, Json("\"3,17\""), CancellationToken.None);

        Assert.False(verdict.IsError);
        Assert.Equal(AnswerMatch.Rejected, verdict.Value.Match);
        Assert.Equal("3,14 ± 0,02", verdict.Value.Reference);
        Assert.Equal("+0,03", verdict.Value.Deviation);
    }

    [DatabaseFact]
    public async Task Evaluate_Flashcard_IsNotAnswerable()
    {
        using var client = factory.CreateUserClient(out var sub);
        var setId = (await SetsApi.CreateSetAsync(client, "Карточка")).GetProperty("id").GetGuid();
        var ownerId = await factory.ResolveOwnerIdAsync(sub);
        var elementId = (await SetsApi.CreateFlashcardAsync(client, setId, "кот", "cat")).GetProperty("id").GetGuid();

        var result = await Query().EvaluateAsync(ownerId, elementId, Json("\"кот\""), CancellationToken.None);

        Assert.Equal("Element.NotAnswerable", result.FirstError.Code);
    }

    [DatabaseFact]
    public async Task Evaluate_MissingForeignDeletedOrBlank_IsNotFoundOrRejected()
    {
        using var client = factory.CreateUserClient(out var sub);
        var setId = (await SetsApi.CreateSetAsync(client, "Ошибки")).GetProperty("id").GetGuid();
        var ownerId = await factory.ResolveOwnerIdAsync(sub);
        var elementId = (await SetsApi.CreateTextInputAsync(client, setId, "Столица Франции?", "Париж")).GetProperty("id").GetGuid();

        Assert.Equal("Element.NotFound", (await Query().EvaluateAsync(ownerId, Guid.NewGuid(), Json("\"x\""), CancellationToken.None)).FirstError.Code);
        Assert.Equal("Element.NotFound", (await Query().EvaluateAsync(Guid.NewGuid(), elementId, Json("\"x\""), CancellationToken.None)).FirstError.Code);

        var blank = await Query().EvaluateAsync(ownerId, elementId, Json($"\"{Blank}\""), CancellationToken.None);
        Assert.Equal(AnswerMatch.Rejected, blank.Value.Match);

        var removed = await client.DeleteAsync($"/api/sets/{setId}/elements/{elementId}");
        Assert.Equal(System.Net.HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal("Element.NotFound", (await Query().EvaluateAsync(ownerId, elementId, Json("\"x\""), CancellationToken.None)).FirstError.Code);
    }

    [DatabaseFact]
    public async Task Evaluate_AnswerThatIsNotAValue_IsAnswerInvalid()
    {
        using var client = factory.CreateUserClient(out var sub);
        var setId = (await SetsApi.CreateSetAsync(client, "Мусор")).GetProperty("id").GetGuid();
        var ownerId = await factory.ResolveOwnerIdAsync(sub);
        var numberId = (await SetsApi.CreateNumberInputAsync(client, setId, "Сколько?", 4, "Absolute", 0)).GetProperty("id").GetGuid();

        var result = await Query().EvaluateAsync(ownerId, numberId, Json("\"abc\""), CancellationToken.None);

        Assert.Equal("Element.AnswerInvalid", result.FirstError.Code);
        Assert.Equal("body.answer", result.FirstError.Metadata!["target"]);
    }

    private ISetsPassingQuery Query()
    {
        var scope = factory.Services.CreateScope();
        scopes.Add(scope);
        return scope.ServiceProvider.GetRequiredService<ISetsPassingQuery>();
    }

    private readonly List<IServiceScope> scopes = [];

    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();
}
