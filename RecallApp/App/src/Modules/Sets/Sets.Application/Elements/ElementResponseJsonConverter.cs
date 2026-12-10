using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sets.Application.Elements;

/// <summary>
/// Восстанавливает ответ элемента по полю <c>type</c> независимо от его позиции в документе.
/// </summary>
/// <remarks>
/// <para>Встроенная полиморфная сериализация требует, чтобы дискриминатор шёл первым свойством.
/// Хранилище идемпотентности держит ответ в <c>jsonb</c>, где порядок ключей не сохраняется,
/// поэтому тип здесь ищется в любом месте документа.</para>
/// <para>Запись идёт своим типом ответа: поле <c>type</c> даёт свойство <see cref="ElementResponse.Type"/>.</para>
/// <para>Новый тип элемента - новая запись-наследник <see cref="ElementResponse"/> и две ветки:
/// здесь и в <see cref="ElementResponse.From"/>.</para>
/// </remarks>
public sealed class ElementResponseJsonConverter : JsonConverter<ElementResponse>
{
    private static readonly Dictionary<string, Type> DerivedTypes = new(StringComparer.Ordinal)
    {
        [ElementTypes.Flashcard] = typeof(FlashcardResponse),
        [ElementTypes.TextInput] = typeof(TextInputResponse),
        [ElementTypes.NumberInput] = typeof(NumberInputResponse),
    };

    /// <summary>
    /// Восстанавливает ответ элемента по дискриминатору <c>type</c>.
    /// </summary>
    /// <param name="reader">Читатель JSON.</param>
    /// <param name="typeToConvert">Тип, для которого вызван конвертер.</param>
    /// <param name="options">Настройки сериализации.</param>
    /// <returns>Ответ элемента своего типа.</returns>
    /// <exception cref="JsonException">Документ не объект или дискриминатор отсутствует либо неизвестен.</exception>
    public override ElementResponse Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException("Element response must be a JSON object.");

        using var document = JsonDocument.ParseValue(ref reader);
        var root = document.RootElement;

        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("type", out var typeProperty)
            || typeProperty.ValueKind != JsonValueKind.String
            || typeProperty.GetString() is not { } typeName
            || !DerivedTypes.TryGetValue(typeName, out var derivedType))
            throw new JsonException("Element response has no known 'type' discriminator.");

        return root.Deserialize(derivedType, options) as ElementResponse
            ?? throw new JsonException("Element response is null.");
    }

    /// <summary>
    /// Пишет ответ элемента его типом: поле <c>type</c> берётся из <see cref="ElementResponse.Type"/>.
    /// </summary>
    /// <param name="writer">Писатель JSON.</param>
    /// <param name="value">Ответ элемента.</param>
    /// <param name="options">Настройки сериализации.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Для этого типа ответа нет правила записи: добавлен новый наследник, которого не знает конвертер.
    /// </exception>
    public override void Write(Utf8JsonWriter writer, ElementResponse value, JsonSerializerOptions options)
    {
        if (!DerivedTypes.ContainsValue(value.GetType()))
            throw new ArgumentOutOfRangeException(nameof(value), value.GetType(), "Unknown element response type.");

        JsonSerializer.Serialize(writer, value, value.GetType(), options);
    }
}
