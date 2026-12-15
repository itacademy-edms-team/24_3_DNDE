using Common.Domain;
using Common.Domain.DomainEvents;
using ErrorOr;

namespace Sets.Domain.Elements;

/// <summary>
/// Предоставляет базовый класс для элемента набора - единицы учебного контента.
/// Поля и способ проверки определяются типом элемента.
/// </summary>
/// <remarks>
/// <para>Элемент - агрегат: он всегда принадлежит одному набору,
/// но существует отдельно от него - по идентификатору набора, без загрузки самого набора.</para>
/// <para>Позиция - строковый ранг, уникальный среди активных элементов набора:
/// перестановка меняет только перемещаемый элемент, остальные остаются на месте.</para>
/// <para>Чужие элементы неотличимы от несуществующих:
/// операции с ними завершаются ошибкой <see cref="SetsDomainErrors.Element.NotFound"/>.</para>
/// <para>Жизненный цикл: активен -> помечен на удаление -> удалён физически.
/// Пока элемент помечен, но ещё не удалён, он недоступен для чтения и правки.</para>
/// <para><see cref="AuditMetadata.UpdatedAt"/> обновляется при изменении содержимого за исключением смены позиции:
/// перестановка считается изменением набора, и метка двигается у набора, а не у элемента.</para>
/// <para>Замена содержимого идемпотентна по значению: совпавшее содержимое не меняет элемент
/// и метку, а клиент с устаревшей версией получает ошибку вместо тихой перезаписи чужого изменения.</para>
/// <para>Новый тип элемента - новый наследник: своё содержимое (value object в столбце jsonb)
/// и своя фабрика; содержимое проверяют сами value objects, а позицию для нового элемента
/// вычисляет и гарантирует вызывающий код.</para>
/// </remarks>
public abstract class Element : HasDomainEventsBase, ISoftDeletable
{
    /// <summary>Идентификатор элемента.</summary>
    public ElementId Id { get; private set; }

    /// <summary>Идентификатор набора, которому принадлежит элемент.</summary>
    public SetId SetId { get; private set; }

    /// <summary>
    /// Возвращает позицию элемента в наборе.
    /// </summary>
    /// <remarks>
    /// Меняется только через <see cref="MoveTo"/> по соседям, вычисленным правилом порядка:
    /// остальные элементы набора при этом не затрагиваются.
    /// Значение ранга - строка, поэтому БД-запросы сравнивают и сортируют столбец напрямую.
    /// </remarks>
    public Position Position { get; private set; }

    /// <summary>
    /// Является ли элемент заглушкой: обязательное содержимое его типа пусто.
    /// </summary>
    /// <remarks>
    /// Заглушка валидна по схеме и хранится на сервере, но в прохождение не попадает,
    /// пока автор её не заполнит (онтология §6.4). Что считать пустым, определяет тип элемента.
    /// </remarks>
    public abstract bool IsStub { get; }

    /// <summary>
    /// Возвращает временные метки элемента.
    /// </summary>
    /// <remarks>
    /// При чтении из БД значение присваивает Entity Framework Core после конструктора.
    /// </remarks>
    public AuditMetadata Audit { get; private protected set; } = null!;

    /// <summary>
    /// Инициализирует элемент с уже проверенными значениями.
    /// </summary>
    /// <remarks>
    /// Конструктор единственный: его вызывает Entity Framework Core при чтении из БД
    /// и фабрика <c>Create</c> наследника из пайплайна обработки запроса (HTTP → MediatR),
    /// поэтому невозможные значения проверяются здесь исключением, а не доменной ошибкой.
    /// Служебные метки конструктор не принимает: Entity Framework Core не привязывает
    /// owned-типы к параметрам конструктора и присваивает <see cref="Audit"/> после вызова.
    /// </remarks>
    /// <param name="id">Идентификатор элемента.</param>
    /// <param name="setId">Идентификатор набора.</param>
    /// <param name="position">Позиция в наборе.</param>
    private protected Element(ElementId id, SetId setId, Position position)
    {
        Id = id;
        SetId = setId;
        Position = position;
    }

    /// <summary>
    /// Обновляет момент последнего изменения элемента.
    /// </summary>
    /// <param name="utcNow">Текущий момент в UTC. Задаётся вызывающим кодом.</param>
    protected void MarkUpdated(DateTimeOffset utcNow) => Audit = Audit.MarkUpdated(utcNow);

    /// <summary>
    /// Проверяет, что элемент не менялся с момента, известного клиенту.
    /// </summary>
    /// <remarks>
    /// <para>Возможные ошибки: <see cref="SetsDomainErrors.Element.StaleVersion"/>.</para>
    /// <para>Доменная проверка сравнивает только метки: она не видит параллельных изменений
    /// с той же меткой, эту часть закрывает токен конкурентности EF.</para>
    /// </remarks>
    /// <param name="knownUpdatedAtUtc">Момент последнего изменения в UTC, прочитанный клиентом;
    /// <see langword="null"/> - клиент версию не передал, проверка не нужна.</param>
    /// <returns><see cref="Result.Success"/> или доменные ошибки.</returns>
    protected ErrorOr<Success> EnsureUnchangedSince(DateTimeOffset? knownUpdatedAtUtc) =>
        knownUpdatedAtUtc < Audit.UpdatedAt
            ? SetsDomainErrors.Element.StaleVersion
            : Result.Success;

    /// <summary>
    /// Помечает элемент как удалённый.
    /// </summary>
    /// <remarks>
    /// <para>Возможные ошибки: <see cref="SetsDomainErrors.Element.StaleVersion"/>.</para>
    /// <para>Пометка идемпотентна: нельзя изменить состояние уже установленной пометки.</para>
    /// <para>При первой пометке <see cref="AuditMetadata.UpdatedAt"/> становится равным моменту удаления.</para>
    /// <para>Физически строку удаляет фоновая чистка по истечении срока хранения.</para>
    /// </remarks>
    /// <param name="utcNow">Текущий момент в UTC (смещение +00:00), который станет меткой. Задаётся вызывающим кодом.</param>
    /// <param name="knownUpdatedAtUtc">См. <see cref="EnsureUnchangedSince(DateTimeOffset?)"/>.</param>
    /// <returns><see cref="Result.Success"/> или доменные ошибки.</returns>
    public ErrorOr<Success> MarkDeleted(DateTimeOffset utcNow, DateTimeOffset? knownUpdatedAtUtc = null)
    {
        var version = EnsureUnchangedSince(knownUpdatedAtUtc);
        if (version.IsError)
            return version.Errors;

        if (Audit.IsDeleted)
            return Result.Success;

        Audit = Audit.MarkDeleted(utcNow);
        return Result.Success;
    }

    /// <summary>
    /// Задаёт новую позицию элемента.
    /// </summary>
    /// <remarks>
    /// Обновляет только позицию: остальные элементы набора и <see cref="AuditMetadata.UpdatedAt"/> не меняются,
    /// потому что перестановка считается изменением набора, а не элемента.
    /// </remarks>
    /// <param name="position">Новая позиция между соседями, вычисленная правилом порядка.</param>
    public void MoveTo(Position position) => Position = position;
}
