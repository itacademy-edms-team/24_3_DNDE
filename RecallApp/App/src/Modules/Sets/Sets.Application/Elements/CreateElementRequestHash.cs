using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Sets.Domain.Elements;

namespace Sets.Application.Elements;

/// <summary>
/// Предоставляет хеш канонической формы запроса на создание элемента.
/// </summary>
/// <remarks>
/// Хеш считается по разобранному содержимому, а не по сырому JSON:
/// у команды тело уже типизированное и нормализованное, поэтому одинаковый по смыслу запрос
/// всегда даёт одинаковый хеш и ложного конфликта ключа идемпотентности не возникает.
/// </remarks>
public static class CreateElementRequestHash
{
    /// <summary>
    /// Вычисляет хеш канонического представления команды создания флеш-карточки.
    /// </summary>
    /// <param name="payload">Разобранное содержимое карточки.</param>
    /// <returns>SHA-256 в hex-представлении - ключ сравнения тел запросов.</returns>
    public static string Compute(FlashcardPayload payload) =>
        Compute(ElementTypes.Flashcard, FlashcardPayloadResponse.From(payload));

    /// <summary>
    /// Вычисляет хеш канонического представления команды создания элемента «ввод текстового ответа».
    /// </summary>
    /// <param name="payload">Разобранное содержимое элемента.</param>
    /// <returns>SHA-256 в hex-представлении - ключ сравнения тел запросов.</returns>
    public static string Compute(TextInputPayload payload) =>
        Compute(ElementTypes.TextInput, TextInputPayloadResponse.From(payload));

    /// <summary>
    /// Вычисляет хеш канонического представления команды создания элемента «ввод числа».
    /// </summary>
    /// <param name="payload">Разобранное содержимое элемента.</param>
    /// <returns>SHA-256 в hex-представлении - ключ сравнения тел запросов.</returns>
    public static string Compute(NumberInputPayload payload) =>
        Compute(ElementTypes.NumberInput, NumberInputPayloadResponse.From(payload));

    private static string Compute<TPayload>(string type, TPayload payload)
    {
        var canonical = string.Join('|', type, JsonSerializer.Serialize(payload, ElementJson.Contract));

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }
}

/// <summary>
/// Предоставляет настройки JSON контракта элемента.
/// </summary>
internal static class ElementJson
{
    /// <summary>
    /// Настройки контракта: имена свойств в camelCase, как в ответах API.
    /// </summary>
    public static readonly JsonSerializerOptions Contract = new(JsonSerializerDefaults.Web);
}
