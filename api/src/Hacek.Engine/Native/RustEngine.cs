namespace Hacek.Engine.Native;

/// <summary>
/// <see cref="IEngine"/> over the native Rust library (engine/, C ABI v1). Same semantics as
/// <see cref="ManagedEngine"/>, which stays the source of truth: same validation and exceptions, same update,
/// class mean, posterior mean, level, main arm and policy rules (parity tests in Hacek.Engine.Tests).
/// <para>Randomness: θ sampling runs on the library's xoshiro256** generator, seeded per pick from two draws of the
/// room's <see cref="IUniformSource"/> (Thompson and ClassBandit; the rule policy draws nothing). The native generator
/// state lives only for that one call, so the room RNG (part of the room snapshot) is the only random state: picks are
/// deterministic per room and continue identically after a snapshot restore. The draws differ from the managed
/// sampler's (which consumes a variable number of uniforms), so switching engines changes later picks, not the rules.</para>
/// <para>Any error code from the library (null/argument/panic) makes that one call run on the managed engine instead
/// (the library writes nothing on error); the first such fallback is reported through <c>onFallback</c>.</para>
/// Holds no mutable per-call state (stack buffers only), so one instance serves every room, like ManagedEngine.
/// </summary>
public sealed unsafe class RustEngine : IEngine
{
    private enum Kind { Thompson, Rule, ClassBandit }

    private readonly RustLibrary _lib;
    private readonly ManagedEngine _managed;
    private readonly Kind _kind;
    private readonly Action<string>? _onFallback;
    private int _fallbacks;

    private RustEngine(RustLibrary lib, ManagedEngine managed, Action<string>? onFallback)
    {
        _lib = lib;
        _managed = managed;
        _onFallback = onFallback;
        _kind = managed.Policy.Name switch
        {
            "thompson" => Kind.Thompson,
            "rule" => Kind.Rule,
            "classBandit" => Kind.ClassBandit,
            var other => throw new ArgumentException($"Unknown engine policy '{other}'."),
        };
    }

    /// <summary>The native engine for an Engine:Policy value, or null when the library can't be used (missing, wrong
    /// ABI version, missing symbol) or <paramref name="config"/> differs from the defaults compiled into the library.
    /// An unknown policy throws <see cref="ArgumentException"/> (like <see cref="ManagedEngine.Create"/>).</summary>
    /// <param name="libraryPath">Explicit path to libhacek_engine.so; null = by name (next to Hacek.Engine.dll first).</param>
    /// <param name="failure">Why it returned null (fixed text, no data).</param>
    public static RustEngine? TryLoad(string policy, out string? failure, string? libraryPath = null,
        EngineConfig? config = null, Action<string>? onFallback = null)
    {
        config ??= EngineConfig.Default;
        var managed = ManagedEngine.Create(policy, config);
        if (config != EngineConfig.Default)
        {
            failure = "non-default EngineConfig (the native constants are fixed)";
            return null;
        }

        var lib = RustLibrary.TryLoad(libraryPath, out failure);
        return lib is null ? null : new RustEngine(lib, managed, onFallback);
    }

    public string Name => $"native:{_managed.Policy.Name}";

    /// <summary>Number of calls that fell back to the managed engine because the library returned an error.</summary>
    public int FallbackCount => Volatile.Read(ref _fallbacks);

    public void Update(PlayerArms arms, Arm arm, Outcome outcome, double weight)
    {
        ClassMath.EnsureShape(arms);
        var i = Index(arm);
        if (!(weight >= 0) || !double.IsFinite(weight))
            throw new ArgumentOutOfRangeException(nameof(weight), "Weight must be finite and ≥ 0.");
        if (EngineConstants.Value(outcome) is null)
            return;

        var touched = stackalloc byte[EngineConstants.ArmCount];
        Touched(arms, touched);
        int rc;
        fixed (double* a = arms.Alpha, b = arms.Beta)
            rc = _lib.Update(a, b, touched, i, (int)outcome, weight);

        if (rc == 1)
            arms.Events[i]++;
        else if (rc != 0)
        {
            Fallback("hacek_update", rc);
            _managed.Update(arms, arm, outcome, weight);
        }
    }

    public ClassStats Class(IReadOnlyCollection<PlayerArms> players)
    {
        ArgumentNullException.ThrowIfNull(players);
        var n = players.Count;
        var alpha = new double[n * EngineConstants.ArmCount];
        var beta = new double[n * EngineConstants.ArmCount];
        var touched = new byte[n * EngineConstants.ArmCount];
        var k = 0;
        foreach (var p in players)
        {
            ClassMath.EnsureShape(p);
            for (var i = 0; i < EngineConstants.ArmCount; i++, k++)
            {
                alpha[k] = p.Alpha[i];
                beta[k] = p.Beta[i];
                touched[k] = p.Events[i] > 0 ? (byte)1 : (byte)0;
            }
        }

        var mean = new double[EngineConstants.ArmCount];
        int rc;
        fixed (double* a = alpha, b = beta, m = mean)
        fixed (byte* t = touched)
            rc = _lib.ClassMean(n == 0 ? null : a, n == 0 ? null : b, n == 0 ? null : t, n, m);

        if (rc != RustLibrary.Ok)
        {
            Fallback("hacek_class_mean", rc);
            return _managed.Class(players);
        }
        return new ClassStats(mean, ClassMath.Pool(players, _managed.Config), n);
    }

    public Arm Pick(PlayerArms arms, ClassStats cls, IUniformSource rng)
    {
        ClassMath.EnsureShape(arms);
        ArgumentNullException.ThrowIfNull(cls);
        ArgumentNullException.ThrowIfNull(rng);

        var lastLen = Math.Min(arms.LastPicks.Count, RustLibrary.MaxLast);
        var last = stackalloc int[Math.Max(lastLen, 1)];
        var offset = arms.LastPicks.Count - lastLen;
        for (var k = 0; k < lastLen; k++)
        {
            var v = (int)arms.LastPicks[offset + k];
            if (v < 0 || v >= EngineConstants.ArmCount)
                return _managed.Pick(arms, cls, rng); // corrupt snapshot: the managed rules define what happens
            last[k] = v;
        }

        var m = stackalloc double[EngineConstants.ArmCount];
        ClassMeans(cls, m);
        var touched = stackalloc byte[EngineConstants.ArmCount];
        int rc;
        string fn;

        if (_kind == Kind.Rule)
        {
            Touched(arms, touched);
            fn = "hacek_rule_pick";
            fixed (double* a = arms.Alpha, b = arms.Beta)
                rc = _lib.RulePick(a, b, touched, m, last, lastLen);
        }
        else
        {
            var source = arms;
            if (_kind == Kind.ClassBandit)
            {
                source = cls.Pooled;
                ClassMath.EnsureShape(source);
                new Span<byte>(touched, EngineConstants.ArmCount).Fill(1); // no per-player warm-up
            }
            else
            {
                Touched(arms, touched);
            }

            var seed = SeedFrom(rng);
            var state = stackalloc ulong[4];
            var theta = stackalloc double[EngineConstants.ArmCount];
            fn = "hacek_seed";
            rc = _lib.Seed(seed, state);
            if (rc == RustLibrary.Ok)
            {
                fn = "hacek_sample";
                fixed (double* a = source.Alpha, b = source.Beta)
                    rc = _lib.Sample(a, b, m, RustLibrary.PolicyThompson, state, theta);
            }
            if (rc == RustLibrary.Ok)
            {
                fn = "hacek_pick";
                rc = _lib.Pick(touched, theta, last, lastLen, RustLibrary.PolicyThompson);
            }
        }

        if (rc < 0 || rc >= EngineConstants.ArmCount)
        {
            Fallback(fn, rc);
            return _managed.Pick(arms, cls, rng);
        }

        var arm = (Arm)rc;
        arms.LastPicks.Add(arm);
        var excess = arms.LastPicks.Count - EngineConstants.MaxSameArmInRow;
        if (excess > 0)
            arms.LastPicks.RemoveRange(0, excess);
        return arm;
    }

    public double PosteriorMean(PlayerArms arms, Arm arm, ClassStats cls)
    {
        ClassMath.EnsureShape(arms);
        var i = Index(arm);
        var m = stackalloc double[EngineConstants.ArmCount];
        ClassMeans(cls, m);
        var output = stackalloc double[EngineConstants.ArmCount];
        int rc;
        fixed (double* a = arms.Alpha, b = arms.Beta)
            rc = _lib.PosteriorMean(a, b, m, output);
        if (rc != RustLibrary.Ok)
        {
            Fallback("hacek_posterior_mean", rc);
            return _managed.PosteriorMean(arms, arm, cls);
        }
        return output[i];
    }

    public int Level(PlayerArms arms, ClassStats cls)
    {
        ClassMath.EnsureShape(arms);
        var m = stackalloc double[EngineConstants.ArmCount];
        ClassMeans(cls, m);
        int rc;
        fixed (double* a = arms.Alpha, b = arms.Beta)
            rc = _lib.Level(a, b, m);
        if (rc is < 1 or > 3)
        {
            Fallback("hacek_level", rc);
            return _managed.Level(arms, cls);
        }
        return rc;
    }

    public Arm? MainArm(PlayerArms arms, ClassStats cls)
    {
        ClassMath.EnsureShape(arms);
        var m = stackalloc double[EngineConstants.ArmCount];
        ClassMeans(cls, m);
        int rc, best = -1;
        fixed (double* a = arms.Alpha, b = arms.Beta)
        fixed (int* e = arms.Events)
            rc = _lib.MainArm(a, b, m, e, &best);
        if (rc != RustLibrary.Ok || best >= EngineConstants.ArmCount)
        {
            Fallback("hacek_main_arm", rc);
            return _managed.MainArm(arms, cls);
        }
        return best < 0 ? null : (Arm)best;
    }

    // ---- low-level calls for the parity tests (given θ, no engine bookkeeping) ----

    /// <summary>hacek_pick with a given θ (Thompson rules: warm-up, then argmax among allowed arms).</summary>
    internal int PickWithTheta(IReadOnlyList<bool> touched, ReadOnlySpan<double> theta, IReadOnlyList<Arm> lastPicks)
    {
        var t = stackalloc byte[EngineConstants.ArmCount];
        for (var i = 0; i < EngineConstants.ArmCount; i++)
            t[i] = touched[i] ? (byte)1 : (byte)0;
        var last = stackalloc int[Math.Max(lastPicks.Count, 1)];
        for (var k = 0; k < lastPicks.Count; k++)
            last[k] = (int)lastPicks[k];
        fixed (double* th = theta)
            return _lib.Pick(t, th, last, lastPicks.Count, RustLibrary.PolicyThompson);
    }

    /// <summary>hacek_sample (Thompson) with an explicit seed; θ for all arms with the class blend.</summary>
    internal int SampleTheta(PlayerArms arms, ClassStats cls, ulong seed, Span<double> theta)
    {
        var state = stackalloc ulong[4];
        var rc = _lib.Seed(seed, state);
        if (rc != RustLibrary.Ok)
            return rc;
        var m = stackalloc double[EngineConstants.ArmCount];
        ClassMeans(cls, m);
        fixed (double* a = arms.Alpha, b = arms.Beta, th = theta)
            return _lib.Sample(a, b, m, RustLibrary.PolicyThompson, state, th);
    }

    /// <summary>The 64-bit native seed for one pick: two uniforms from the room RNG (53 bits each), mixed.</summary>
    internal static ulong SeedFrom(IUniformSource rng)
    {
        var hi = Bits(rng.NextDouble());
        var lo = Bits(rng.NextDouble());
        return unchecked(hi * 0x9E3779B97F4A7C15UL) ^ lo;

        static ulong Bits(double u) => u is >= 0 and < 1 ? (ulong)(u * 9007199254740992.0) : 0;
    }

    private static void Touched(PlayerArms arms, byte* touched)
    {
        for (var i = 0; i < EngineConstants.ArmCount; i++)
            touched[i] = arms.Events[i] > 0 ? (byte)1 : (byte)0;
    }

    /// <summary>m per arm exactly as the managed blend reads it (clamped, 0.5 when missing/NaN), so the library always
    /// applies the class prior, like <see cref="ClassMath.Effective"/>.</summary>
    private static void ClassMeans(ClassStats? cls, double* m)
    {
        for (var i = 0; i < EngineConstants.ArmCount; i++)
            m[i] = ClassMath.Mean(cls, i);
    }

    private void Fallback(string function, int code)
    {
        if (Interlocked.Increment(ref _fallbacks) == 1)
            _onFallback?.Invoke($"{function} returned {code}; this call and later failing calls use the managed engine");
    }

    private static int Index(Arm arm)
    {
        var i = (int)arm;
        return i >= 0 && i < EngineConstants.ArmCount
            ? i
            : throw new ArgumentOutOfRangeException(nameof(arm), "Unknown arm.");
    }
}
