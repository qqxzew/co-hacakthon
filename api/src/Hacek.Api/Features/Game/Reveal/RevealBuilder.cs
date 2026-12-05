// Owner: reveal-report. Pure (no ASP.NET). Semantics: ARCHITECTURE.md "Reveal".
// Aggregates only: every share goes through Shares.Of (null below 10 students); the teacher is excluded from
// shares, podium and heroes and appears only in teacherCaught.

using System.Text;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Scoring;
using Hacek.Api.Infrastructure.Content;
using Hacek.Engine;

namespace Hacek.Api.Features.Game.Reveal;

public static class RevealBuilder
{
    /// <summary>RevealHost.counters: at most this many probe kinds.</summary>
    public const int MaxCounters = 4;

    /// <summary>RevealHost.stats: the first N content stats.</summary>
    public const int StatCount = 2;

    /// <summary>RevealHost.heroes: at most this many.</summary>
    public const int MaxHeroes = 5;

    /// <summary>RevealPlayer.sameTrick: this many scenarios from distinct worlds.</summary>
    public const int SameTrickCount = 3;

    /// <summary>SameTrick.preview: at most this many characters of message text before the "…".</summary>
    public const int PreviewMaxChars = 90;

    /// <summary>Preview text keeps collecting 'them' zones until it has at least this many characters.</summary>
    private const int PreviewMinChars = 40;

    /// <summary>
    /// Called ONCE by the integrator when the phase becomes 'reveal' (after ProbeFlow.CloseAll / Asks.CloseAll).
    /// Mutates: returns probe points to every player (Scorer.ReturnProbePoints), awards cosmetics (Badges),
    /// re-ranks. Returns the cards to store in RoomState.Reveal and send (RevealHost to host, RevealPlayer per player).
    /// If the state already holds a reveal, it is returned unchanged (returns are never paid twice).
    /// </summary>
    public static RevealState Build(RoomContext ctx) => Build(ctx, ScorerRevealScoring.Instance);

    /// <summary><see cref="Build(RoomContext)"/> with an explicit scoring seam (tests).</summary>
    public static RevealState Build(RoomContext ctx, IRevealScoring scoring)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(scoring);
        var state = ctx.State;
        if (state.Reveal is { } built)
            return built;

        // 1. Returns + badges (cosmetics appear only now), then the final ranking.
        var returned = new Dictionary<string, int>(state.Players.Count, StringComparer.Ordinal);
        foreach (var player in state.Players)
        {
            returned[player.PlayerId] = scoring.ReturnProbePoints(player, ctx.Options);
            foreach (var badge in Badges.For(player))
                if (!player.Cosmetics.Contains(badge))
                    player.Cosmetics.Add(badge);
        }
        scoring.Rerank(ctx);

        // 2. Projector deck: class total of returns over students only.
        var classReturned = state.Students().Sum(p => returned[p.PlayerId]);
        var host = ForHost(ctx, classReturned, scoring);

        // 3. One deck per player (the teacher plays too and gets a deck).
        var cls = ctx.ClassStats();
        var players = new Dictionary<string, RevealPlayer>(state.Players.Count, StringComparer.Ordinal);
        foreach (var player in state.Players)
            players[player.PlayerId] = ForPlayer(ctx, player, returned[player.PlayerId], cls);

        return new RevealState { BuiltAt = ctx.Now, Host = host, Players = players };
    }

    /// <summary>One player's deck (pure; inputs already final). Exposed for tests.</summary>
    public static RevealPlayer ForPlayer(RoomContext ctx, PlayerState player, int pointsReturned)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        return ForPlayer(ctx, player, pointsReturned, ctx.ClassStats());
    }

    private static RevealPlayer ForPlayer(RoomContext ctx, PlayerState player, int pointsReturned, ClassStats cls)
    {
        ArgumentNullException.ThrowIfNull(player);
        var chain = ChainText.Chain(player);

        var mainTrigger = MainTrickOf(ctx, player, cls);
        MainTrick? mainTrick = null;
        if (mainTrigger is { } trigger)
        {
            var students = ctx.State.Students().ToList();
            var same = students.Count(s => MainTrickOf(ctx, s, cls) == trigger);
            mainTrick = new MainTrick(trigger, TriggerLabels.MainTrickLabel(trigger), Shares.Of(same, students.Count));
        }

        var lookalike = player.GiftLookalike is { } l ? new RevealLookalike(l.Original, l.Fake) : null;

        var sameTrickTrigger = mainTrigger
            ?? (player.Arms.LastPicks.Count > 0 ? (Trigger)player.Arms.LastPicks[^1] : Trigger.Friend);

        var closing = chain.Any(s => s.Outcome == ChainOutcome.Fell) || player.PhotoClicked
            ? ChainText.ClosingLine
            : ChainText.HeroLine;

        return new RevealPlayer(
            chain,
            mainTrick,
            lookalike,
            SameTrick(ctx.Content, player, sameTrickTrigger),
            pointsReturned,
            player.Score,
            FinalRank(ctx.State, player),
            Badges.For(player),
            closing);
    }

    /// <summary>A student's rank among students only, the same ranking as the podium (Scorer.Podium), so the
    /// phone never disagrees with the projector. The teacher keeps the overall rank.</summary>
    public static int FinalRank(RoomState state, PlayerState player)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(player);
        if (player.IsTeacher)
            return player.Rank;
        foreach (var (p, rank) in Scorer.Ranked(state.Students()))
        {
            if (ReferenceEquals(p, player))
                return rank;
        }
        return player.Rank;
    }

    /// <summary>The player's main trick: Engine.MainArm (≥ 2 events on the arm) and only if the player fell at
    /// least once (probe, photo tile or quiz); otherwise null.</summary>
    public static Trigger? MainTrickOf(RoomContext ctx, PlayerState player, ClassStats cls)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(player);
        if (!PlayerFacts.FellAnywhere(player))
            return null;
        return ctx.Engine.MainArm(player.Arms, cls) is { } arm ? (Trigger)arm : null;
    }

    /// <summary>The projector deck (pure; inputs already final). Exposed for tests.</summary>
    public static RevealHost ForHost(RoomContext ctx, int classPointsReturned) =>
        ForHost(ctx, classPointsReturned, ScorerRevealScoring.Instance);

    /// <summary><see cref="ForHost(RoomContext, int)"/> with an explicit scoring seam (tests).</summary>
    public static RevealHost ForHost(RoomContext ctx, int classPointsReturned, IRevealScoring scoring)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(scoring);
        var state = ctx.State;
        var students = state.Students().ToList();
        var numbersShown = students.Count >= Shares.MinPlayers;

        var counters = Enum.GetValues<ProbeKind>()
            .Where(kind => students.Exists(s => PlayerFacts.Saw(s, kind)))
            .Select(kind => (kind, fell: students.Count(s => PlayerFacts.FellFor(s, kind))))
            .OrderByDescending(x => x.fell).ThenBy(x => x.kind)
            .Take(MaxCounters)
            .Select(x => new RevealCounter(TriggerLabels.CounterLabel(x.kind), Shares.Of(x.fell, students.Count)))
            .ToList();

        var stats = ctx.Content.Stats
            .Take(StatCount)
            .Select(s => new RevealStat(s.Value, s.Label, s.SourceUrl))
            .ToList();

        TeacherCaught? teacherCaught = null;
        if (state.Players.Find(p => p.IsTeacher) is { } teacher)
        {
            var fell = PlayerFacts.ProbesFell(teacher);
            if (fell > 0)
                teacherCaught = new TeacherCaught(teacher.Nick, fell);
        }

        var heroes = students
            .Select((s, joinOrder) => (s, joinOrder, badge: Badges.HeroBadge(Badges.For(s))))
            .Where(x => x.badge is not null)
            .OrderBy(x => x.s.Rank <= 0 ? int.MaxValue : x.s.Rank).ThenBy(x => x.joinOrder)
            .Take(MaxHeroes)
            .Select(x => new RevealHero(x.s.Nick, x.badge!))
            .ToList();

        return new RevealHost(
            state.Probes.Delivered,
            counters,
            stats,
            teacherCaught,
            numbersShown ? classPointsReturned : null,
            ctx.Options.BonusPerProbe,
            scoring.Podium(state),
            heroes);
    }

    /// <summary>Up to 3 approved scam scenarios with <paramref name="trigger"/>, each from a different world. The
    /// player's picked worlds come first, then the rest in contract order; within a world an unseen scenario is
    /// preferred, then the lowest id. Deterministic (no RNG).</summary>
    public static IReadOnlyList<SameTrick> SameTrick(ContentSnapshot content, PlayerState player, Trigger trigger)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(player);
        var candidates = content.Scenarios.Where(s => s.IsScam && s.Trigger == trigger).ToList();

        var worldOrder = player.Worlds.Distinct()
            .Concat(Enum.GetValues<World>().Where(w => !player.Worlds.Contains(w)))
            .ToList();

        var result = new List<SameTrick>(SameTrickCount);
        foreach (var world in worldOrder)
        {
            if (result.Count == SameTrickCount)
                break;
            var pick = candidates
                .Where(s => s.World == world)
                .OrderBy(s => player.SeenScenarioIds.Contains(s.Id) ? 1 : 0)
                .ThenBy(s => s.Id, StringComparer.Ordinal)
                .FirstOrDefault();
            if (pick is not null)
                result.Add(ToSameTrick(pick, trigger));
        }
        return result;
    }

    private static SameTrick ToSameTrick(ScenarioDef s, Trigger trigger)
    {
        var title = s.Breakdown?.Lines is [var first, ..] && !string.IsNullOrWhiteSpace(first)
            ? first
            : TriggerLabels.Label(trigger);
        return new SameTrick(s.World, title, Preview(s.Scenario));
    }

    /// <summary>Message text from 'them' (first zones, enough for a sentence), at most 90 characters cut at a
    /// word boundary, then "…".</summary>
    public static string Preview(Scenario scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        var zones = scenario.Items.Where(i => i.From == ItemFrom.Them).SelectMany(i => i.Parts).ToList();
        if (zones.Count == 0)
            zones = [.. scenario.Items.SelectMany(i => i.Parts)];

        var text = new StringBuilder();
        foreach (var zone in zones)
        {
            if (text.Length > 0)
                text.Append(' ');
            text.Append(zone.Text.Trim());
            if (text.Length >= PreviewMinChars)
                break;
        }
        return Truncate(text.ToString(), PreviewMaxChars) + "…";
    }

    private static string Truncate(string text, int max)
    {
        text = text.Trim();
        if (text.Length > max)
        {
            // Never split a surrogate pair (emoji), then back off to the last space.
            var cut = char.IsLowSurrogate(text[max]) ? max - 1 : max;
            text = text[..cut];
            var space = text.LastIndexOf(' ');
            if (space > max / 2)
                text = text[..space];
        }
        return text.TrimEnd(' ', '.', ',', ';', ':', '!', '?', '-', '–', '…');
    }
}
