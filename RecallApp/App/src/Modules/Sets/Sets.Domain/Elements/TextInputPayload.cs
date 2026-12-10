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
/// </remarks>
public sealed record TextInputPayload
{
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
    /// Инициализирует содержимое с уже проверенными частями.
    /// </summary>
    /// <remarks>
    /// <para>Конструктор единственный и вызывается только из <see cref="Create"/>: источник правил.</para>
    /// <para>При появлении правил между VO и их несоответствию бросаем исключение.</para>
    /// </remarks>
    /// <param name="question">Вопрос.</param>
    /// <param name="acceptedAnswers">Эталоны; конструктор допускает любое значение, включая <see langword="null"/>.</param>
    /// <param name="matchingRule">Правило сверки.</param>
    /// <exception cref="ArgumentNullException"><paramref name="acceptedAnswers"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="matchingRule"/> не определён
    /// или число эталонов вне диапазона
    /// <see cref="ElementConstraints.MinAcceptedAnswers"/>..<see cref="ElementConstraints.MaxAcceptedAnswers"/>.
    /// </exception>
    private TextInputPayload(
        TextInputQuestion question,
        IReadOnlyList<AcceptedAnswer>? acceptedAnswers,
        TextInputMatchingRule matchingRule = TextInputMatchingRule.IgnoreCase)
    {
        ArgumentNullException.ThrowIfNull(acceptedAnswers);

        if (!Enum.IsDefined(matchingRule))
            throw new InvalidOperationException(
                $"{SetsDomainErrors.Element.MatchingRuleInvalid.Code}: Matching rule is undefined.");

        if (acceptedAnswers.Count is < ElementConstraints.MinAcceptedAnswers
                                  or > ElementConstraints.MaxAcceptedAnswers)
            throw new InvalidOperationException(
                $"{SetsDomainErrors.Element.AnswerCountInvalid(acceptedAnswers.Count).Code}: "
                + $"Accepted answers count {acceptedAnswers.Count} is outside "
                + $"{ElementConstraints.MinAcceptedAnswers}..{ElementConstraints.MaxAcceptedAnswers}.");

        Question = question;
        // Копируем, чтобы содержимое не менялось после создания
        AcceptedAnswers = acceptedAnswers.ToArray();
        MatchingRule = matchingRule;
    }
    
    /// <summary>
    /// Создаёт содержимое элемента, проверяя вопрос, эталоны и правило сверки.
    /// </summary>
    /// <remarks>
    /// <para>Проверяет своё содержимое само: правила - в конструкторе,
    /// здесь они повторены доменной ошибкой для ожидаемого ввода.</para>
    /// <para>Значения приходят без <see langword="null"/>: отсутствие значения - нарушение схемы на границе
    /// (HTTP-запрос или документ хранилища), и его проверяет граница до вызова фабрики.</para>
    /// </remarks>
    /// <param name="question">Сырой вопрос; пробелы по краям отбрасываются.</param>
    /// <param name="acceptedAnswers">Сырые эталоны; пробелы по краям отбрасываются.</param>
    /// <param name="matchingRule">Правило сверки; по умолчанию <see cref="TextInputMatchingRule.IgnoreCase"/>.</param>
    /// <returns>
    /// Содержимое элемента либо ошибка:
    /// <see cref="SetsDomainErrors.Element.MatchingRuleInvalid"/>, <see cref="SetsDomainErrors.Element.QuestionTooLong"/>,
    /// <see cref="SetsDomainErrors.Element.AnswerCountInvalid"/>, <see cref="SetsDomainErrors.Element.AnswerTooLong"/>.
    /// </returns>
    public static ErrorOr<TextInputPayload> Create(
        string question,
        IReadOnlyList<string> acceptedAnswers,
        TextInputMatchingRule matchingRule = TextInputMatchingRule.IgnoreCase)
    {
        if (!Enum.IsDefined(matchingRule))
            return SetsDomainErrors.Element.MatchingRuleInvalid;

        var questionResult = TextInputQuestion.Create(question);
        if (questionResult.IsError)
            return questionResult.Errors;

        var answers = new List<AcceptedAnswer>();
        foreach (var raw in acceptedAnswers)
        {
            var answerResult = AcceptedAnswer.Create(raw);
            if (answerResult.IsError)
                return answerResult.Errors;

            answers.Add(answerResult.Value);
        }

        if (answers.Count is < ElementConstraints.MinAcceptedAnswers or > ElementConstraints.MaxAcceptedAnswers)
            return SetsDomainErrors.Element.AnswerCountInvalid(answers.Count);

        return new TextInputPayload(questionResult.Value, answers, matchingRule);    }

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
