namespace Sets.Domain.Elements;

/// <summary>
/// Предоставляет числовые ограничения элемента набора.
/// </summary>
/// <remarks>
/// Единственный источник значений для EF-конфигурации, value objects и обработчиков команд (ADR 0038);
/// значения закреплены тестом-якорем.
/// </remarks>
public static class ElementConstraints
{
    /// <summary>Максимальная длина термина элемента флеш-карточка после trim.</summary>
    public const int TermMaxLength = 500;

    /// <summary>Максимальная длина определения элемента флеш-карточка после trim.</summary>
    public const int DefinitionMaxLength = 2000;

    /// <summary>Максимальная длина вопроса элемента ввода ответа после trim.</summary>
    public const int QuestionMaxLength = 999;

    /// <summary>Максимальная длина эталона элемента ввода текстового ответа после trim.</summary>
    public const int AcceptedAnswerMaxLength = 49;

    /// <summary>Минимальное число эталонов в элементе ввода текстового ответа.</summary>
    public const int MinAcceptedAnswers = 1;

    /// <summary>Максимальное число эталонов в элементе ввода текстового ответа.</summary>
    public const int MaxAcceptedAnswers = 9;

    /// <summary>Максимальное число цифр целой части эталонного числа и значения допуска.</summary>
    public const int ValueIntegerDigitsMax = 9;

    /// <summary>Максимальное число знаков дробной части эталонного числа и значения допуска.</summary>
    public const int ValueFractionDigitsMax = 4;

    /// <summary>Максимальное значение процентного допуска.</summary>
    public const int TolerancePercentMax = 100;
}

/// <summary>
/// Предоставляет ограничения постраничной выдачи элементов набора.
/// </summary>
/// <remarks>
/// Значения задают допустимый диапазон <c>pageSize</c> в запросе списка элементов (ADR 0039).
/// </remarks>
public static class ElementListConstraints
{
    /// <summary>
    /// Минимальный размер страницы.
    /// </summary>
    public const int MinPageSize = 1;

    /// <summary>
    /// Максимальный размер страницы.
    /// </summary>
    public const int MaxPageSize = 100;

    /// <summary>
    /// Размер страницы по умолчанию, если клиент его не указал.
    /// </summary>
    /// <remarks>
    /// Находится в пределах нижней и верхней границ.
    /// </remarks>
    public const int DefaultPageSize = 100;
}
