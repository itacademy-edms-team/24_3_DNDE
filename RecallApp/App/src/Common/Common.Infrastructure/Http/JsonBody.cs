using System.Text.Json;
using ErrorOr;
using Microsoft.AspNetCore.Http;

namespace Common.Infrastructure.Http;

/// <summary>
/// Предоставляет чтение тела запроса как JSON с доменным кодом ошибки вместо ответа 400 без кода.
/// </summary>
/// <remarks>
/// Стандартная привязка тела в minimal API превращает неверный JSON в 400 без ProblemDetails.
/// Модули, у которых тело - часть контракта с кодами, читают тело через этот помощник
/// и возвращают свою ошибку валидации с путём к полю.
/// </remarks>
public static class JsonBody
{
    /// <summary>
    /// Читает тело запроса и разбирает его в <typeparamref name="TRequest"/>.
    /// </summary>
    /// <param name="http">Контекст запроса.</param>
    /// <param name="invalidError">Ошибка для пустого тела или JSON, который не разбирается в запрос.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <typeparam name="TRequest">Тип тела запроса.</typeparam>
    /// <returns>Разобранное тело или <paramref name="invalidError"/>.</returns>
    public static async Task<ErrorOr<TRequest>> ReadAsync<TRequest>(
        HttpContext http,
        Error invalidError,
        CancellationToken cancellationToken)
        where TRequest : class
    {
        try
        {
            // Тело без JSON-типа содержимого ReadFromJsonAsync не читает (InvalidOperationException):
            // такой запрос тоже считается нечитаемым.
            if (!http.Request.HasJsonContentType())
                return invalidError;

            var request = await http.Request.ReadFromJsonAsync<TRequest>(cancellationToken: cancellationToken);
            return request is null ? invalidError : request;
        }
        catch (JsonException)
        {
            return invalidError;
        }
    }

    /// <summary>
    /// Читает необязательное тело запроса: без тела возвращает <see langword="null"/>.
    /// </summary>
    /// <remarks>
    /// Нужна там, где тело несут GET или DELETE: фреймворк для них не выводит тело из параметра
    /// (<c>DisableInferBodyFromParameters</c>), поэтому параметр-модель в обработчике невозможен.
    /// </remarks>
    /// <param name="http">Контекст запроса.</param>
    /// <param name="invalidError">Ошибка для JSON, который не разбирается в запрос.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <typeparam name="TRequest">Тип тела запроса.</typeparam>
    /// <returns>
    /// Разобранное тело, <see langword="null"/> - если тела нет, или <paramref name="invalidError"/>.
    /// </returns>
    public static async Task<ErrorOr<TRequest?>> ReadOptionalAsync<TRequest>(
        HttpContext http,
        Error invalidError,
        CancellationToken cancellationToken)
        where TRequest : class
    {
        var hasBody = http.Request.ContentLength is > 0
            || http.Request.Headers.ContainsKey("Transfer-Encoding");

        if (!hasBody)
        {
            TRequest? none = null;
            return none;
        }

        var body = await ReadAsync<TRequest>(http, invalidError, cancellationToken);
        return body.IsError ? body.Errors : body.Value;
    }
}
