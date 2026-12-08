using ErrorOr;

namespace Sets.Domain.Elements;

/// <summary>
/// Представляет содержимое элемента "ввод текстового ответа": вопрос, эталоны и правило сверки.
/// </summary>
/// <remarks>
/// <para>Эталон - внутренняя часть элемента: клиент получает его только после ответа,
/// а сверку выполняет сервер (модуль Study).</para>
/// <para>Пустые значения - заглушка: элемент валиден, но не может быть засчитан как верный,
/// пока автор его не заполнит (онтология §6.4).</para>
/// <para>Содержимое сравнивается по значениям, а не по ссылке на список эталонов.</para>
/// </remarks>
public sealed record TextInputPayload : ElementPayload
{
    /// <summary>
    /// Создаёт содержимое из уже проверенных частей.
    /// </summary>
    /// <param name="question">Вопрос.</param>
    /// <param name="acceptedAnswers">Эталоны.</param>
    /// <param name="matchingRule">Правило сверки.</param>
    private TextInputPayload(
        TextInputQuestion question,
        IReadOnlyList<AcceptedAnswer> acceptedAnswers,
        TextInputMatchingRule matchingRule = TextInputMatchingRule.IgnoreCase)
    {
        Question = question;
        // Копируем, чтобы содержимое не менялось после создания
        AcceptedAnswers = acceptedAnswers.ToArray();
        MatchingRule = matchingRule;
    }

    /// <inheritdoc/>
    public override ElementType Type => ElementType.TextInput;

    /// <summary>
    /// Вопрос, который видит пользователь.
    /// </summary>
    public TextInputQuestion Question { get; }

    /// <summary>
    /// Эталоны ответа.
    /// </summary>
    public IReadOnlyList<AcceptedAnswer> AcceptedAnswers { get; }

    /// <summary>
    /// Правило сверки ответа с эталоном.
    /// </summary>
    public TextInputMatchingRule MatchingRule { get; }

    /// <summary>
    /// Создаёт содержимое элемента, проверяя вопрос, эталоны и правило сверки.
    /// </summary>
    /// <param name="question">Сырой вопрос; проходит нормализацию.</param>
    /// <param name="acceptedAnswers">Сырые эталоны; проходит нормализацию.</param>
    /// <param name="matchingRule">Правило сверки; по умолчанию <see cref="TextInputMatchingRule.IgnoreCase"/>.</param>
    /// <returns>
    /// Содержимое элемента либо ошибка:
    /// <see cref="ElementErrors.MatchingRuleInvalid"/>, <see cref="ElementErrors.QuestionTooLong"/>,
    /// <see cref="ElementErrors.AnswerCountInvalid"/>, <see cref="ElementErrors.AnswerTooLong"/>.
    /// </returns>
    public static ErrorOr<TextInputPayload> Create(
        string? question,
        IEnumerable<string?>? acceptedAnswers,
        TextInputMatchingRule matchingRule = TextInputMatchingRule.IgnoreCase)
    {
        if (!Enum.IsDefined(matchingRule))
            return ElementErrors.MatchingRuleInvalid;

        var questionResult = TextInputQuestion.Create(question);
        if (questionResult.IsError)
            return questionResult.Errors;

        var answers = new List<AcceptedAnswer>();
        foreach (var raw in acceptedAnswers ?? Enumerable.Empty<string?>())
        {
            var answerResult = AcceptedAnswer.Create(raw);
            if (answerResult.IsError)
                return answerResult.Errors;

            answers.Add(answerResult.Value);
        }

        if (answers.Count is < ElementConstraints.MinAcceptedAnswers or > ElementConstraints.MaxAcceptedAnswers)
            return ElementErrors.AnswerCountInvalid(answers.Count);

        return new TextInputPayload(questionResult.Value, answers, matchingRule);
    }

    /// <summary>
    /// Сравнивает содержимое по значению: вопрос, правило сверки и эталоны по порядку.
    /// </summary>
    /// <param name="other">Другое содержимое.</param>
    /// <returns>
    /// <see langword="true"/>, если содержимое совпадает,
    /// иначе <see langword="false"/>.
    /// </returns>
    public bool Equals(TextInputPayload? other) =>
        other is not null
        && Question == other.Question
        && MatchingRule == other.MatchingRule
        && AcceptedAnswers.SequenceEqual(other.AcceptedAnswers);

    /// <summary>
    /// Вычисляет хеш-код по значению содержимого.
    /// </summary>
    /// <returns>Хеш-код.</returns>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Question);
        hash.Add(MatchingRule);
        foreach (var answer in AcceptedAnswers)
            hash.Add(answer);

        return hash.ToHashCode();
    }
}
