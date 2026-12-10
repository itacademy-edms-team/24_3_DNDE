using Common.Domain;
using Common.Domain.DomainEvents;
using ErrorOr;

namespace Sets.Domain.Sets;

/// <summary>
/// Представляет принадлежащий пользователю набор из элементов, помогающих запомнить материал.
/// </summary>
/// <remarks>
/// <para>Набор - агрегат. Элементы набора - отдельные агрегаты со своими командами:
/// набор отвечает за владельца, название, описание и учёт изменений состава.</para>
/// <para>Чужие наборы неотличимы от несуществующих:
/// операции с ними завершаются ошибкой <see cref="SetsDomainErrors.Set.NotFound"/>.</para>
/// <para>Жизненный цикл: активен -> помечен на удаление -> удалён физически.
/// Пока набор помечен, но ещё не удалён, он недоступен для чтения и правки.</para>
/// <para><see cref="AuditMetadata.UpdatedAt"/> обновляется при правке полей набора
/// и при любом изменении состава его элементов (создание, правка, удаление, перестановка):
/// команды элементов помечают набор через <see cref="MarkUpdated"/>.</para>
/// </remarks>
public sealed class Set : HasDomainEventsBase, ISoftDeletable
{
    /// <summary>
    /// Возвращает идентификатор набора.
    /// </summary>
    public SetId Id { get; private set; }

    /// <summary>
    /// Возвращает идентификатор доменного пользователя, которому принадлежит набор.
    /// </summary>
    public Guid OwnerId { get; private set; }

    /// <summary>
    /// Возвращает название набора.
    /// </summary>
    public SetTitle Title { get; private set; }

    /// <summary>
    /// Возвращает описание набора.
    /// </summary>
    /// <remarks>
    /// <see cref="SetDescription"/> хранит пустую строку, если описание не задано.
    /// </remarks>
    public SetDescription Description { get; private set; }

    /// <summary>
    /// Возвращает служебные временные метки набора.
    /// </summary>
    /// <remarks>
    /// При восстановлении из БД значение присваивает хранилище после конструктора.
    /// </remarks>
    public AuditMetadata Audit { get; private set; } = null!;

    /// <summary>
    /// Инициализирует набор с уже восстановленными из БД значениями.
    /// </summary>
    /// <remarks>
    /// <para>Конструктор единственный: используется в Infrastructure и в стандартном пайплайне.</para>
    /// <para>Каждый value object проверяет своё содержимое сам,
    /// поэтому отсутствие значения - исключение.
    /// При появлении правил между VO и их несоответствию бросаем исключение.</para>
    /// <para>Служебные метки конструктор не принимает: хранилище присваивает <see cref="Audit"/> после вызова.</para>
    /// </remarks>
    /// <param name="id">Идентификатор набора.</param>
    /// <param name="ownerId">Идентификатор владельца набора.</param>
    /// <param name="title">Название набора.</param>
    /// <param name="description">Описание набора.</param>
    /// <exception cref="InvalidOperationException"><paramref name="ownerId"/> пуст.</exception>
    private Set(SetId id, Guid ownerId, SetTitle title, SetDescription description)
    {
        if (ownerId == Guid.Empty)
            throw new InvalidOperationException(
                $"{SetsDomainErrors.Set.UserUnresolved.Code}: OwnerId must not be empty.");

        Id = id;
        OwnerId = ownerId;
        Title = title;
        Description = description;
    }
    
    /// <summary>
    /// Создаёт новый набор с указанными полями.
    /// </summary>
    /// <remarks>
    /// <para>Значения уже проверены своими value objects. Появление правил между VO - ErrorOr.</para>
    /// <para>Владелец задаётся идентификатором без value object,
    /// поэтому отсутствие владелька - доменная ошибка, а не исключение.</para>
    /// </remarks>
    /// <param name="ownerId">Идентификатор владельца набора.</param>
    /// <param name="title">Название набора.</param>
    /// <param name="description">Описание набора.</param>
    /// <param name="utcNow">Момент создания набора в UTC. Задаётся вызывающим кодом.</param>
    /// <returns>
    /// Новый набор в состоянии «активен» либо ошибка:
    /// <see cref="SetsDomainErrors.Set.UserUnresolved"/>.
    /// </returns>
    public static ErrorOr<Set> Create(Guid ownerId, SetTitle title, SetDescription description, DateTimeOffset utcNow)
    {
        if (ownerId == Guid.Empty)
            return SetsDomainErrors.Set.UserUnresolved;

        var set = new Set(SetId.New(), ownerId, title, description);
        set.Audit = AuditMetadata.Create(utcNow);

        // После конструктора можно зарегистрировать необходимые доменные события: set.RegisterDomainEvent(new SetCreated(set.Id, ownerId));

        return set;
    }

    /// <summary>
    /// Заменяет название и описание набора целиком.
    /// </summary>
    /// <remarks>
    /// <para>Если значения совпадают с текущими,
    /// набор не меняется и <see cref="AuditMetadata.UpdatedAt"/> не обновляется.</para>
    /// <para>У набора нет токена конкурентности: проверка идёт только по метке клиента.
    /// Элементы меняют набор только через <see cref="MarkUpdated"/> под блокировкой строки набора,
    /// поэтому параллельная правка элементов не мешает правке названия.</para>
    /// </remarks>
    /// <param name="newTitle">Название набора.</param>
    /// <param name="newDescription">Описание набора; отсутствие описания выражается пустым значением.</param>
    /// <param name="knownUpdatedAtUtc">Момент последнего изменения в UTC, прочитанный клиентом;
    /// <see langword="null"/>, если проверка версии не нужна.</param>
    /// <param name="utcNow">Текущий момент в UTC. Задаётся вызывающим кодом
    /// и применяется, только если значения полей изменились.</param>
    /// <returns>
    /// <see cref="ErrorOr.Updated"/>, если поля приведены к переданным значениям
    /// (в том числе когда они уже совпадали), иначе <see cref="SetsDomainErrors.Set.StaleVersion"/>.
    /// </returns>
    public ErrorOr<Updated> Replace(
        SetTitle newTitle,
        SetDescription newDescription,
        DateTimeOffset? knownUpdatedAtUtc,
        DateTimeOffset utcNow)
    {
        if (knownUpdatedAtUtc < Audit.UpdatedAt)
            return SetsDomainErrors.Set.StaleVersion;

        if (newTitle.Equals(Title) && newDescription.Equals(Description))
            return Result.Updated;

        Title = newTitle;
        Description = newDescription;
        Audit = Audit.MarkUpdated(utcNow);
        return Result.Updated;
    }

    /// <summary>
    /// Отмечает изменение состава набора, обновляя момент его последнего изменения.
    /// </summary>
    /// <remarks>
    /// Вызывается командами элементов в той же транзакции, что и изменение элемента.
    /// </remarks>
    /// <param name="utcNow">Текущий момент в UTC. Задаётся вызывающим кодом.</param>
    public void MarkUpdated(DateTimeOffset utcNow) => Audit = Audit.MarkUpdated(utcNow);

    /// <summary>
    /// Помечает набор как удалённый.
    /// </summary>
    /// <remarks>
    /// Пометка идемпотентна: нельзя изменить состояние уже установленной пометки.
    /// При первой пометке <see cref="AuditMetadata.UpdatedAt"/> становится равным моменту удаления.
    /// Физически строку удаляет фоновая чистка по истечении срока хранения.
    /// </remarks>
    /// <param name="utcNow">Текущий момент в UTC, который станет меткой. Задаётся вызывающим кодом.</param>
    /// <param name="knownUpdatedAtUtc">Момент последнего изменения, прочитанный клиентом;
    /// <see langword="null"/>, если проверка версии не нужна.</param>
    /// <returns>
    /// <see cref="Result.Success"/>
    /// либо <see cref="SetsDomainErrors.Set.StaleVersion"/>.
    /// </returns>
    public ErrorOr<Success> MarkDeleted(DateTimeOffset utcNow, DateTimeOffset? knownUpdatedAtUtc = null)
    {
        if (knownUpdatedAtUtc < Audit.UpdatedAt)
            return SetsDomainErrors.Set.StaleVersion;

        if (Audit.IsDeleted)
            return Result.Success;

        Audit = Audit.MarkDeleted(utcNow);
        return Result.Success;
    }

    /// <summary>
    /// Проверяет, что в набор можно добавить ещё один элемент.
    /// </summary>
    /// <param name="activeElementCount">Число активных элементов набора,
    /// посчитанное в той же транзакции, что и добавление нового элемента.</param>
    /// <returns>
    /// <see cref="Result.Success"/>, если можно,
    /// иначе <see cref="SetsDomainErrors.Set.ElementLimitReached"/>.
    /// </returns>
    public ErrorOr<Success> EnsureCanAddElement(int activeElementCount) =>
        activeElementCount >= SetConstraints.MaxElements
            ? SetsDomainErrors.Set.ElementLimitReached(SetConstraints.MaxElements)
            : Result.Success;
}
