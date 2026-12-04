using Hacek.Api.Infrastructure.Time;

namespace Hacek.Api.Tests.Infrastructure;

/// <summary>Manually advanced clock. Starts at the fixture lesson start (contracts/fixtures/README.md).</summary>
public sealed class FakeClock(DateTimeOffset? start = null) : IClock
{
    public DateTimeOffset UtcNow { get; private set; } = start ?? new DateTimeOffset(2026, 12, 5, 9, 5, 0, TimeSpan.Zero);

    public void Advance(TimeSpan by) => UtcNow += by;

    public void Set(DateTimeOffset now) => UtcNow = now;
}
