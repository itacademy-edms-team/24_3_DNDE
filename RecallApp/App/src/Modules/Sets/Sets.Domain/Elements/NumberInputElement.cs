using Common.Domain;
using ErrorOr;

namespace Sets.Domain.Elements;

/// <summary>
/// Представляет элемент набора типа "ввод числа": вопрос, эталонное число и допуск.
/// </summary>
/// <remarks>
/// <para>Проверку ответа выполняет сам элемент (<see cref="Evaluate"/>): эталон клиенту не передаётся.</para>
/// </remarks>
public sealed class NumberInputElement : AnswerableElement
{
    /// <summary>
    /// Возвращает содержимое элемента.
    /// </summary>
    public NumberInputPayload Payload { get; private set; }

    /// <inheritdoc />
    /// <remarks>Элемент - заглушка, пока пуст вопрос или нет эталонного числа.</remarks>
    public override bool IsStub =>
        Payload.Question.Value.Length == 0 || Payload.Value is null;

    /// <inheritdoc />
    public override string? Reference => Payload.Reference;

    /// <summary>
    /// Сверяет ответ с эталонным числом по допуску.
    /// </summary>
    /// <param name="candidate">Ответ, приведённый к числу.</param>
    /// <returns>Вердикт об ответе.</returns>
    public AnswerVerdict Evaluate(NumberValue candidate) => Payload.Evaluate(candidate);

    /// <summary>
    /// Инициализирует элемент с уже восстановленными из БД значениями.
    /// </summary>
    /// <remarks>
    /// <para>Конструктор единственный: используется в Infrastructure и в стандартном пайплайне.</para>
    /// <para>Каждый value object проверяет своё содержимое сам,
    /// поэтому отсутствие значения - исключение.
    /// При появлении правил между VO и их несоответствию бросаем исключение.</para>
    /// </remarks>
    /// <param name="id">Идентификатор элемента.</param>
    /// <param name="setId">Идентификатор набора.</param>
    /// <param name="position">Позиция в наборе.</param>
    /// <param name="payload">Содержимое элемента.</param>
    /// <exception cref="ArgumentNullException"><paramref name="payload"/> равен <see langword="null"/>.</exception>
    private NumberInputElement(
        ElementId id,
        SetId setId,
        Position position,
        NumberInputPayload? payload)
        : base(id, setId, position)
    {
        ArgumentNullException.ThrowIfNull(payload);

        Payload = payload;
    }

    /// <summary>
    /// Создаёт элемент на указанной позиции.
    /// </summary>
    /// <remarks>
    /// <para>Попадание позиции в диапазон набора и её уникальность обеспечивает вызывающий код,
    /// вычисляющий порядок.</para>
    /// <para>Значения уже проверены своими value objects. Появление правил между VO - ErrorOr</para>
    /// </remarks>
    /// <param name="setId">Идентификатор набора.</param>
    /// <param name="position">Позиция в наборе.</param>
    /// <param name="payload">Содержимое элемента; создаётся через <see cref="NumberInputPayload.Create"/>.</param>
    /// <param name="utcNow">Момент создания в UTC. Задаётся вызывающим кодом.</param>
    /// <returns>Новый элемент.</returns>
    public static ErrorOr<NumberInputElement> Create(
        SetId setId,
        Position position,
        NumberInputPayload payload,
        DateTimeOffset utcNow)
    {
        var element = new NumberInputElement(ElementId.New(), setId, position, payload);
        element.Audit = AuditMetadata.Create(utcNow);

        return element;
    }

    /// <summary>
    /// Заменяет содержимое элемента целиком.
    /// </summary>
    /// <remarks>
    /// <para>Если содержимое совпадает с текущим, элемент не меняется
    /// и <see cref="AuditMetadata.UpdatedAt"/> не обновляется.</para>
    /// <para>Клиент, прочитавший устаревшую версию, получает ошибку вместо тихой перезаписи чужого изменения.</para>
    /// </remarks>
    /// <param name="payload">Новое содержимое.</param>
    /// <param name="knownUpdatedAtUtc">Момент последнего изменения в UTC, прочитанный клиентом;
    /// <see langword="null"/> - проверка версии не нужна.</param>
    /// <param name="utcNow">Момент изменения элемента в UTC. Задаётся вызывающим кодом.</param>
    /// <returns>
    /// <see cref="ErrorOr.Updated"/>, если содержимое принято (в том числе когда оно не изменилось),
    /// иначе <see cref="SetsDomainErrors.Element.StaleVersion"/>.
    /// </returns>
    public ErrorOr<Updated> ReplaceContent(
        NumberInputPayload payload,
        DateTimeOffset? knownUpdatedAtUtc,
        DateTimeOffset utcNow)
    {
        var version = EnsureUnchangedSince(knownUpdatedAtUtc);
        if (version.IsError)
            return version.Errors;

        if (payload == Payload)
            return Result.Updated;

        Payload = payload;
        MarkUpdated(utcNow);
        return Result.Updated;
    }
}
