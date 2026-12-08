using ErrorOr;

namespace Sets.Domain.Elements;

/// <summary>
/// Представляет эталон элемента "ввод текстового ответа".
/// </summary>
/// <remarks>
/// Пустой эталон допустим ("").
/// </remarks>
public readonly record struct AcceptedAnswer
{
    private AcceptedAnswer(string value) => Value = value;

    /// <summary>
    /// Значение эталона в виде строки.
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Создаёт эталон из сырой строки, нормализуя её.
    /// </summary>
    /// <param name="raw">Сырая строка; пробелы по краям отбрасываются.</param>
    /// <returns>Новый эталон или ошибка <see cref="ElementErrors.AnswerTooLong"/>.</returns>
    public static ErrorOr<AcceptedAnswer> Create(string? raw)
    {
        var trimmed = raw?.Trim() ?? string.Empty;
        if (trimmed.Length > ElementConstraints.AcceptedAnswerMaxLength)
            return ElementErrors.AnswerTooLong(trimmed.Length);

        return new AcceptedAnswer(trimmed);
    }

    /// <summary>
    /// Восстанавливает эталон из сохранённого значения.
    /// </summary>
    /// <param name="value">Значение из хранилища; считается уже прошедшим проверку при записи.</param>
    /// <returns>Эталон.</returns>
    public static AcceptedAnswer FromStorage(string value) => new(value);

    /// <summary>
    /// Возвращает представление эталона в виде строки.
    /// </summary>
    public override string ToString() => Value;
}
