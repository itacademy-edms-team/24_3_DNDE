using Common.Domain;
using ErrorOr;

namespace Sets.Domain.Elements;

/// <summary>
/// Представляет элемент набора типа "флеш-карточка": термин, определение и изображения на сторонах карточки.
/// </summary>
/// <remarks>
/// <para>Проверка карточки - самооценка пользователя: сервер ответ не сверяет.</para>
/// </remarks>
public sealed class FlashcardElement : Element
{
    /// <summary>
    /// Возвращает содержимое карточки.
    /// </summary>
    public FlashcardPayload Payload { get; private set; }

    /// <inheritdoc />
    /// <remarks>Карточка - заглушка, пока пусты термин или определение.</remarks>
    public override bool IsStub =>
        Payload.Term.Value.Length == 0 || Payload.Definition.Value.Length == 0;

    /// <summary>
    /// Инициализирует карточку с уже восстановленными из БД значениями.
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
    /// <param name="payload">Содержимое карточки.</param>
    /// <exception cref="ArgumentNullException"><paramref name="payload"/> равен <see langword="null"/>.</exception>
    private FlashcardElement(
        ElementId id,
        SetId setId,
        Position position,
        FlashcardPayload? payload)
        : base(id, setId, position)
    {
        ArgumentNullException.ThrowIfNull(payload);
        
        Payload = payload;
    }

    /// <summary>
    /// Создаёт карточку на указанной позиции.
    /// </summary>
    /// <remarks>
    /// <para>Попадание позиции в диапазон набора и её уникальность обеспечивает вызывающий код,
    /// вычисляющий порядок.</para>
    /// <para>Значения уже проверены своими value objects. Появление правил между VO - ErrorOr</para>
    /// </remarks>
    /// <param name="setId">Идентификатор набора.</param>
    /// <param name="position">Позиция в наборе.</param>
    /// <param name="payload">Содержимое карточки; создаётся через <see cref="FlashcardPayload.Create"/>.</param>
    /// <param name="utcNow">Момент создания в UTC. Задаётся вызывающим кодом.</param>
    /// <returns>Новая карточка.</returns>
    public static ErrorOr<FlashcardElement> Create(
        SetId setId,
        Position position,
        FlashcardPayload payload,
        DateTimeOffset utcNow)
    {
        var element = new FlashcardElement(ElementId.New(), setId, position, payload);
        element.Audit = AuditMetadata.Create(utcNow);

        // После конструктора можно зарегистрировать необходимые доменные события.

        return element;
    }

    /// <summary>
    /// Заменяет содержимое карточки целиком.
    /// </summary>
    /// <remarks>
    /// <para>Если содержимое совпадает с текущим, карточка не меняется
    /// и <see cref="AuditMetadata.UpdatedAt"/> не обновляется.</para>
    /// <para>Клиент, прочитавший устаревшую версию, получает ошибку вместо тихой перезаписи чужого изменения.</para>
    /// </remarks>
    /// <param name="payload">Новое содержимое.</param>
    /// <param name="knownUpdatedAtUtc">Момент последнего изменения в UTC, прочитанный клиентом;
    /// <see langword="null"/> - проверка версии не нужна.</param>
    /// <param name="utcNow">Момент изменения карточки в UTC. Задаётся вызывающим кодом.</param>
    /// <returns>
    /// <see cref="ErrorOr.Updated"/>, если содержимое принято (в том числе когда оно не изменилось),
    /// иначе <see cref="SetsDomainErrors.Element.StaleVersion"/>.
    /// </returns>
    public ErrorOr<Updated> ReplaceContent(
        FlashcardPayload payload,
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
