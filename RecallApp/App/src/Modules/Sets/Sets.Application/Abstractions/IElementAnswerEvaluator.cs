using System.Text.Json;
using ErrorOr;
using Sets.Domain.Elements;

namespace Sets.Application.Abstractions;

/// <summary>
/// Определяет сверку сырого ответа с эталоном элемента.
/// </summary>
/// <remarks>
/// <para>Порт: ответ приходит транспортным значением, а с эталоном сравнивается доменный VO,
/// поэтому чтение ответа по типу элемента - реализация в Infrastructure.</para>
/// <para>Один путь сверки для прохождения (модуль Study) и предпросмотра владельца.</para>
/// </remarks>
public interface IElementAnswerEvaluator
{
    /// <summary>
    /// Сверяет ответ с эталоном элемента.
    /// </summary>
    /// <param name="element">Элемент своего типа.</param>
    /// <param name="answer">Ответ как JSON-значение; отсутствие значения - пустой ответ.</param>
    /// <returns>
    /// Вердикт либо ошибки <see cref="Domain.SetsDomainErrors.Element.AnswerInvalid"/>,
    /// если ответ не становится кандидатом,
    /// <see cref="Domain.SetsDomainErrors.Element.NotAnswerable"/>,
    /// если у элемента нет эталона.
    /// </returns>
    ErrorOr<AnswerVerdict> Evaluate(Element element, JsonElement answer);
}
