// Owner: engine. P/Invoke to libhacek_engine (build step 8).

using Hacek.Engine;

namespace Hacek.Api.Infrastructure.Engine;

public static class NativeEngine
{
    /// <summary>The native engine for the policy, or null when the library is not available. Step 8 implements
    /// it; until then the managed engine is always used.</summary>
    public static IEngine? TryLoad(string policy) => null;
}
