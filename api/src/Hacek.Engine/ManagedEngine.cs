using Hacek.Engine.Policies;

namespace Hacek.Engine;

/// <summary>Pure C# engine: spec mirror of the Rust crate and the fallback when the native library
/// doesn't load. Not thread-safe (one room loop calls it at a time per <see cref="PlayerArms"/>); holds no
/// mutable state of its own, so one instance serves every room.</summary>
public sealed class ManagedEngine : IEngine
{
    private readonly IPolicy _policy;
    private readonly IThetaSampler _sampler;
    private readonly EngineConfig _config;

    public ManagedEngine(IPolicy policy, IThetaSampler sampler, EngineConfig config)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(sampler);
        ArgumentNullException.ThrowIfNull(config);
        if (!(config.PriorAlpha > 0) || !(config.PriorBeta > 0) || !double.IsFinite(config.PriorAlpha) || !double.IsFinite(config.PriorBeta))
            throw new ArgumentException("PriorAlpha and PriorBeta must be finite and > 0.", nameof(config));
        if (!(config.PriorStrength >= 0) || !double.IsFinite(config.PriorStrength))
            throw new ArgumentException("PriorStrength must be finite and ≥ 0.", nameof(config));

        _policy = policy;
        _sampler = sampler;
        _config = config;
    }

    /// <summary>Builds the managed engine for an Engine:Policy value ("thompson" | "rule" | "classBandit", case
    /// ignored); unknown values → ArgumentException.</summary>
    public static ManagedEngine Create(string policy, EngineConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(policy);
        config ??= EngineConfig.Default;
        IPolicy chosen = policy.Trim().ToLowerInvariant() switch
        {
            "thompson" => new ThompsonPolicy(),
            "rule" => new RulePolicy(config),
            "classbandit" => new ClassBanditPolicy(),
            _ => throw new ArgumentException($"Unknown engine policy '{policy}' (thompson | rule | classBandit).", nameof(policy)),
        };
        return new ManagedEngine(chosen, new BetaThetaSampler(config), config);
    }

    public string Name => $"managed:{_policy.Name}";

    public IPolicy Policy => _policy;

    public EngineConfig Config => _config;

    public void Update(PlayerArms arms, Arm arm, Outcome outcome, double weight)
    {
        ClassMath.EnsureShape(arms);
        var i = Index(arm);
        if (!(weight >= 0) || !double.IsFinite(weight))
            throw new ArgumentOutOfRangeException(nameof(weight), "Weight must be finite and ≥ 0.");
        if (EngineConstants.Value(outcome) is not { } s)
            return;

        arms.Alpha[i] += weight * s;
        arms.Beta[i] += weight * (1.0 - s);
        arms.Events[i]++;
    }

    public ClassStats Class(IReadOnlyCollection<PlayerArms> players)
    {
        ArgumentNullException.ThrowIfNull(players);
        var sum = new double[EngineConstants.ArmCount];
        var touched = new int[EngineConstants.ArmCount];
        var pooled = PlayerArms.Fresh(_config);

        foreach (var p in players)
        {
            ClassMath.EnsureShape(p);
            for (var i = 0; i < EngineConstants.ArmCount; i++)
            {
                pooled.Alpha[i] += p.Alpha[i] - _config.PriorAlpha;
                pooled.Beta[i] += p.Beta[i] - _config.PriorBeta;
                pooled.Events[i] += Math.Max(0, p.Events[i]);
                if (p.Events[i] > 0)
                {
                    sum[i] += p.Alpha[i] / (p.Alpha[i] + p.Beta[i]);
                    touched[i]++;
                }
            }
        }

        var mean = new double[EngineConstants.ArmCount];
        for (var i = 0; i < EngineConstants.ArmCount; i++)
        {
            mean[i] = touched[i] == 0 ? ClassMath.NeutralMean : sum[i] / touched[i];
            // Guard the pooled Beta against corrupt (below-start) inputs: it must stay a valid distribution.
            pooled.Alpha[i] = Math.Max(pooled.Alpha[i], _config.PriorAlpha);
            pooled.Beta[i] = Math.Max(pooled.Beta[i], _config.PriorBeta);
        }

        return new ClassStats(mean, pooled, players.Count);
    }

    public Arm Pick(PlayerArms arms, ClassStats cls, IUniformSource rng)
    {
        ClassMath.EnsureShape(arms);
        ArgumentNullException.ThrowIfNull(cls);
        ArgumentNullException.ThrowIfNull(rng);

        Span<double> theta = stackalloc double[EngineConstants.ArmCount];
        switch (_policy.Theta)
        {
            case ThetaSource.Player:
                _sampler.Sample(arms, cls, rng, theta);
                break;
            case ThetaSource.Pooled:
                _sampler.Sample(cls.Pooled, cls, rng, theta);
                break;
            default:
                theta.Clear();
                break;
        }

        var index = _policy.Pick(arms, theta, new PickContext(arms.LastPicks, cls));
        if (index < 0 || index >= EngineConstants.ArmCount)
            throw new InvalidOperationException($"Policy '{_policy.Name}' returned arm index {index}.");

        var arm = (Arm)index;
        arms.LastPicks.Add(arm);
        var excess = arms.LastPicks.Count - EngineConstants.MaxSameArmInRow;
        if (excess > 0)
            arms.LastPicks.RemoveRange(0, excess);
        return arm;
    }

    public double PosteriorMean(PlayerArms arms, Arm arm, ClassStats cls)
    {
        ClassMath.EnsureShape(arms);
        var (a, b) = ClassMath.Effective(arms, Index(arm), cls, _config);
        var mean = a / (a + b);
        return double.IsFinite(mean) ? mean : ClassMath.NeutralMean;
    }

    public int Level(PlayerArms arms, ClassStats cls)
    {
        ClassMath.EnsureShape(arms);
        var sum = 0.0;
        for (var i = 0; i < EngineConstants.ArmCount; i++)
            sum += PosteriorMean(arms, (Arm)i, cls);
        var mean = sum / EngineConstants.ArmCount;

        if (mean >= _config.EasyAtOrAbove)
            return 1;
        return mean < _config.HardBelow ? 3 : 2;
    }

    /// <summary>api/CLAUDE.md: argmax of the posterior mean over all arms (ties → lower index), and only if that
    /// arm has ≥ MainTrickMinEvents events; otherwise null (a better-supported but weaker arm is not named).</summary>
    public Arm? MainArm(PlayerArms arms, ClassStats cls)
    {
        ClassMath.EnsureShape(arms);
        var best = 0;
        var bestMean = double.NegativeInfinity;
        for (var i = 0; i < EngineConstants.ArmCount; i++)
        {
            var mean = PosteriorMean(arms, (Arm)i, cls);
            if (mean > bestMean)
            {
                best = i;
                bestMean = mean;
            }
        }
        return arms.Events[best] >= _config.MainTrickMinEvents ? (Arm)best : null;
    }

    private static int Index(Arm arm)
    {
        var i = (int)arm;
        return i >= 0 && i < EngineConstants.ArmCount
            ? i
            : throw new ArgumentOutOfRangeException(nameof(arm), "Unknown arm.");
    }
}
