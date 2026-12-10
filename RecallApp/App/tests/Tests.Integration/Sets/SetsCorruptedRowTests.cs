using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Sets.Domain.Elements;
using Sets.Domain.Sets;
using Sets.Infrastructure.Data;

namespace Tests.Integration.Sets;

/// <summary>
/// Испорченные строки роняют чтение сразу (fail fast): служебные метки и содержимое элемента
/// проверяются при материализации из БД - и на чтение через контекст, и на чтение через API.
/// </summary>
[Collection("App")]
public sealed class SetsCorruptedRowTests
{
    private readonly AppFactory _factory;

    public SetsCorruptedRowTests(AppFactory factory) => _factory = factory;

    [DatabaseFact]
    public async Task Set_UpdatedAtBeforeCreatedAt_ThrowsOnRead()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        await ExecuteSqlAsync($"UPDATE sets.sets SET updated_at = created_at - interval '1 day' WHERE id = '{setId}';");

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => ReadAsync<SetsDbContext, Set>($"SELECT * FROM sets.sets WHERE id = '{setId}'"));

        Assert.Contains("Corrupted data in DB", exception.Message);
        Assert.Contains("Audit.UpdatedAtBeforeCreatedAt", exception.Message);
    }

    [DatabaseFact]
    public async Task Element_DeletedAtBeforeCreatedAt_ThrowsOnRead()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var elementId = SetsApi.IdOf(await SetsApi.CreateFlashcardAsync(client, setId, "кот", "cat"));
        await ExecuteSqlAsync($"UPDATE sets.elements SET deleted_at = created_at - interval '1 day' WHERE id = '{elementId}';");

        // Глобальный фильтр скрывает удалённые: читаем напрямую, минуя его.
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => ReadAsync<SetsDbContext, Element>($"SELECT * FROM sets.elements WHERE id = '{elementId}'", ignoreFilters: true));

        Assert.Contains("Corrupted data in DB", exception.Message);
        Assert.Contains("Audit.DeletedAtBeforeCreatedAt", exception.Message);
    }

    [DatabaseFact]
    public async Task Element_PayloadViolatesSchema_ThrowsOnRead()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        var elementId = SetsApi.IdOf(await SetsApi.CreateFlashcardAsync(client, setId, "кот", "cat"));
        // Валидный jsonb, но без обязательного определения: домен такую строку не принимает.
        await ExecuteSqlAsync($"UPDATE sets.elements SET payload = '{{\"term\":\"кот\"}}'::jsonb WHERE id = '{elementId}';");

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => ReadAsync<SetsDbContext, Element>($"SELECT * FROM sets.elements WHERE id = '{elementId}'"));

        Assert.Contains("Corrupted data in DB", exception.Message);
        Assert.Contains("Element.DefinitionRequired", exception.Message);
    }

    [DatabaseFact]
    public async Task Element_CorruptedRow_ApiReturns500()
    {
        using var client = _factory.CreateUserClient();
        var setId = SetsApi.IdOf(await SetsApi.CreateSetAsync(client));
        await SetsApi.CreateFlashcardAsync(client, setId, "кот", "cat");
        await ExecuteSqlAsync($"UPDATE sets.elements SET updated_at = created_at - interval '1 day' WHERE set_id = '{setId}';");

        var response = await client.GetAsync(SetsApi.ElementsUrl(setId));

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    private async Task<object> ReadAsync<TContext, TEntity>(string sql, bool ignoreFilters = false)
        where TContext : DbContext
        where TEntity : class
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();
        var query = context.Set<TEntity>().FromSqlRaw(sql).AsNoTracking();
        if (ignoreFilters)
            query = query.IgnoreQueryFilters();

        return await query.SingleAsync();
    }

    private async Task ExecuteSqlAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(
            Environment.GetEnvironmentVariable("ConnectionStrings__SetsMigrations"));
        await connection.OpenAsync();

        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
