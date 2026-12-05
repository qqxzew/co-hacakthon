// Owner: engine.

using Hacek.Api.Infrastructure.Config;
using Hacek.Engine;
using Hacek.Engine.Lean;
using Hacek.Engine.Native;

namespace Hacek.Api.Infrastructure.Engine;

/// <summary>Engine:Native and the native library loads → native engine (<see cref="NativeEngine"/>, same rules as the
/// managed one); else the managed engine for Engine:Policy. Logs once which one was chosen (name only, e.g.
/// "native:rule"). Registered as the IEngine singleton, so Select runs once per process.
/// An unknown Engine:Policy fails at startup (ArgumentException): a misconfigured engine must be visible.</summary>
public static class EngineSelector
{
    public const string DefaultPolicy = "lean";

    /// <param name="nativeLibraryPath">Explicit path to libhacek_engine.so (tests); null = probe by name.</param>
    /// <param name="leanPriors">Prior source for the lean policy (null = expert seed in memory).</param>
    public static IEngine Select(EngineOptions options, ILogger logger, string? nativeLibraryPath = null,
        ILeanPriorSource? leanPriors = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        var policy = string.IsNullOrWhiteSpace(options.Policy) ? DefaultPolicy : options.Policy.Trim();
        if (policy.Equals("lean", StringComparison.OrdinalIgnoreCase))
            return SelectLean(options, logger, nativeLibraryPath, leanPriors);

        if (options.Native)
        {
            IEngine? native = null;
            try
            {
                native = NativeEngine.TryLoad(policy, logger, nativeLibraryPath);
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException
                                           or TypeLoadException or InvalidOperationException)
            {
                logger.LogWarning("Engine: native library failed to load ({ErrorType})", ex.GetType().Name);
            }

            if (native is not null)
            {
                logger.LogInformation("Engine: {Engine}", native.Name);
                return native;
            }
        }

        var managed = ManagedEngine.Create(policy);
        logger.LogInformation("Engine: {Engine}", managed.Name);
        return managed;
    }

    /// <summary>LEAN on top of the rule engine (native or managed, as configured); the LEAN math is native when the
    /// library has the hacek_lean_* exports.</summary>
    private static IEngine SelectLean(EngineOptions options, ILogger logger, string? nativeLibraryPath, ILeanPriorSource? priors)
    {
        var inner = Select(new EngineOptions { Policy = "rule", Native = options.Native }, logger, nativeLibraryPath);
        ILeanKernel kernel = ManagedLeanKernel.Instance;
        if (options.Native)
        {
            kernel = (ILeanKernel?)NativeLeanKernel.TryLoad(nativeLibraryPath, out var failure,
                         reason => logger.LogWarning("Engine: native LEAN call failed ({Reason})", reason))
                     ?? ManagedLeanKernel.Instance;
            if (kernel is ManagedLeanKernel)
                logger.LogInformation("Engine: native LEAN not used ({Reason})", failure);
        }
        var engine = new LeanEngine(inner, priors ?? new InMemoryLeanPriorSource(), kernel, options.LeanMinLessons);
        logger.LogInformation("Engine: {Engine} (LEAN decides from {MinLessons} past lessons)", engine.Name, options.LeanMinLessons);
        return engine;
    }
}
