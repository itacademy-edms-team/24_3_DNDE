using ErrorOr;

namespace Sets.Domain;

/// <summary>
/// Представляет идентификатор набора.
/// </summary>
/// <remarks>
/// <para>Пустой идентификатор недопустим: конструктор бросает исключение,
/// фабрика <see cref="Create"/> возвращает доменную ошибку.</para>
/// <para>Как у любой структуры, <see langword="default"/> даёт пустое значение -
/// там, где значение приходит извне, используется <see cref="Create"/>.</para>
/// </remarks>
public readonly record struct SetId
{
    /// <summary>
    /// Значение идентификатора.
    /// </summary>
    public Guid Value { get; }

    /// <summary>
    /// Признак пустого идентификатора.
    /// </summary>
    public bool IsEmpty => Value == Guid.Empty;

    /// <summary>
    /// Инициализирует идентификатор непустым значением.
    /// </summary>
    /// <param name="value">Значение идентификатора.</param>
    /// <exception cref="InvalidOperationException"><paramref name="value"/> пуст.</exception>
    private SetId(Guid value)
    {
        if (value == Guid.Empty)
            throw new InvalidOperationException($"{SetsDomainErrors.Set.IdInvalid.Code}: SetId must not be empty.");

        Value = value;
    }

    /// <summary>
    /// Создаёт идентификатор по значению.
    /// </summary>
    /// <remarks>
    /// Возможные ошибки: <see cref="SetsDomainErrors.Set.IdInvalid"/>.
    /// </remarks>
    /// <param name="value">Значение идентификатора.</param>
    /// <returns>Идентификатор или доменные ошибки.</returns>
    public static ErrorOr<SetId> Create(Guid value) =>
        value == Guid.Empty ? SetsDomainErrors.Set.IdInvalid : new SetId(value);

    /// <summary>
    /// Создаёт новый идентификатор.
    /// </summary>
    /// <returns>Идентификатор со сгенерированным значением.</returns>
    public static SetId New() => new(Guid.NewGuid());

    /// <summary>
    /// Возвращает пустой идентификатор.
    /// </summary>
    /// <remarks>
    /// Для тестов: значение, которое в рабочем коде появляется только от <see langword="default"/>.
    /// </remarks>
    public static SetId Empty => default;

    /// <summary>
    /// Возвращает значение идентификатора в виде строки.
    /// </summary>
    /// <returns>Значение в формате <see cref="Guid"/>.</returns>
    public override string ToString() => Value.ToString();
}
