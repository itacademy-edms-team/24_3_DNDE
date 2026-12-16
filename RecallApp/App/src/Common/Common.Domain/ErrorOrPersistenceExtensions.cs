using ErrorOr;

namespace Common.Domain;

/// <summary>
/// Расширения для работы с <see cref="ErrorOr"/>.
/// </summary>
public static class ErrorOrPersistenceExtensions
{
    /// <summary>
    /// Извлекает значение из результата либо бросает исключение с перечнем ошибок.
    /// </summary>
    /// <typeparam name="TValue">Тип значения в результате.</typeparam>
    /// <param name="result">Результат проверки значений, прочитанных из БД.</param>
    /// <param name="rawContext">Контекст чтения: сырое значение или описание объекта.</param>
    /// <returns>Значение результата.</returns>
    /// <remarks>
    /// <para>Вызывается в конфигурации сущности для хранения в БД, на этапе после материализации,
    /// чтобы в случае расхождения с инвариантом на месте выбрасывать исключение.</para>
    /// <para>Так устроены все value objects домена: конструктор приватный,
    /// проверяет содержимое выбросом исключений и вызывается только из фабрики <c>Create</c>.
    /// Фабрика же возвращает доменную ошибку для ожидаемого ввода (например, пользовательского).
    /// Восстановление из БД идёт тем же <c>Create</c>, а его ошибка превращается в исключение
    /// методом ниже: повреждённая строка - не пользовательский ввод, а баг или порча данных.</para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">Результат содержит ошибки.</exception>
    public static TValue UnwrapFromDb<TValue>(this ErrorOr<TValue> result, object? rawContext = null)
    {
        if (result.IsError)
        {
            // Для результата-инварианта (ErrorOr<Success>) имя типа значения ничего не говорит.
            var target = typeof(TValue) == typeof(Success) ? "object" : $"'{typeof(TValue).Name}'";
            var errors = string.Join("; ", result.Errors.Select(error => $"{error.Code}: {error.Description}"));
            throw new InvalidOperationException(
                $"Corrupted data in DB for {target}. Context: '{rawContext}'. Errors: [{errors}]");
        }

        return result.Value;
    }
}
