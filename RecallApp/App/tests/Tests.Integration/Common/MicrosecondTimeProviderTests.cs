using Common.Infrastructure.Time;

namespace Tests.Integration.Common;

public sealed class MicrosecondTimeProviderTests
{
    private static readonly DateTimeOffset MomentWithRemainder =
        new DateTimeOffset(2026, 12, 9, 10, 11, 12, TimeSpan.Zero).AddTicks(1234567);

    [Fact]
    public void GetUtcNow_TruncatesTicksToMicroseconds()
    {
        var provider = new MicrosecondTimeProvider(new FixedTimeProvider(MomentWithRemainder));

        var now = provider.GetUtcNow();

        Assert.Equal(MomentWithRemainder.AddTicks(-7), now);
        Assert.Equal(0, now.Ticks % TimeSpan.TicksPerMicrosecond);
        Assert.Equal(TimeSpan.Zero, now.Offset);
    }

    [Fact]
    public void GetUtcNow_OnExactMicrosecond_ReturnsSameValue()
    {
        var exact = MomentWithRemainder.AddTicks(-7);
        var provider = new MicrosecondTimeProvider(new FixedTimeProvider(exact));

        Assert.Equal(exact, provider.GetUtcNow());
    }

    [Fact]
    public void GetLocalNow_IsTruncatedToo()
    {
        var inner = new FixedTimeProvider(MomentWithRemainder);
        var provider = new MicrosecondTimeProvider(inner);

        var localNow = provider.GetLocalNow();

        Assert.Equal(TimeZoneInfo.ConvertTime(MomentWithRemainder.AddTicks(-7), inner.LocalTimeZone), localNow);
        Assert.Equal(0, localNow.Ticks % TimeSpan.TicksPerMicrosecond);
    }

    [Fact]
    public void TimeZoneAndTimestamp_AreDelegatedToInner()
    {
        var inner = new FixedTimeProvider(MomentWithRemainder);
        var provider = new MicrosecondTimeProvider(inner);

        Assert.Same(inner.LocalTimeZone, provider.LocalTimeZone);
        Assert.Equal(inner.TimestampFrequency, provider.TimestampFrequency);
        Assert.Equal(inner.GetTimestamp(), provider.GetTimestamp());
    }

    [Fact]
    public async Task CreateTimer_CallbackFiresThroughInner()
    {
        var provider = new MicrosecondTimeProvider(new FixedTimeProvider(MomentWithRemainder));
        using var fired = new ManualResetEventSlim();

        using ITimer timer = provider.CreateTimer(_ => fired.Set(), null, TimeSpan.FromMilliseconds(1), TimeSpan.FromMilliseconds(1));

        var completed = await Task.Run(() => fired.Wait(TimeSpan.FromSeconds(5)));
        Assert.True(completed);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;

        public override long GetTimestamp() => 123456789;
    }
}
