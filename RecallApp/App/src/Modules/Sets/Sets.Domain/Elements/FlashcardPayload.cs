using ErrorOr;

namespace Sets.Domain.Elements;

/// <summary>
/// Представляет содержимое флеш-карточки: термин, определение и необязательные изображения на сторонах.
/// </summary>
/// <remarks>
/// <para>Изображения - ссылки на файлы модуля Media: идентификаторы без внешнего ключа (ADR 0036).
/// Владение и готовность файла проверяет модуль Media.</para>
/// <para>Пустые термин и определение допустимы - заглушка, пока автор её не заполнит.</para>
/// <para>Проверяет своё содержимое само: правила - в конструкторе,
/// <see cref="Create"/> повторяет их доменной ошибкой для ожидаемого ввода.
/// Восстановление из БД идёт тем же <see cref="Create"/>.</para>
/// </remarks>
public sealed record FlashcardPayload
{
    /// <summary>
    /// Термин (лицевая сторона).
    /// </summary>
    public CardTerm Term { get; }

    /// <summary>
    /// Определение (оборотная сторона).
    /// </summary>
    public CardDefinition Definition { get; }

    /// <summary>
    /// Идентификатор изображения лицевой стороны; <see langword="null"/> - без изображения.
    /// </summary>
    public Guid? FrontImageId { get; }

    /// <summary>
    /// Идентификатор изображения оборотной стороны; <see langword="null"/> - без изображения.
    /// </summary>
    public Guid? BackImageId { get; }

    /// <summary>
    /// Инициализирует содержимое карточки с уже проверенными частями.
    /// </summary>
    /// <remarks>
    /// <para>Конструктор единственный и вызывается только из <see cref="Create"/>: источник правил.</para>
    /// <para>При появлении правил между VO и их несоответствию бросаем исключение.</para>
    /// </remarks>
    /// <param name="term">Термин.</param>
    /// <param name="definition">Определение.</param>
    /// <param name="frontImageId">Идентификатор изображения лицевой стороны; конструктор допускает любое значение.</param>
    /// <param name="backImageId">Идентификатор изображения оборотной стороны; конструктор допускает любое значение.</param>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="frontImageId"/> или <paramref name="backImageId"/> равен <see cref="Guid.Empty"/>:
    /// отсутствие изображения выражается <see langword="null"/>.
    /// </exception>
    private FlashcardPayload(
        CardTerm term,
        CardDefinition definition,
        Guid? frontImageId,
        Guid? backImageId)
    {
        if (frontImageId == Guid.Empty || backImageId == Guid.Empty)
            throw new InvalidOperationException(
                $"{SetsDomainErrors.Element.ImageInvalid.Code}: Image id must not be empty; null means no image.");

        Term = term;
        Definition = definition;
        FrontImageId = frontImageId;
        BackImageId = backImageId;
    }

    /// <summary>
    /// Создаёт содержимое флеш-карточки, проверяя термин, определение и изображения.
    /// </summary>
    /// <param name="term">Сырой термин; пробелы по краям отбрасываются; пустая строка - заглушка.</param>
    /// <param name="definition">Сырое определение; пробелы по краям отбрасываются; пустая строка - заглушка.</param>
    /// <param name="frontImageId">Идентификатор изображения лицевой стороны или <see langword="null"/>.</param>
    /// <param name="backImageId">Идентификатор изображения оборотной стороны или <see langword="null"/>.</param>
    /// <returns>
    /// Содержимое карточки либо ошибка:
    /// <see cref="SetsDomainErrors.Element.TermTooLong"/>, <see cref="SetsDomainErrors.Element.DefinitionTooLong"/>,
    /// <see cref="SetsDomainErrors.Element.ImageInvalid"/>.
    /// </returns>
    public static ErrorOr<FlashcardPayload> Create(
        string term,
        string definition,
        Guid? frontImageId = null,
        Guid? backImageId = null)
    {
        var termResult = CardTerm.Create(term);
        if (termResult.IsError)
            return termResult.Errors;

        var definitionResult = CardDefinition.Create(definition);
        if (definitionResult.IsError)
            return definitionResult.Errors;

        if (frontImageId == Guid.Empty || backImageId == Guid.Empty)
            return SetsDomainErrors.Element.ImageInvalid;

        return new FlashcardPayload(termResult.Value, definitionResult.Value, frontImageId, backImageId);
    }

    /// <summary>
    /// Сравнивает содержимое по значению: термин, определение и изображения сторон.
    /// </summary>
    /// <param name="other">Другое содержимое.</param>
    /// <returns>
    /// <see langword="true"/>, если содержимое совпадает,
    /// иначе <see langword="false"/>.
    /// </returns>
    public bool Equals(FlashcardPayload? other) =>
        other is not null
        && Term == other.Term
        && Definition == other.Definition
        && FrontImageId == other.FrontImageId
        && BackImageId == other.BackImageId;

    /// <summary>
    /// Возвращает вычисленный хеш-код по значению содержимого.
    /// </summary>
    public override int GetHashCode() => HashCode.Combine(Term, Definition, FrontImageId, BackImageId);
}
