// Owner: rounds-scoring. Algorithm: ARCHITECTURE.md "Round plan".

namespace Hacek.Api.Features.Game.Domain;

public static class LessonScheduler
{
    /// <summary>Weighted kind pool for the 2–3 round blocks (tapFlag ×3, var ×2, liveChat ×2, blitz ×2, bet ×1).</summary>
    private static readonly (RoundKind Kind, int Weight)[] BlockKinds =
    [
        (RoundKind.TapFlag, 3), (RoundKind.Var, 2), (RoundKind.LiveChat, 2), (RoundKind.Blitz, 2), (RoundKind.Bet, 1),
    ];

    private static readonly Modifier[] RandomModifiers = [Modifier.Chaos, Modifier.Fog, Modifier.Streak];

    /// <summary>Domain rounds exist only from this many rounds on (one in the first third, one in the last).</summary>
    public const int MinRoundsForDomain = 6;

    public const double ModifierChance = 0.25;
    public const double SecretLabelChance = 0.25;

    /// <summary>The round plan for the whole quiz, built once at StartQuiz (deterministic for a given RNG state).
    /// Round count from quizMinutes and the timing constants; mode pattern common, personal, personal, …;
    /// kind blocks of 2–3; team on one common round, domain on personal rounds; two shop breaks.</summary>
    public static RoundPlan BuildPlan(HostSettings settings, GameOptions options, IRandom rng)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(rng);

        var n = RoundCount(settings.QuizMinutes, options);
        var kinds = KindBlocks(n, rng);
        var rounds = new List<PlannedRound>(n);
        for (var i = 1; i <= n; i++)
            rounds.Add(new PlannedRound { Index = i, Kind = kinds[i - 1], Mode = IsCommonSlot(i) ? RoundMode.Common : RoundMode.Personal });

        // Specials override the block kind: team on the common slot nearest N/2 (never round 1).
        var commonSlots = rounds.Where(r => r.Mode == RoundMode.Common && r.Index > 1).ToList();
        if (commonSlots.Count > 0)
        {
            var half = n / 2.0;
            commonSlots.OrderBy(r => Math.Abs(r.Index - half)).ThenBy(r => r.Index).First().Kind = RoundKind.Team;
        }

        // Domain on a personal slot in the first third and one in the last third.
        if (n >= MinRoundsForDomain)
        {
            var personal = rounds.Where(r => r.Mode == RoundMode.Personal).ToList();
            var first = personal.Where(r => r.Index <= n / 3.0).ToList();
            var last = personal.Where(r => r.Index > 2 * n / 3.0).ToList();
            if (first.Count > 0)
                rng.Pick(first).Kind = RoundKind.Domain;
            if (last.Count > 0)
                rng.Pick(last).Kind = RoundKind.Domain;
        }

        // Shops after rounds ⌊N/3⌋ and ⌊2N/3⌋ (never after the last round).
        var shopRounds = new[] { n / 3, 2 * n / 3 }.Where(i => i >= 1 && i < n).Distinct().ToList();
        foreach (var i in shopRounds)
            rounds[i - 1].ShopAfter = true;

        // Modifiers: none on rounds 1–2; flip on the first round after the second shop; secret label from 3 on.
        int? flipAt = shopRounds.Count == 2 ? shopRounds[1] + 1 : null;
        foreach (var r in rounds)
        {
            if (r.Index < 3)
                continue;
            if (rng.Chance(ModifierChance))
                r.Modifiers.Add(rng.Pick(RandomModifiers));
            if (r.Index == flipAt)
                r.Modifiers.Add(Modifier.Flip);
            r.SecretLabel = rng.Chance(SecretLabelChance);
        }

        return new RoundPlan { Rounds = rounds };
    }

    /// <summary>Kinds before the specials: consecutive blocks of 2 or 3 rounds (the last one may be cut short),
    /// each block a weighted kind different from the previous block's; the first block is tapFlag.</summary>
    public static List<RoundKind> KindBlocks(int n, IRandom rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        var kinds = new List<RoundKind>(n);
        RoundKind? previous = null;
        while (kinds.Count < n)
        {
            var size = rng.Next(2, 4);
            var kind = previous is null ? RoundKind.TapFlag : PickBlockKind(rng, previous.Value);
            for (var k = 0; k < size && kinds.Count < n; k++)
                kinds.Add(kind);
            previous = kind;
        }

        return kinds;
    }

    /// <summary>common, personal, personal, common, … (1-based index).</summary>
    public static bool IsCommonSlot(int index) => (index - 1) % 3 == 0;

    /// <summary>N = the most rounds whose slot costs fit the quiz budget, the two domain rounds (N ≥ 6) counted at
    /// their short cost. At least 1.</summary>
    public static int RoundCount(int quizMinutes, GameOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var budget = BudgetMs(quizMinutes, options);
        var normal = SlotCostMs(RoundKind.TapFlag, options);
        var domain = SlotCostMs(RoundKind.Domain, options);

        var best = 0;
        var upper = budget / Math.Max(1, Math.Min(normal, domain)) + 1;
        for (var n = 1; n <= upper; n++)
        {
            var domains = n >= MinRoundsForDomain ? 2 : 0;
            var cost = (n - domains) * normal + domains * domain;
            if (cost <= budget)
                best = n;
        }

        return Math.Max(1, best);
    }

    /// <summary>T = quizMinutes·60 s − IntroMs − 2·(ShopSeconds + ShopGapMs).</summary>
    public static long BudgetMs(int quizMinutes, GameOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return quizMinutes * 60_000L - options.IntroMs - 2L * (options.ShopSeconds * 1000L + options.ShopGapMs);
    }

    /// <summary>UnlockDelayMs + answer window + GapMs.</summary>
    public static long SlotCostMs(RoundKind kind, GameOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.UnlockDelayMs + WindowMs(kind, options) + options.GapMs;
    }

    /// <summary>unlockAt = start + UnlockDelayMs; endsAt = unlockAt + RoundSeconds (DomainRoundSeconds for domain).</summary>
    public static (DateTimeOffset UnlockAt, DateTimeOffset EndsAt) Window(DateTimeOffset start, RoundKind kind, GameOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var unlock = start.AddMilliseconds(options.UnlockDelayMs);
        return (unlock, unlock.AddMilliseconds(WindowMs(kind, options)));
    }

    /// <summary>True when a round of this kind started at <paramref name="start"/> ends no later than the hard reveal.
    /// The room never starts a round that would be cut.</summary>
    public static bool Fits(DateTimeOffset start, RoundKind kind, DateTimeOffset hardRevealAt, GameOptions options) =>
        Window(start, kind, options).EndsAt <= hardRevealAt;

    private static long WindowMs(RoundKind kind, GameOptions options) =>
        (kind == RoundKind.Domain ? options.DomainRoundSeconds : options.RoundSeconds) * 1000L;

    private static RoundKind PickBlockKind(IRandom rng, RoundKind previous)
    {
        var pool = BlockKinds.Where(k => k.Kind != previous).ToList();
        var roll = rng.Next(pool.Sum(k => k.Weight));
        foreach (var (kind, weight) in pool)
        {
            if (roll < weight)
                return kind;
            roll -= weight;
        }

        return pool[^1].Kind;
    }
}
