namespace Common.Infrastructure.Time;

/// <summary>
/// Предоставляет источник времени с точностью до микросекунд.
/// </summary>
/// <param name="inner">Оборачиваемый источник времени.</param>
/// <remarks>
/// <para>PostgreSQL хранит время с точностью до микросекунд и отбрасывает лишние тики при записи.
/// Стандартный источник отдаёт момент с точностью до 100 наносекунд, поэтому ответ API
/// и повторное чтение из БД расходились бы в последней цифре.</para>
/// <para>Обёртка усекает момент до микросекунд в одном месте - там, где время запрашивается.
/// Таймеры, часовой пояс и высокоточный счётчик делегируются обёрнутому источнику.</para>
/// </remarks>
public sealed class MicrosecondTimeProvider(TimeProvider inner) : TimeProvider
{
    /// <inheritdoc />
    public override TimeZoneInfo LocalTimeZone => inner.LocalTimeZone;

    /// <inheritdoc />
    public override long TimestampFrequency => inner.TimestampFrequency;

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() => TruncateToMicrosecond(inner.GetUtcNow());

    // GetLocalNow() не виртуальный: базовый класс считает его из GetUtcNow() и LocalTimeZone.

    /// <inheritdoc />
    public override long GetTimestamp() => inner.GetTimestamp();

    /// <inheritdoc />
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
        inner.CreateTimer(callback, state, dueTime, period);

    private static DateTimeOffset TruncateToMicrosecond(DateTimeOffset value) =>
        new(value.Ticks - value.Ticks % TimeSpan.TicksPerMicrosecond, value.Offset);
}
