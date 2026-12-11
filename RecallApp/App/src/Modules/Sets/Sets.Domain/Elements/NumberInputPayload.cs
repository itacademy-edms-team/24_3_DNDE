using ErrorOr;

namespace Sets.Domain.Elements;

/// <summary>
/// Представляет содержимое элемента "ввод числа": вопрос, эталонное число и допуск.
/// </summary>
/// <remarks>
/// <para>Эталон - внутренняя часть элемента: клиент получает его только после ответа,
/// а сверку выполняет сам элемент (<see cref="Evaluate"/>).</para>
/// <para>Эталон без значения (<see langword="null"/>) - заглушка: элемент валиден, но не может быть
/// засчитан как верный, пока автор его не заполнит (онтология §6.4).</para>
/// </remarks>
public sealed record NumberInputPayload
{
    /// <summary>
    /// Вопрос, который видит пользователь.
    /// </summary>
    public ElementQuestion Question { get; }

    /// <summary>
    /// Эталонное число; <see langword="null"/> - заглушка.
    /// </summary>
    public NumberValue? Value { get; }

    /// <summary>
    /// Допуск, в котором ответ считается верным.
    /// </summary>
    public Tolerance Tolerance { get; }

    /// <summary>
    /// Эталон для показа после ответа вместе с допуском, например <c>3.14 ± 0.02</c>;
    /// <see langword="null"/>, если эталонного числа нет (заглушка).
    /// </summary>
    public string? Reference => Value is { } value ? NumberText.Reference(value.Value, Tolerance) : null;

    /// <summary>
    /// Инициализирует содержимое с уже проверенными частями.
    /// </summary>
    /// <remarks>
    /// <para>Конструктор единственный и вызывается только из <see cref="Create"/>: источник правил.</para>
    /// <para>При появлении правил между VO и их несоответствию бросаем исключение.</para>
    /// </remarks>
    /// <param name="question">Вопрос.</param>
    /// <param name="value">Эталонное число; <see langword="null"/> - заглушка.</param>
    /// <param name="tolerance">Допуск.</param>
    /// <exception cref="InvalidOperationException"><paramref name="tolerance"/> не определён.</exception>
    private NumberInputPayload(
        ElementQuestion question,
        NumberValue? value,
        Tolerance tolerance)
    {
        if (!Enum.IsDefined(tolerance.Type))
            throw new InvalidOperationException(
                $"{SetsDomainErrors.Element.ToleranceTypeInvalid.Code}: Tolerance type is undefined.");

        Question = question;
        Value = value;
        Tolerance = tolerance;
    }

    /// <summary>
    /// Создаёт содержимое элемента, проверяя вопрос, эталонное число и допуск.
    /// </summary>
    /// <remarks>
    /// <para>Проверяет своё содержимое само: правила - в конструкторе,
    /// здесь они повторены доменной ошибкой для ожидаемого ввода.</para>
    /// <para>Вопрос приходит без <see langword="null"/>: его отсутствие - нарушение схемы на границе
    /// (HTTP-запрос или документ хранилища), и его проверяет граница до вызова фабрики.
    /// Отсутствие эталонного числа - не нарушение: так хранится заглушка.</para>
    /// </remarks>
    /// <param name="question">Сырой вопрос; пробелы по краям отбрасываются.</param>
    /// <param name="value">Эталонное число; <see langword="null"/> - заглушка.</param>
    /// <param name="toleranceType">Вид допуска.</param>
    /// <param name="toleranceValue">Значение допуска.</param>
    /// <returns>
    /// Содержимое элемента либо ошибка:
    /// <see cref="SetsDomainErrors.Element.QuestionTooLong"/>, <see cref="SetsDomainErrors.Element.ValueInvalid"/>,
    /// <see cref="SetsDomainErrors.Element.ToleranceTypeInvalid"/>, <see cref="SetsDomainErrors.Element.ToleranceInvalid"/>.
    /// </returns>
    public static ErrorOr<NumberInputPayload> Create(
        string question,
        decimal? value,
        ToleranceType toleranceType,
        decimal toleranceValue)
    {
        var questionResult = ElementQuestion.Create(question);
        if (questionResult.IsError)
            return questionResult.Errors;

        NumberValue? number = null;
        if (value is { } rawValue)
        {
            var numberResult = NumberValue.Create(rawValue);
            if (numberResult.IsError)
                return numberResult.Errors;

            number = numberResult.Value;
        }

        var toleranceResult = Tolerance.Create(toleranceType, toleranceValue);
        if (toleranceResult.IsError)
            return toleranceResult.Errors;

        return new NumberInputPayload(questionResult.Value, number, toleranceResult.Value);
    }

    /// <summary>
    /// Сверяет ответ с эталонным числом по допуску.
    /// </summary>
    /// <param name="candidate">Ответ, приведённый к числу.</param>
    /// <returns>
    /// Вердикт: <see cref="AnswerMatch.Exact"/> при числовом равенстве,
    /// <see cref="AnswerMatch.Accepted"/> в пределах допуска,
    /// иначе <see cref="AnswerMatch.Rejected"/> с отклонением ответа от эталона.
    /// </returns>
    public AnswerVerdict Evaluate(NumberValue candidate)
    {
        if (Value is not { } reference)
            return AnswerVerdict.Rejected(null);

        return reference.IsWithin(candidate, Tolerance) switch
        {
            AnswerMatch.Exact => AnswerVerdict.Exact(Reference!),
            AnswerMatch.Accepted => AnswerVerdict.Accepted(Reference!),
            _ => AnswerVerdict.Rejected(Reference, NumberText.Deviation(candidate.Value, reference.Value, Tolerance)),
        };
    }

    /// <summary>
    /// Сравнивает содержимое по значению: вопрос, эталонное число и допуск.
    /// </summary>
    /// <param name="other">Другое содержимое.</param>
    /// <returns>
    /// <see langword="true"/>, если содержимое совпадает,
    /// иначе <see langword="false"/>.
    /// </returns>
    public bool Equals(NumberInputPayload? other) =>
        other is not null
        && Question == other.Question
        && Nullable.Equals(Value, other.Value)
        && Tolerance == other.Tolerance;

    /// <summary>
    /// Вычисляет хеш-код по значению содержимого.
    /// </summary>
    /// <returns>Хеш-код.</returns>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Question);
        hash.Add(Value);
        hash.Add(Tolerance);

        return hash.ToHashCode();
    }
}
