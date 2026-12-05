// Owner: rounds-scoring. Content selection: ARCHITECTURE.md "Content selection".

using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Probes;
using Hacek.Api.Infrastructure.Content;
using Hacek.Engine;

namespace Hacek.Api.Features.Game.Rounds;

/// <summary>Turns content (ctx.Content) into round content + answer keys.</summary>
public static class RoundBuilder
{
    /// <summary>Level preferred for common rounds (everyone sees the same scenario).</summary>
    public const int CommonLevel = 2;

    public const int BlitzCards = 3;

    /// <summary>Path appended to every domain option ("vapor.com/login").</summary>
    public const string DomainPath = "/login";

    /// <summary>The game's own brand is used by probes, never as a domain round.</summary>
    public const string OwnBrandId = "hacek";

    /// <summary>Prefix of SeenScenarioIds entries that remember the brands of past domain rounds.</summary>
    public const string SeenDomainPrefix = "domain:";

    public static readonly RoundCard HardCard = new("⚡ Těžká", 2);

    /// <summary>One scenario (or 3 blitz cards) for everyone. Unseen by the room first; relaxes per the doc. The
    /// returned content's kind may be tapFlag when nothing is playable as <paramref name="kind"/> (the caller uses
    /// <see cref="AnswerEvaluator.KindOf"/>). Common rounds never bind a classmate.</summary>
    public static (RoundContent Content, AnswerKey Key) BuildCommon(RoomContext ctx, RoundKind kind)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        var seen = ctx.State.Quiz.SeenCommonScenarioIds;
        if (kind == RoundKind.Blitz && BuildBlitz(ctx, null, null, CommonLevel, seen) is { } blitz)
            return blitz;

        var def = SelectWithFallback(ctx, kind == RoundKind.Domain ? RoundKind.TapFlag : kind, null, null, CommonLevel, seen, out var played);
        return Build(ctx, played, def, def.Scenario);
    }

    /// <summary>Personal content for one player: trigger = ctx.Engine.Pick (skipped for domain), world from the
    /// player's picks with rotation (every 4th personal round an unpicked world), level = ctx.Engine.Level.
    /// Friend scenarios with sender.looksLikeClassmate get a one-letter lookalike of a real classmate as sender
    /// name (Probes.Lookalike) and set entry.ClassmateId. Increments player.PersonalRounds.</summary>
    public static PlayerRoundState BuildPersonal(RoomContext ctx, RoundKind kind, PlayerState player)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        return BuildPersonal(ctx, kind, player, ctx.ClassStats());
    }

    /// <summary><see cref="BuildPersonal(RoomContext, RoundKind, PlayerState)"/> with class stats computed once per round.</summary>
    internal static PlayerRoundState BuildPersonal(RoomContext ctx, RoundKind kind, PlayerState player, ClassStats cls)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(player);
        var world = WorldFor(ctx, player);
        var entry = new PlayerRoundState { World = world };

        if (kind == RoundKind.Domain)
        {
            var (content, key) = BuildDomain(ctx, player, world);
            entry.Content = content;
            entry.Key = key;
            player.PersonalRounds++;
            return entry;
        }

        var trigger = (Trigger)ctx.Engine.Pick(player.Arms, cls, ctx.Rng);
        var level = ctx.Engine.LevelFor(player.Arms, (Arm)trigger, cls);
        entry.PickedTrigger = trigger;

        if (kind == RoundKind.Blitz && BuildBlitz(ctx, world, trigger, level, player.SeenScenarioIds) is { } blitz)
        {
            entry.Content = blitz.Content;
            entry.Key = blitz.Key;
            var firstScam = blitz.Key.Cards!.FirstOrDefault(c => c.IsScam);
            var lead = firstScam is null ? null : ctx.Content.Scenarios.FirstOrDefault(s => s.Id == firstScam.ScenarioId);
            entry.Level = lead?.Level ?? level;
            entry.World = lead?.World ?? world;
        }
        else
        {
            var def = SelectWithFallback(ctx, kind, world, trigger, level, player.SeenScenarioIds, out var played);
            var scenario = def.Scenario;
            if (scenario.Sender.LooksLikeClassmate == true && PickClassmate(ctx, player) is { } classmate)
            {
                var taken = ctx.State.Players.Select(p => p.Nick).ToHashSet(StringComparer.Ordinal);
                var fake = Lookalike.Make(classmate.Nick, taken, ctx.Rng);
                scenario = scenario with { Sender = scenario.Sender with { Name = fake } };
                entry.ClassmateId = classmate.PlayerId;
            }

            var (content, key) = Build(ctx, played, def, scenario);
            entry.Content = content;
            entry.Key = key;
            entry.Level = def.Level;
            entry.World = def.World;
        }

        entry.Card = CardFor(entry.Level);
        foreach (var id in entry.Key.ScenarioIds)
            player.SeenScenarioIds.Add(id);
        player.PersonalRounds++;
        return entry;
    }

    /// <summary>Domain round from ctx.Content.Brands: the brand's real domain + 2–3 of its fakeDomains, shuffled,
    /// all with the same path suffix (e.g. "/login"); prompt "Chceš se přihlásit do aplikace {name}. Která adresa je pravá?".</summary>
    public static (RoundContent Content, AnswerKey Key) BuildDomain(RoomContext ctx, PlayerState player)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(player);
        return BuildDomain(ctx, player, WorldFor(ctx, player));
    }

    internal static (RoundContent Content, AnswerKey Key) BuildDomain(RoomContext ctx, PlayerState player, World world)
    {
        var usable = ctx.Content.Brands
            .Where(b => b.Id != OwnBrandId && !string.IsNullOrWhiteSpace(b.Domain) && b.FakeDomains.Any(f => f != b.Domain))
            .ToList();
        if (usable.Count == 0)
            throw new InvalidOperationException("No brand is playable as a domain round.");

        // Brands of the player's world = brands used by that world's scenarios.
        var worldBrands = ctx.Content.Scenarios.Where(s => s.World == world && s.Scenario.Brand is not null)
            .Select(s => s.Scenario.Brand!).ToHashSet(StringComparer.Ordinal);
        var pool = usable.Where(b => worldBrands.Contains(b.Name)).ToList();
        if (pool.Count == 0)
            pool = usable;
        var unseen = pool.Where(b => !player.SeenScenarioIds.Contains(SeenDomainPrefix + b.Id)).ToList();
        if (unseen.Count > 0)
            pool = unseen;
        var rich = pool.Where(b => b.FakeDomains.Distinct().Count(f => f != b.Domain) >= 2).ToList();
        var brand = ctx.Rng.Pick(rich.Count > 0 ? rich : pool);

        var fakes = brand.FakeDomains.Where(f => f != brand.Domain).Distinct().ToList();
        ctx.Rng.Shuffle(fakes);
        var take = Math.Min(fakes.Count, ctx.Rng.Next(2, 4));
        var texts = new List<string> { brand.Domain };
        texts.AddRange(fakes.Take(take));
        var real = brand.Domain + DomainPath;
        var shuffled = texts.Select(t => t + DomainPath).ToList();
        ctx.Rng.Shuffle(shuffled);
        var options = shuffled.Select((t, i) => new Option($"d{i + 1}", t)).ToList();

        player.SeenScenarioIds.Add(SeenDomainPrefix + brand.Id);
        var key = new AnswerKey
        {
            IsScam = false,
            CorrectOptionId = options.First(o => o.Text == real).OptionId,
        };
        return (new DomainContent($"Chceš se přihlásit do aplikace {brand.Name}. Která adresa je pravá?", options), key);
    }

    /// <summary>Difficulty card ("looks like a random drop"): level 3 → {"⚡ Těžká", 2}; otherwise null.</summary>
    public static RoundCard? CardFor(int level) => level >= 3 ? HardCard : null;

    /// <summary>The player's picks round-robin by PersonalRounds; every 4th personal round
    /// (PersonalRounds % 4 == 3) a world the player did not pick (if any). Empty picks = all worlds.</summary>
    public static World WorldFor(RoomContext ctx, PlayerState player)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(player);
        var all = Enum.GetValues<World>();
        var picks = player.Worlds.Distinct().ToList();
        if (picks.Count == 0)
            picks = [.. all];
        if (player.PersonalRounds % 4 == 3)
        {
            var unpicked = all.Where(w => !picks.Contains(w)).ToList();
            if (unpicked.Count > 0)
                return ctx.Rng.Pick(unpicked);
        }

        return picks[player.PersonalRounds % picks.Count];
    }

    /// <summary>Exact filter (ContentSnapshot.Find semantics, Id order) plus playability for the kind: option kinds
    /// need options and a correct option id, var needs a flagged item, scams need flags.</summary>
    public static IReadOnlyList<ScenarioDef> Find(ContentSnapshot content, ScenarioQuery query)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(query);
        return
        [
            .. content.Scenarios
                .Where(s => s.Kinds.Contains(query.Kind)
                            && (query.World is null || s.World == query.World)
                            && (query.Trigger is null || s.Trigger == query.Trigger)
                            && (query.Level is null || s.Level == query.Level)
                            && (query.IsScam is null || s.IsScam == query.IsScam)
                            && (query.ExcludeIds is null || !query.ExcludeIds.Contains(s.Id))
                            && IsPlayable(s, query.Kind))
                .OrderBy(s => s.Id, StringComparer.Ordinal),
        ];
    }

    internal static ScenarioKind? ToScenarioKind(RoundKind kind) => kind switch
    {
        RoundKind.TapFlag => ScenarioKind.TapFlag,
        RoundKind.LiveChat => ScenarioKind.LiveChat,
        RoundKind.Var => ScenarioKind.Var,
        RoundKind.Blitz => ScenarioKind.Blitz,
        RoundKind.Bet => ScenarioKind.Bet,
        RoundKind.Team => ScenarioKind.Team,
        _ => null,
    };

    private static bool IsPlayable(ScenarioDef s, ScenarioKind kind)
    {
        if (s.IsScam && s.FlagZoneIds.Count == 0)
            return false;
        return kind switch
        {
            ScenarioKind.LiveChat or ScenarioKind.Bet or ScenarioKind.Team =>
                s.IsScam && s.Options is { Count: >= 2 } o && s.CorrectOptionId is { } c && o.Any(x => x.OptionId == c),
            ScenarioKind.Var => s.IsScam && FlaggedItems(s.Scenario, s.FlagZoneIds).Count > 0,
            // At least one zone must be a wrong tap: with every zone flagged any tap is right and the round
            // measures nothing (and feeds the engine a free RESISTED).
            ScenarioKind.TapFlag => s.IsScam && s.Scenario.Items.SelectMany(i => i.Parts).Any(z => !s.FlagZoneIds.Contains(z.ZoneId)),
            _ => true,
        };
    }

    /// <summary>Relaxation until something matches: drop level → drop world → drop trigger → allow seen. Null when
    /// nothing at all is playable as the kind.</summary>
    private static ScenarioDef? Select(RoomContext ctx, ScenarioKind kind, bool isScam, World? world, Trigger? trigger,
        int? level, IReadOnlySet<string>? exclude, IReadOnlySet<string>? alsoExclude = null)
    {
        IReadOnlySet<string>? Merge(IReadOnlySet<string>? seen) =>
            alsoExclude is null ? seen : seen is null ? alsoExclude : seen.Union(alsoExclude).ToHashSet();

        (World?, Trigger?, int?, IReadOnlySet<string>?)[] steps =
        [
            (world, trigger, level, Merge(exclude)),
            (world, trigger, null, Merge(exclude)),
            (null, trigger, null, Merge(exclude)),
            (null, null, null, Merge(exclude)),
            (null, null, null, Merge(null)),
        ];
        foreach (var (w, t, l, ex) in steps)
        {
            var candidates = Find(ctx.Content, new ScenarioQuery(kind, w, t, l, isScam, ex));
            if (candidates.Count > 0)
                return ctx.Rng.Pick(candidates);
        }

        return null;
    }

    /// <summary>A scam for the kind with relaxation; finally switches the kind to tapFlag.</summary>
    private static ScenarioDef SelectWithFallback(RoomContext ctx, RoundKind kind, World? world, Trigger? trigger,
        int? level, IReadOnlySet<string> exclude, out RoundKind played)
    {
        if (ToScenarioKind(kind) is { } sk && sk != ScenarioKind.Blitz && Select(ctx, sk, true, world, trigger, level, exclude) is { } def)
        {
            played = kind;
            return def;
        }

        played = RoundKind.TapFlag;
        return Select(ctx, ScenarioKind.TapFlag, true, world, trigger, level, exclude)
               ?? throw new InvalidOperationException("No playable scenario in the content snapshot.");
    }

    /// <summary>3 cards = 2 scams + 1 legit or 1 scam + 2 legit (rng), ids k1..k3, worlds distinct where possible.
    /// The first scam follows world/trigger/level (with relaxation). Null when fewer than 2 cards are available.</summary>
    private static (RoundContent Content, AnswerKey Key)? BuildBlitz(RoomContext ctx, World? world, Trigger? trigger,
        int? level, IReadOnlySet<string> exclude)
    {
        var scams = ctx.Rng.Chance(0.5) ? 2 : 1;
        var lead = Select(ctx, ScenarioKind.Blitz, true, world, trigger, level, exclude);
        if (lead is null)
            return null;

        var picked = new List<ScenarioDef> { lead };
        for (var i = 1; i < scams; i++)
            AddCard(ctx, picked, true, exclude);
        for (var i = 0; i < BlitzCards - scams; i++)
            AddCard(ctx, picked, false, exclude);
        var filling = true;
        while (filling && picked.Count < BlitzCards)
            filling = AddCard(ctx, picked, null, exclude);

        if (picked.Count < 2)
            return null;

        ctx.Rng.Shuffle(picked);
        var cards = picked.Select((s, i) => new BlitzCard($"k{i + 1}", s.Scenario)).ToList();
        var keys = picked.Select((s, i) => new BlitzCardKey
        {
            CardId = $"k{i + 1}",
            ScenarioId = s.Id,
            IsScam = s.IsScam,
            Trigger = s.IsScam ? s.Trigger : null,
            FlagZoneIds = s.IsScam ? [.. s.FlagZoneIds] : [],
            Verify = VerifyText.For(s),
        }).ToList();
        var firstScam = picked.FirstOrDefault(s => s.IsScam);
        var key = new AnswerKey
        {
            ScenarioIds = [.. picked.Select(s => s.Id)],
            IsScam = firstScam is not null,
            Trigger = firstScam?.Trigger,
            FlagZoneIds = [.. keys.SelectMany(k => k.FlagZoneIds)],
            Cards = keys,
            Breakdown = firstScam?.Breakdown,
        };
        return (new BlitzContent(cards), key);
    }

    /// <summary>Adds one blitz card (scam/legit/either) not yet picked, unseen first, a new world first.</summary>
    private static bool AddCard(RoomContext ctx, List<ScenarioDef> picked, bool? isScam, IReadOnlySet<string> exclude)
    {
        var pickedIds = picked.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        var usedWorlds = picked.Select(p => p.World).ToHashSet();
        var all = ctx.Content.Scenarios
            .Where(s => s.Kinds.Contains(ScenarioKind.Blitz) && (isScam is null || s.IsScam == isScam)
                        && !pickedIds.Contains(s.Id) && IsPlayable(s, ScenarioKind.Blitz))
            .OrderBy(s => s.Id, StringComparer.Ordinal)
            .ToList();
        if (all.Count == 0)
            return false;

        var unseen = all.Where(s => !exclude.Contains(s.Id)).ToList();
        var pool = unseen.Count > 0 ? unseen : all;
        var fresh = pool.Where(s => !usedWorlds.Contains(s.World)).ToList();
        picked.Add(ctx.Rng.Pick(fresh.Count > 0 ? fresh : pool));
        return true;
    }

    /// <summary>Round content + key for a single scenario played as <paramref name="kind"/> (options shuffled).</summary>
    private static (RoundContent Content, AnswerKey Key) Build(RoomContext ctx, RoundKind kind, ScenarioDef def, Scenario scenario)
    {
        List<Option> Options()
        {
            var list = (def.Options ?? []).ToList();
            ctx.Rng.Shuffle(list);
            return list;
        }

        RoundContent content = kind switch
        {
            RoundKind.TapFlag => new TapFlagContent(scenario),
            RoundKind.Var => new VarContent(scenario),
            RoundKind.LiveChat => new LiveChatContent(scenario, Options()),
            RoundKind.Bet => new BetContent(scenario, Options()),
            RoundKind.Team => new TeamContent(scenario, Options()),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        var flagged = FlaggedItems(scenario, def.FlagZoneIds);
        var key = new AnswerKey
        {
            ScenarioIds = [def.Id],
            IsScam = def.IsScam,
            Trigger = def.IsScam ? def.Trigger : null,
            FlagZoneIds = [.. def.FlagZoneIds],
            CorrectOptionId = kind is RoundKind.LiveChat or RoundKind.Bet or RoundKind.Team ? def.CorrectOptionId : null,
            CorrectItemId = kind == RoundKind.Var ? flagged.FirstOrDefault() : null,
            FlaggedItemIds = kind == RoundKind.Var ? flagged : [],
            Breakdown = def.Breakdown,
            Verify = VerifyText.For(def),
        };
        return (content, key);
    }

    /// <summary>Items containing at least one flag zone, in item order.</summary>
    private static List<string> FlaggedItems(Scenario scenario, IReadOnlyList<string> flags) =>
        [.. scenario.Items.Where(i => i.Parts.Any(z => flags.Contains(z.ZoneId))).Select(i => i.ItemId)];

    /// <summary>A random other player (students first) whose lookalike becomes the sender; null when alone.</summary>
    private static PlayerState? PickClassmate(RoomContext ctx, PlayerState player)
    {
        var others = ctx.State.Players.Where(p => p.PlayerId != player.PlayerId).ToList();
        var students = others.Where(p => !p.IsTeacher).ToList();
        var pool = students.Count > 0 ? students : others;
        return pool.Count > 0 ? ctx.Rng.Pick(pool) : null;
    }
}
