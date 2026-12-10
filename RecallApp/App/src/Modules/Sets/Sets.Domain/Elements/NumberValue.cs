using System.Globalization;
using ErrorOr;

namespace Sets.Domain.Elements;

/// <summary>
/// Представляет эталонное число элемента "ввод числа".
/// </summary>
/// <remarks>
/// <para>Целые значения хранятся тем же типом, что и дробные: отдельного целого типа нет.</para>
/// <para>Хвостовые нули дробной части отбрасываются при создании: <c>4.00000</c> даёт <c>4</c>.</para>
/// <para>Проверяет своё содержимое само: правила - в конструкторе,
/// <see cref="Create"/> повторяет их доменной ошибкой для ожидаемого ввода.
/// Восстановление из БД идёт тем же <see cref="Create"/>.</para>
/// </remarks>
public readonly record struct NumberValue
{
    /// <summary>
    /// Делитель, отбрасывающий хвостовые нули дробной части без экспоненциальной записи.
    /// </summary>
    private const decimal ScaleNormalizer = 1.000_000_000_000_000_000_000_000_000_000_000m;

    /// <summary>
    /// Инициализирует число с уже проверенным значением.
    /// </summary>
    /// <remarks>
    /// <para>Конструктор единственный и вызывается только из <see cref="Create"/>: источник правил.</para>
    /// <para>При появлении правил между VO и их несоответствию бросаем исключение.</para>
    /// </remarks>
    /// <param name="value">Значение; конструктор допускает любое.</param>
    /// <exception cref="InvalidOperationException">
    /// После нормализации в числе больше <see cref="ElementConstraints.ValueIntegerDigitsMax"/> цифр
    /// целой части либо <see cref="ElementConstraints.ValueFractionDigitsMax"/> знаков дробной части.
    /// </exception>
    private NumberValue(decimal value)
    {
        value = Normalize(value);

        if (ExceedsLimits(value, out var integerDigits, out var fractionDigits))
            throw new InvalidOperationException(
                $"{SetsDomainErrors.Element.ValueInvalid(integerDigits, fractionDigits).Code}: "
                + $"Number '{value.ToString(CultureInfo.InvariantCulture)}' exceeds digit limits.");

        Value = value;
    }

    /// <summary>
    /// Значение эталона.
    /// </summary>
    public decimal Value { get; }

    /// <summary>
    /// Создаёт эталон из числа, нормализуя его.
    /// </summary>
    /// <param name="value">Число; знак любой, ноль допустим.</param>
    /// <returns>Новый эталон или ошибка <see cref="SetsDomainErrors.Element.ValueInvalid"/>.</returns>
    public static ErrorOr<NumberValue> Create(decimal value)
    {
        value = Normalize(value);

        if (ExceedsLimits(value, out var integerDigits, out var fractionDigits))
            return SetsDomainErrors.Element.ValueInvalid(integerDigits, fractionDigits);

        return new NumberValue(value);
    }

    /// <summary>
    /// Отбрасывает хвостовые нули дробной части.
    /// </summary>
    /// <param name="value">Исходное число.</param>
    /// <returns>Число с минимальным числом знаков после запятой.</returns>
    internal static decimal Normalize(decimal value) => value / ScaleNormalizer;

    /// <summary>
    /// Проверяет число на выход за пределы числа цифр целой и дробной частей.
    /// </summary>
    /// <param name="value">Нормализованное число.</param>
    /// <param name="integerDigits">Число цифр целой части.</param>
    /// <param name="fractionDigits">Число знаков дробной части.</param>
    /// <returns><see langword="true"/>, если число не помещается в ограничения.</returns>
    /// <remarks>Числа считаются по строке: <see cref="decimal"/> не пишет экспоненту.</remarks>
    internal static bool ExceedsLimits(decimal value, out int integerDigits, out int fractionDigits)
    {
        var text = Math.Abs(value).ToString(CultureInfo.InvariantCulture);
        var dot = text.IndexOf('.');

        fractionDigits = dot < 0 ? 0 : text.Length - dot - 1;

        var integerPart = dot < 0 ? text : text[..dot];
        integerDigits = integerPart.TrimStart('0').Length;
        if (integerDigits == 0)
            integerDigits = 1;

        return integerDigits > ElementConstraints.ValueIntegerDigitsMax
            || fractionDigits > ElementConstraints.ValueFractionDigitsMax;
    }

    /// <summary>
    /// Возвращает представление числа в виде строки.
    /// </summary>
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
