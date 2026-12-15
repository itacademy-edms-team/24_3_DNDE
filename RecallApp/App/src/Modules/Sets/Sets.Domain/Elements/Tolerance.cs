using System.Globalization;
using ErrorOr;

namespace Sets.Domain.Elements;

/// <summary>
/// Представляет допуск элемента "ввод числа": окно, в котором числовой ответ считается верным.
/// </summary>
/// <remarks>
/// Абсолютный допуск сравнивается с самим отклонением, процентный - с долей эталона;
/// граница входит в окно. Применяет допуск эталона при сверке ответа (<see cref="NumberValue.IsWithin"/>).
/// </remarks>
public readonly record struct Tolerance
{
    /// <summary>
    /// Инициализирует допуск с уже проверенными значениями.
    /// </summary>
    /// <param name="type">Вид допуска.</param>
    /// <param name="value">Значение допуска; недопустимые значения - исключения.</param>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="type"/> не определён, значение отрицательно, не помещается в ограничения числа
    /// либо процентный допуск больше <see cref="ElementConstraints.TolerancePercentMax"/>.
    /// </exception>
    private Tolerance(ToleranceType type, decimal value)
    {
        if (!Enum.IsDefined(type))
            throw new InvalidOperationException(
                $"{SetsDomainErrors.Element.ToleranceTypeInvalid.Code}: Tolerance type is undefined.");

        value = NumberValue.Normalize(value);

        if (value < 0 || NumberValue.ExceedsLimits(value, out _, out _))
            throw new InvalidOperationException(
                $"{SetsDomainErrors.Element.ToleranceInvalid.Code}: "
                + $"Tolerance value '{value.ToString(CultureInfo.InvariantCulture)}' is invalid.");

        if (type == ToleranceType.Percent && value > ElementConstraints.TolerancePercentMax)
            throw new InvalidOperationException(
                $"{SetsDomainErrors.Element.ToleranceInvalid.Code}: "
                + $"Percent tolerance '{value.ToString(CultureInfo.InvariantCulture)}' exceeds "
                + $"{ElementConstraints.TolerancePercentMax}.");

        Type = type;
        Value = value;
    }

    /// <summary>
    /// Вид допуска.
    /// </summary>
    public ToleranceType Type { get; }

    /// <summary>
    /// Значение допуска.
    /// </summary>
    public decimal Value { get; }

    /// <summary>
    /// Создаёт допуск, проверяя вид и значение.
    /// </summary>
    /// <remarks>
    /// Возможные ошибки:
    /// <see cref="SetsDomainErrors.Element.ToleranceTypeInvalid"/>,
    /// <see cref="SetsDomainErrors.Element.ToleranceInvalid"/>.
    /// </remarks>
    /// <param name="type">Вид допуска.</param>
    /// <param name="value">Значение допуска; ноль - только точное совпадение.</param>
    /// <returns>Новый допуск или доменные ошибки.</returns>
    public static ErrorOr<Tolerance> Create(ToleranceType type, decimal value)
    {
        if (!Enum.IsDefined(type))
            return SetsDomainErrors.Element.ToleranceTypeInvalid;

        value = NumberValue.Normalize(value);

        if (value < 0 || NumberValue.ExceedsLimits(value, out _, out _))
            return SetsDomainErrors.Element.ToleranceInvalid;

        if (type == ToleranceType.Percent && value > ElementConstraints.TolerancePercentMax)
            return SetsDomainErrors.Element.ToleranceInvalid;

        return new Tolerance(type, value);
    }

    /// <summary>
    /// Вычисляет максимальное отклонение ответа, которое ещё засчитывается для данного эталона.
    /// </summary>
    /// <param name="reference">Эталонное число.</param>
    /// <returns>
    /// Ширину окна: значение абсолютного допуска либо процент от модуля эталона.
    /// У нулевого эталона с процентным допуском окно нулевой ширины - верно только точное совпадение.
    /// </returns>
    public decimal AllowedDeviationFor(decimal reference) =>
        Type == ToleranceType.Percent
            ? NumberValue.Normalize(Math.Abs(reference) * Value / 100)
            : Value;

    /// <summary>
    /// Возвращает представление допуска в виде строки.
    /// </summary>
    public override string ToString() =>
        $"{Value.ToString(CultureInfo.InvariantCulture)} {Type.ToContractValue()}";
}
