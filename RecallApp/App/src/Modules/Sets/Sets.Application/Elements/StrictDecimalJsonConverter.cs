using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sets.Application.Elements;

/// <summary>
/// Читает число строго как JSON-число: строка с числом отклоняется.
/// </summary>
/// <remarks>
/// <para>Из коробки System.Text.Json разбирает строку <c>"4"</c> в <see cref="decimal"/>:
/// эталон и допуск приняли бы две формы записи одного значения. Контракт требует одну - число.</para>
/// <para>Не число и число вне диапазона - <see cref="JsonException"/>, граница превращает его
/// в <c>Element.PayloadInvalid</c>.</para>
/// </remarks>
public sealed class StrictDecimalJsonConverter : JsonConverter<decimal?>
{
    /// <summary>
    /// Читает JSON-число; строка и любой другой токен - ошибка разбора.
    /// </summary>
    /// <param name="reader">Читатель JSON.</param>
    /// <param name="typeToConvert">Тип, для которого вызван конвертер.</param>
    /// <param name="options">Настройки сериализации.</param>
    /// <returns>Число либо <see langword="null"/> для токена <see langword="null"/>.</returns>
    /// <exception cref="JsonException">Токен - не число, либо число не помещается в <see cref="decimal"/>.</exception>
    public override decimal? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
            return null;

        if (reader.TokenType != JsonTokenType.Number || !reader.TryGetDecimal(out var value))
            throw new JsonException("A JSON number is required.");

        return value;
    }

    /// <summary>
    /// Пишет число; <see langword="null"/> - токеном <see langword="null"/>.
    /// </summary>
    /// <param name="writer">Писатель JSON.</param>
    /// <param name="value">Число или <see langword="null"/>.</param>
    /// <param name="options">Настройки сериализации.</param>
    public override void Write(Utf8JsonWriter writer, decimal? value, JsonSerializerOptions options)
    {
        if (value is { } number)
            writer.WriteNumberValue(number);
        else
            writer.WriteNullValue();
    }
}
