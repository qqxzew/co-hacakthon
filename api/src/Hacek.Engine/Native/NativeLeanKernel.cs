using Hacek.Engine.Lean;

namespace Hacek.Engine.Native;

/// <summary>LEAN math through <c>libhacek_engine</c> (hacek_lean_*). Any error code runs that call on the managed
/// kernel instead (same arithmetic), so a native problem never reaches the game.</summary>
public sealed unsafe class NativeLeanKernel : ILeanKernel
{
    private readonly RustLibrary _lib;
    private readonly Action<string>? _onFallback;
    private int _fallbacks;

    private NativeLeanKernel(RustLibrary lib, Action<string>? onFallback)
    {
        _lib = lib;
        _onFallback = onFallback;
    }

    /// <summary>The native kernel, or null when the library is missing or has no LEAN exports.</summary>
    public static NativeLeanKernel? TryLoad(string? libraryPath, out string? failure, Action<string>? onFallback = null)
    {
        var lib = RustLibrary.TryLoad(libraryPath, out failure);
        if (lib is null)
            return null;
        if (!lib.HasLean)
        {
            failure = "library has no LEAN exports";
            return null;
        }
        return new NativeLeanKernel(lib, onFallback);
    }

    public string Name => "native";

    public int FallbackCount => Volatile.Read(ref _fallbacks);

    public bool Update(PlayerArms arms, LeanPrior prior, int arm, int level, Outcome outcome, double weight)
    {
        var flat = prior.ToFlat();
        int rc;
        fixed (double* mu = arms.LeanMu, var = arms.LeanVar, p = flat)
            rc = _lib.LeanUpdate(mu, var, p, arm, level, (uint)arms.Worlds, (int)outcome, weight);
        if (rc >= 0)
            return rc == 1;
        Fallback("hacek_lean_update", rc);
        return ManagedLeanKernel.Instance.Update(arms, prior, arm, level, outcome, weight);
    }

    public void Means(PlayerArms arms, LeanPrior prior, Span<double> output)
    {
        var flat = prior.ToFlat();
        int rc;
        fixed (double* mu = arms.LeanMu, var = arms.LeanVar, p = flat, o = output)
            rc = _lib.LeanMeans(mu, var, p, (uint)arms.Worlds, o);
        if (rc >= 0)
            return;
        Fallback("hacek_lean_means", rc);
        ManagedLeanKernel.Instance.Means(arms, prior, output);
    }

    public int Pick(PlayerArms arms, LeanPrior prior)
    {
        var flat = prior.ToFlat();
        var touched = stackalloc byte[EngineConstants.ArmCount];
        for (var a = 0; a < EngineConstants.ArmCount; a++)
            touched[a] = (byte)(arms.Events[a] > 0 ? 1 : 0);
        var n = Math.Min(arms.LastPicks.Count, RustLibrary.MaxLast);
        var last = stackalloc int[Math.Max(1, n)];
        for (var i = 0; i < n; i++)
            last[i] = (int)arms.LastPicks[arms.LastPicks.Count - n + i];
        int rc;
        fixed (double* mu = arms.LeanMu, var = arms.LeanVar, p = flat)
            rc = _lib.LeanPick(mu, var, p, (uint)arms.Worlds, touched, last, n);
        if (rc is >= 0 and < EngineConstants.ArmCount)
            return rc;
        Fallback("hacek_lean_pick", rc);
        return ManagedLeanKernel.Instance.Pick(arms, prior);
    }

    public int LevelFor(PlayerArms arms, LeanPrior prior, int arm)
    {
        var flat = prior.ToFlat();
        int rc;
        fixed (double* mu = arms.LeanMu, var = arms.LeanVar, p = flat)
            rc = _lib.LeanLevel(mu, var, p, arm, (uint)arms.Worlds);
        if (rc is >= 1 and <= LeanPrior.LevelCount)
            return rc;
        Fallback("hacek_lean_level", rc);
        return ManagedLeanKernel.Instance.LevelFor(arms, prior, arm);
    }

    private void Fallback(string fn, int rc)
    {
        Interlocked.Increment(ref _fallbacks);
        _onFallback?.Invoke($"{fn} returned {rc}");
    }
}
