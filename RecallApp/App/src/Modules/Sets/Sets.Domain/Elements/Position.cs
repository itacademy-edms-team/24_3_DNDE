using ErrorOr;

namespace Sets.Domain.Elements;

/// <summary>
/// Представляет позицию элемента в наборе.
/// </summary>
/// <remarks>
/// <para>Позиция - строковый ранг: между любыми двумя значениями можно получить третье,
/// не меняя соседей.</para>
/// <para>Сравнение порядковое (ordinal), поэтому строки в базе сортируются побайтово -
/// столбец объявлен с <c>COLLATE "C"</c>.</para>
/// </remarks>
public readonly record struct Position : IComparable<Position>
{
    /// <summary>
    /// Возвращает значение позиции (ранг).
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Инициализирует позицию с уже проверенным значением ранга.
    /// </summary>
    /// <remarks>
    /// <para>Конструктор единственный и вызывается только из <see cref="Create"/>: источник правил.</para>
    /// <para>При появлении правил между VO и их несоответствию бросаем исключение.</para>
    /// </remarks>
    /// <param name="value">Значение ранга; конструктор допускает любое, включая <see langword="null"/>.</param>
    /// <exception cref="InvalidOperationException"><paramref name="value"/> пусто.</exception>
    private Position(string? value)
    {
        if (string.IsNullOrEmpty(value))
            throw new InvalidOperationException(
                $"{SetsDomainErrors.Element.PositionRequired.Code}: Position must not be empty.");

        Value = value;
    }

    /// <summary>
    /// Создаёт позицию из значения ранга.
    /// </summary>
    /// <param name="value">Ранг из генератора или из хранилища; <see cref="string.Empty"/> - ошибка.</param>
    /// <returns>Позиция либо ошибка <see cref="SetsDomainErrors.Element.PositionRequired"/>.</returns>
    public static ErrorOr<Position> Create(string value) =>
        string.IsNullOrEmpty(value)
            ? SetsDomainErrors.Element.PositionRequired
            : new Position(value);

    /// <summary>
    /// Сравнивает позиции по порядковому значению строки.
    /// </summary>
    /// <param name="other">Позиция для сравнения.</param>
    /// <returns>
    /// Отрицательное число: эта позиция меньше позиции для сравнения;
    /// ноль: эта позиция равна позиции для сравнения;
    /// положительное число: эта позиция больше позиции для сравнения.
    /// </returns>
    public int CompareTo(Position other) => string.CompareOrdinal(Value, other.Value);

    /// <summary>
    /// Возвращает значение позиции в виде строки.
    /// </summary>
    public override string ToString() => Value;
}
