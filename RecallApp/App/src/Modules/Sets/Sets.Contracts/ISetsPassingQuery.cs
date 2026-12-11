using ErrorOr;

namespace Sets.Contracts;

/// <summary>
/// Определяет чтение контента наборов для прохождения.
/// </summary>
/// <remarks>
/// <para>Проекция не несёт эталонов: проверяемые элементы отдают только вопрос,
/// а сверку выполняет сам модуль по запросу.</para>
/// <para>Ошибки - экземпляры каталога модуля; вызывающий код ориентируется на тип ошибки,
/// а не на код.</para>
/// </remarks>
public interface ISetsPassingQuery
{
    /// <summary>
    /// Возвращает набор с элементами, пригодными для прохождения.
    /// </summary>
    /// <remarks>
    /// Заглушки (элементы с пустым обязательным содержимым) в список не попадают.
    /// Чужой и удалённый набор неотличимы.
    /// </remarks>
    /// <param name="ownerId">Идентификатор владельца набора.</param>
    /// <param name="setId">Идентификатор набора.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Набор с элементами либо <c>Set.NotFound</c>.</returns>
    Task<ErrorOr<PassingSet>> GetForPassingAsync(Guid ownerId, Guid setId, CancellationToken cancellationToken);

    /// <summary>
    /// Сверяет ответ с эталоном элемента по его текущей версии.
    /// </summary>
    /// <param name="ownerId">Идентификатор владельца набора.</param>
    /// <param name="elementId">Идентификатор элемента.</param>
    /// <param name="answer">Ответ как JSON-значение: читается по типу элемента.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>
    /// Вердикт либо ошибки <c>Element.NotFound</c> (элемента нет или он удалён),
    /// <c>Element.AnswerInvalid</c> (ответ не становится кандидатом),
    /// <c>Element.NotAnswerable</c> (у элемента нет эталона).
    /// </returns>
    Task<ErrorOr<ElementVerdict>> EvaluateAsync(
        Guid ownerId,
        Guid elementId,
        System.Text.Json.JsonElement answer,
        CancellationToken cancellationToken);
}
