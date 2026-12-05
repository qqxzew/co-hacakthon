// Owner: engine.

using Hacek.Api.Infrastructure.Config;
using Hacek.Engine;

namespace Hacek.Api.Infrastructure.Engine;

/// <summary>Engine:Native and the native library loads → native engine (step 8); else the managed engine for
/// Engine:Policy. Logs which one was chosen (name only). Registered as the IEngine singleton.
/// An unknown Engine:Policy fails at startup (ArgumentException): a misconfigured engine must be visible.</summary>
public static class EngineSelector
{
    public const string DefaultPolicy = "thompson";

    public static IEngine Select(EngineOptions options, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        var policy = string.IsNullOrWhiteSpace(options.Policy) ? DefaultPolicy : options.Policy.Trim();

        if (options.Native)
        {
            IEngine? native = null;
            try
            {
                native = NativeEngine.TryLoad(policy);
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
}
