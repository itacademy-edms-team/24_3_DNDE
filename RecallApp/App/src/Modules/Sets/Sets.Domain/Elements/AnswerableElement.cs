using ErrorOr;

namespace Sets.Domain.Elements;

/// <summary>
/// Предоставляет базовый класс для элемента с эталоном: ответ на него сверяет сервер.
/// </summary>
/// <remarks>
/// <para>Правило сверки живёт рядом с данными - в payload элемента. Элемент пересылает ему кандидата:
/// ответ, приведённый к типу эталона (<see cref="AcceptedAnswer"/> или <see cref="NumberValue"/>).</para>
/// <para>Общего параметра сверки нет: для каждого типа элемента кандидат свой, поэтому метод объявлен
/// в наследниках. Новый проверяемый тип - наследник этого класса со своим <c>Evaluate(кандидат)</c>.</para>
/// <para>Флеш-карточка эталона не имеет (вердикт ставит сам пользователь) и в эту ветку не входит.</para>
/// </remarks>
public abstract class AnswerableElement : Element
{
    /// <summary>
    /// Эталон для показа после ответа; <see langword="null"/> - показать нечего (заглушка).
    /// </summary>
    public abstract string? Reference { get; }
    
    /// <summary>
    /// Инициализирует элемент с уже восстановленными из БД значениями.
    /// </summary>
    /// <param name="id">Идентификатор элемента.</param>
    /// <param name="setId">Идентификатор набора.</param>
    /// <param name="position">Позиция в наборе.</param>
    private protected AnswerableElement(ElementId id, SetId setId, Position position)
        : base(id, setId, position)
    {
    }
}
