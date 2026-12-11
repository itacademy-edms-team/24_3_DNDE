namespace Sets.Domain.Elements;

/// <summary>
/// Указывает, от чего отсчитывается окно допустимого отклонения числового ответа.
/// </summary>
/// <remarks>
/// <para>Вид допуска выбирает автор элемента; применяет его модуль Study при проверке ответа.</para>
/// <para>Числовые значения закреплены явно, чтобы добавление новых видов не сдвигало уже существующие.</para>
/// </remarks>
public enum ToleranceType
{
    /// <summary>Отклонение в тех же единицах, что и эталон: окно одной ширины для любой величины.</summary>
    Absolute = 1,

    /// <summary>Отклонение в процентах от эталона: окно растёт вместе с величиной.</summary>
    Percent = 2,
}

/// <summary>
/// Предоставляет контрактные имена для видов допуска.
/// </summary>
public static class ToleranceTypeNames
{
    /// <summary>
    /// Контрактное имя вида допуска <c>абсолютный</c>.
    /// </summary>
    public const string Absolute = "Absolute";

    /// <summary>
    /// Контрактное имя вида допуска <c>процентный</c>.
    /// </summary>
    public const string Percent = "Percent";

    /// <summary>
    /// Пытается разобрать контрактное имя вида допуска.
    /// </summary>
    /// <param name="value">Разбираемое имя; пробелы по краям и регистр не важны.</param>
    /// <param name="type">Вид допуска, полученный при успешном разборе.</param>
    /// <returns><see langword="true"/>, если разбор завершился успешно, иначе <see langword="false"/>.</returns>
    public static bool TryParse(string? value, out ToleranceType type)
    {
        type = default;
        var name = value?.Trim();

        if (string.Equals(name, Absolute, StringComparison.OrdinalIgnoreCase))
            type = ToleranceType.Absolute;
        else if (string.Equals(name, Percent, StringComparison.OrdinalIgnoreCase))
            type = ToleranceType.Percent;
        else
            return false;

        return true;
    }

    /// <summary>
    /// Возвращает контрактное имя вида допуска.
    /// </summary>
    /// <param name="type">Вид допуска.</param>
    /// <returns>Контрактное имя вида допуска.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Передан неизвестный вид допуска.</exception>
    public static string ToContractValue(this ToleranceType type) => type switch
    {
        ToleranceType.Absolute => Absolute,
        ToleranceType.Percent => Percent,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown tolerance type."),
    };
}
