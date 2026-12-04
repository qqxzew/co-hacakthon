namespace Hacek.Api.Infrastructure.Time;

/// <summary>The server is the lesson clock. Inject this instead of calling DateTimeOffset.UtcNow
/// so tests can swap in a fake clock.</summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
