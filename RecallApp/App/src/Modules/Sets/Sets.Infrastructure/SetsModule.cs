using Common.Application.Outbox;
using Common.Infrastructure.DomainEvents;
using Common.Infrastructure.Http;
using ErrorOr;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Sets.Application.Abstractions;
using Sets.Application.Elements;
using Sets.Application.Sets;
using Sets.Contracts;
using Sets.Domain;
using Sets.Domain.Elements;
using Sets.Infrastructure.Data;
using Sets.Infrastructure.Contracts;
using Sets.Infrastructure.Data.Idempotency;
using Sets.Infrastructure.Data.Outbox;
using Sets.Infrastructure.Data.Purge;

namespace Sets.Infrastructure;

/// <summary>
/// Композиция модуля Sets: сервисы, маршруты, миграции, проверка связности.
/// Единственная публичная точка модуля.
/// </summary>
public static class SetsModule
{
    /// <summary>Регистрирует модуль на общем runtime-пуле соединений (квота выдаётся хостом).</summary>
    public static IServiceCollection AddSets(this IServiceCollection services, NpgsqlDataSource dataSource)
    {
        // Повреждённая строка роняет чтение сразу: конвертеры значений и конструкторы сущностей
        // проверяют данные при материализации, отдельный interceptor не нужен.
        services.AddSingleton<DomainEventsToOutboxInterceptor>();
        services.AddDbContext<SetsDbContext>((serviceProvider, options) => options
            .UseNpgsql(dataSource, pg => pg.MigrationsHistoryTable("__EFMigrationsHistory", "sets"))
            .AddInterceptors(serviceProvider.GetRequiredService<DomainEventsToOutboxInterceptor>()));

        services.AddMediatR(configuration =>
        {
            configuration.RegisterServicesFromAssembly(typeof(ISetRepository).Assembly);
        });
        services.AddScoped<ISetRepository, SetRepository>();
        services.AddScoped<IElementRepository, ElementRepository>();
        services.AddScoped<ISetsPassingQuery, SetsPassingQuery>();
        services.AddSingleton<IElementAnswerEvaluator, ElementAnswerEvaluator>();
        services.AddScoped<IPositionGenerator, LexoRankPositionGenerator>();
        services.AddScoped<ISetsIdempotencyStore, IdempotencyStore>();
        services.AddScoped<OutboxProcessor>();

        // Доменные события -> MediatR: диспетчер и open-generic обработчик - единственные точки знания MediatR.
        services.AddDomainEventDispatch();

        // Доставка outbox по полосам: fast и slow раздельно, чтобы медленная не блокировала быструю (ADR 0040).
        services.AddOptions<OutboxOptions>().BindConfiguration("Sets:Outbox");
        services.AddHostedService(serviceProvider =>
            ActivatorUtilities.CreateInstance<OutboxDispatcher>(serviceProvider, OutboxLanes.Fast));
        services.AddHostedService(serviceProvider =>
            ActivatorUtilities.CreateInstance<OutboxDispatcher>(serviceProvider, OutboxLanes.Slow));

        // Фоновая чистка истёкших ключей.
        services.AddOptions<IdempotencyCleanupOptions>().BindConfiguration("Sets:Idempotency");
        services.AddHostedService<IdempotencyCleanupService>();

        // Физическая чистка мягко удалённого контента после окна retention (ADR 0036).
        services.AddOptions<SetsPurgeOptions>().BindConfiguration("Sets:Purge");
        services.AddHostedService<SetsPurgeService>();

        return services;
    }

    public static IEndpointRouteBuilder MapSets(this IEndpointRouteBuilder endpoints)
    {
        MapSetEndpoints(endpoints);
        MapElementEndpoints(endpoints);
        return endpoints;
    }

    private static void MapSetEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(SetRoute.Group).WithTags("Sets").RequireAuthorization();

        group.MapGet("/", async (string? cursor, int? pageSize, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new ListSetsQuery(cursor, pageSize), cancellationToken);
            return result.IsError ? result.Errors.ToProblem() : Results.Ok(result.Value);
        });

        // Набор без элементов: элементы приходят отдельным запросом.
        group.MapGet("/{id:guid}", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
        {
            var setKey = SetId.Create(id);
            if (setKey.IsError)
                return setKey.Errors.ToProblem();

            var result = await sender.Send(new GetSetQuery(setKey.Value), cancellationToken);
            return result.IsError ? result.Errors.ToProblem() : Results.Ok(result.Value);
        });

        group.MapPost("/", async (CreateSetRequest request, HttpContext http, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(
                new CreateSetCommand(request.Title, request.Description, IdempotencyKeyFilter.GetCanonicalKey(http)),
                cancellationToken);

            return result.IsError
                ? result.Errors.ToProblem()
                : Results.Created($"{SetRoute.Group}/{result.Value.Id}", result.Value);
        }).AddEndpointFilter<IdempotencyKeyFilter>();

        group.MapPut("/{id:guid}", async (Guid id, UpdateSetRequest request, ISender sender, CancellationToken cancellationToken) =>
        {
            var setKey = SetId.Create(id);
            if (setKey.IsError)
                return setKey.Errors.ToProblem();

            var result = await sender.Send(
                new UpdateSetCommand(setKey.Value, request.Title, request.Description, request.UpdatedAt),
                cancellationToken);

            return result.IsError ? result.Errors.ToProblem() : Results.Ok(result.Value);
        });

        // Тело необязательное: без него оптимистичная проверка по updatedAt не выполняется.
        // DELETE не выводит тело из параметра-модели, поэтому тело читается вручную.
        group.MapDelete("/{id:guid}", async (Guid id, HttpContext http, ISender sender, CancellationToken cancellationToken) =>
        {
            var setKey = SetId.Create(id);
            if (setKey.IsError)
                return setKey.Errors.ToProblem();

            var body = await JsonBody.ReadOptionalAsync<DeleteSetRequest>(http, SetsDomainErrors.Set.PayloadInvalid, cancellationToken);
            if (body.IsError)
                return body.Errors.ToProblem();

            var result = await sender.Send(new DeleteSetCommand(setKey.Value, body.Value?.UpdatedAt), cancellationToken);
            return result.IsError ? result.Errors.ToProblem() : Results.NoContent();
        });
    }

    /// <summary>
    /// Настраивает маршруты элементов:
    /// создание и правка - по маршруту своего типа,
    /// чтение, удаление и перестановка - общие.
    /// </summary>
    /// <remarks>
    /// Создание и правка разделены по типам, потому что тело запроса описывается типом элемента.
    /// Если элемент по маршруту другого типа - <c>Element.TypeMismatch</c>.
    /// </remarks>
    private static void MapElementEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(ElementRoute.Group).WithTags("Elements").RequireAuthorization();

        group.MapGet("/", async (Guid setId, string? cursor, int? pageSize, ISender sender, CancellationToken cancellationToken) =>
        {
            var setKey = SetId.Create(setId);
            if (setKey.IsError)
                return setKey.Errors.ToProblem();

            var result = await sender.Send(new ListElementsQuery(setKey.Value, cursor, pageSize), cancellationToken);
            return result.IsError ? result.Errors.ToProblem() : Results.Ok(result.Value);
        });

        group.MapPost($"/{ElementRoute.Flashcards}", async (
            Guid setId,
            HttpContext http,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var setKey = SetId.Create(setId);
            if (setKey.IsError)
                return setKey.Errors.ToProblem();

            var body = await JsonBody.ReadAsync<FlashcardContentRequest>(
                http, SetsDomainErrors.Element.PayloadInvalid, cancellationToken);
            if (body.IsError)
                return body.Errors.ToProblem();

            var result = await sender.Send(
                new CreateFlashcardCommand(
                    setKey.Value,
                    body.Value,
                    IdempotencyKeyFilter.GetCanonicalKey(http)),
                cancellationToken);

            return result.IsError
                ? result.Errors.ToProblem()
                : Results.Created($"/api/sets/{setId}/elements/{result.Value.Id}", result.Value);
        }).AddEndpointFilter<IdempotencyKeyFilter>();

        group.MapPost($"/{ElementRoute.TextInputs}", async (
            Guid setId,
            HttpContext http,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var setKey = SetId.Create(setId);
            if (setKey.IsError)
                return setKey.Errors.ToProblem();

            var body = await JsonBody.ReadAsync<TextInputContentRequest>(
                http, SetsDomainErrors.Element.PayloadInvalid, cancellationToken);
            if (body.IsError)
                return body.Errors.ToProblem();

            var result = await sender.Send(
                new CreateTextInputCommand(
                    setKey.Value,
                    body.Value,
                    IdempotencyKeyFilter.GetCanonicalKey(http)),
                cancellationToken);

            return result.IsError
                ? result.Errors.ToProblem()
                : Results.Created($"/api/sets/{setId}/elements/{result.Value.Id}", result.Value);
        }).AddEndpointFilter<IdempotencyKeyFilter>();

        group.MapPost($"/{ElementRoute.NumberInputs}", async (
            Guid setId,
            HttpContext http,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var setKey = SetId.Create(setId);
            if (setKey.IsError)
                return setKey.Errors.ToProblem();

            var body = await JsonBody.ReadAsync<NumberInputContentRequest>(
                http, SetsDomainErrors.Element.PayloadInvalid, cancellationToken);
            if (body.IsError)
                return body.Errors.ToProblem();

            var result = await sender.Send(
                new CreateNumberInputCommand(
                    setKey.Value,
                    body.Value,
                    IdempotencyKeyFilter.GetCanonicalKey(http)),
                cancellationToken);

            return result.IsError
                ? result.Errors.ToProblem()
                : Results.Created($"/api/sets/{setId}/elements/{result.Value.Id}", result.Value);
        }).AddEndpointFilter<IdempotencyKeyFilter>();

        group.MapPut($"/{ElementRoute.Flashcards}/{{elementId:guid}}", async (
            Guid setId,
            Guid elementId,
            HttpContext http,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var ids = ElementRouteIds(setId, elementId);
            if (ids.IsError)
                return ids.Errors.ToProblem();

            var body = await JsonBody.ReadAsync<UpdateFlashcardRequest>(
                http, SetsDomainErrors.Element.PayloadInvalid, cancellationToken);
            if (body.IsError)
                return body.Errors.ToProblem();

            var result = await sender.Send(
                new UpdateFlashcardCommand(
                    ids.Value.SetId,
                    ids.Value.ElementId,
                    body.Value.Content,
                    body.Value.UpdatedAt),
                cancellationToken);

            return result.IsError ? result.Errors.ToProblem() : Results.Ok(result.Value);
        });

        group.MapPut($"/{ElementRoute.TextInputs}/{{elementId:guid}}", async (
            Guid setId,
            Guid elementId,
            HttpContext http,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var ids = ElementRouteIds(setId, elementId);
            if (ids.IsError)
                return ids.Errors.ToProblem();

            var body = await JsonBody.ReadAsync<UpdateTextInputRequest>(
                http, SetsDomainErrors.Element.PayloadInvalid, cancellationToken);
            if (body.IsError)
                return body.Errors.ToProblem();

            var result = await sender.Send(
                new UpdateTextInputCommand(
                    ids.Value.SetId,
                    ids.Value.ElementId,
                    body.Value.Content,
                    body.Value.UpdatedAt),
                cancellationToken);

            return result.IsError ? result.Errors.ToProblem() : Results.Ok(result.Value);
        });

        group.MapPut($"/{ElementRoute.NumberInputs}/{{elementId:guid}}", async (
            Guid setId,
            Guid elementId,
            HttpContext http,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var ids = ElementRouteIds(setId, elementId);
            if (ids.IsError)
                return ids.Errors.ToProblem();

            var body = await JsonBody.ReadAsync<UpdateNumberInputRequest>(
                http, SetsDomainErrors.Element.PayloadInvalid, cancellationToken);
            if (body.IsError)
                return body.Errors.ToProblem();

            var result = await sender.Send(
                new UpdateNumberInputCommand(
                    ids.Value.SetId,
                    ids.Value.ElementId,
                    body.Value.Content,
                    body.Value.UpdatedAt),
                cancellationToken);

            return result.IsError ? result.Errors.ToProblem() : Results.Ok(result.Value);
        });

        // Тело необязательное: без него проверка версии не выполняется. DELETE не выводит тело
        // из параметра-модели, поэтому тело читается вручную.
        group.MapDelete("/{elementId:guid}", async (Guid setId, Guid elementId, HttpContext http, ISender sender, CancellationToken cancellationToken) =>
        {
            var ids = ElementRouteIds(setId, elementId);
            if (ids.IsError)
                return ids.Errors.ToProblem();

            var body = await JsonBody.ReadOptionalAsync<DeleteElementRequest>(http, SetsDomainErrors.Element.PayloadInvalid, cancellationToken);
            if (body.IsError)
                return body.Errors.ToProblem();

            var result = await sender.Send(
                new DeleteElementCommand(ids.Value.SetId, ids.Value.ElementId, body.Value?.UpdatedAt),
                cancellationToken);

            return result.IsError ? result.Errors.ToProblem() : Results.NoContent();
        });

        // Перестановка по соседям: элемент встаёт между prev и next, остальные не меняются.
        group.MapPost("/{elementId:guid}/move", async (
            Guid setId,
            Guid elementId,
            MoveElementRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var ids = ElementRouteIds(setId, elementId);
            if (ids.IsError)
                return ids.Errors.ToProblem();

            var previous = NeighbourId(request.PreviousId);
            if (previous.IsError)
                return previous.Errors.ToProblem();

            var next = NeighbourId(request.NextId);
            if (next.IsError)
                return next.Errors.ToProblem();

            var result = await sender.Send(
                new MoveElementCommand(ids.Value.SetId, ids.Value.ElementId, previous.Value, next.Value),
                cancellationToken);

            return result.IsError ? result.Errors.ToProblem() : Results.Ok(result.Value);
        });

        group.MapPost($"/{ElementRoute.Check}", async (
            Guid setId,
            Guid elementId,
            CheckElementAnswerRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var ids = ElementRouteIds(setId, elementId);
            if (ids.IsError)
                return ids.Errors.ToProblem();

            // Отсутствие значения в теле - пустой ответ, а не ошибка схемы.
            var answer = request.Answer ?? default;
            var result = await sender.Send(
                new CheckElementAnswerCommand(ids.Value.SetId, ids.Value.ElementId, answer),
                cancellationToken);

            return result.IsError ? result.Errors.ToProblem() : Results.Ok(result.Value);
        });
    }

    /// <summary>
    /// Разбирает идентификаторы из маршрута элемента: набор и элемент.
    /// </summary>
    /// <remarks>Нулевой <see cref="Guid"/> в маршруте - ошибка домена с кодом, а не «не найдено».</remarks>
    /// <param name="setId">Идентификатор набора из маршрута.</param>
    /// <param name="elementId">Идентификатор элемента из маршрута.</param>
    /// <returns>Пара идентификаторов либо <see cref="SetsDomainErrors.Set.IdInvalid"/> / <see cref="SetsDomainErrors.Element.IdInvalid"/>.</returns>
    private static ErrorOr<(SetId SetId, ElementId ElementId)> ElementRouteIds(Guid setId, Guid elementId) =>
        SetId.Create(setId).Then(set => ElementId.Create(elementId).Then(element => (set, element)));

    /// <summary>
    /// Разбирает идентификатор соседа по перестановке; отсутствие соседа - <see langword="null"/>.
    /// </summary>
    /// <param name="id">Идентификатор соседа из тела запроса или <see langword="null"/>.</param>
    /// <returns>Идентификатор соседа, <see langword="null"/> либо <see cref="SetsDomainErrors.Element.IdInvalid"/>.</returns>
    private static ErrorOr<ElementId?> NeighbourId(Guid? id)
    {
        if (id is null)
        {
            ElementId? none = null;
            return none;
        }

        var created = ElementId.Create(id.Value);
        return created.IsError ? created.Errors : created.Value;
    }

    /// <summary>Применяет миграции модуля.</summary>
    /// <param name="connectionString">Строка подключения пользователя, владеющего схемой sets.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    public static async Task MigrateSets(string connectionString, CancellationToken cancellationToken = default)
    {
        var options = new DbContextOptionsBuilder<SetsDbContext>().UseNpgsql(connectionString,
            pg => pg.MigrationsHistoryTable("__EFMigrationsHistory", "sets")).Options;
        await using var dbContext = new SetsDbContext(options);
        await dbContext.Database.MigrateAsync(cancellationToken);
    }

    public static Task<bool> CanConnectSets(this IServiceProvider services, CancellationToken cancellationToken = default) =>
        services.GetRequiredService<SetsDbContext>().Database.CanConnectAsync(cancellationToken);
}
