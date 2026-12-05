// Owner: engine. P/Invoke to libhacek_engine (engine/, C ABI v1) via Hacek.Engine.Native.RustEngine.

using Hacek.Engine;
using Hacek.Engine.Native;

namespace Hacek.Api.Infrastructure.Engine;

public static class NativeEngine
{
    /// <summary>The native engine for the policy, or null when libhacek_engine.so is not available (not next to
    /// Hacek.Engine.dll / on the OS search path, wrong ABI version, missing symbol), so the managed engine is used.
    /// An unknown policy throws ArgumentException (fail fast, like the managed engine). Logs carry fixed text only.</summary>
    /// <param name="libraryPath">Explicit library path (tests); null = probe by name, as in the API image.</param>
    public static IEngine? TryLoad(string policy, ILogger? logger = null, string? libraryPath = null)
    {
        var engine = RustEngine.TryLoad(policy, out var failure, libraryPath, EngineConfig.Default,
            onFallback: reason => logger?.LogWarning("Engine: native call failed ({Reason})", reason));
        if (engine is null)
            logger?.LogInformation("Engine: native library not used ({Reason})", failure);
        return engine;
    }
}
