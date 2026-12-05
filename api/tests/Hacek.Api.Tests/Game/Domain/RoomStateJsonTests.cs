using System.Text;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Engine;

namespace Hacek.Api.Tests.Game.Domain;

/// <summary>The snapshot must round-trip exactly (restore = resume), with every branch of the tree populated.</summary>
public sealed class RoomStateJsonTests
{
    private static readonly DateTimeOffset T = TestKit.LessonStart;

    private static Scenario SampleScenario() => new(
        "sc-test-01", World.Marketplace, ScenarioChannel.Chat,
        new ScenarioSender("Šimon", "+420 7XX XXX 731", false, true),
        [
            new ScenarioItem("i1", ItemFrom.Them, [new Zone("z1", "čau, máš chvilku? 😄")]),
            new ScenarioItem("i2", ItemFrom.Them, [new Zone("z2", "pošli kód", ZoneKind.Text), new Zone("z3", "wearly-pay.com", ZoneKind.Link)], 1800),
        ],
        "Wearly");

    private static RoomState Populated()
    {
        var s = TestKit.NewState(players: 3, teacher: true);
        var p = s.Players[0];
        s.Phase = Phase.Quiz;
        s.PhaseEndsAt = T.AddMinutes(10);
        s.Pause = new PauseState { IsPaused = true, PausedAt = T.AddSeconds(30), TotalPausedMs = 8000 };
        s.KickedSessions.Add("00000000-0000-4000-8000-000000000099");
        s.HelpRequested = true;
        s.Emoji = new EmojiState { Pending = { [Emoji.Fire] = 3, [Emoji.Skull] = 1 }, FlushAt = T.AddSeconds(2) };

        p.Score = 1200;
        p.Worlds = [World.Gaming, World.Sms];
        p.Inventory = new PlayerInventory { Shields = 1, X2 = 0, CheapVerify = true };
        p.LockedUntil = T.AddSeconds(40);
        p.LastRankImprovedAt = T.AddSeconds(20);
        p.SeenScenarioIds.Add("sc-test-01");
        p.QuizLog.Add(new QuizEvent { At = T, RoundId = "r1", Trigger = Trigger.Urgency, Outcome = Outcome.Partial });
        p.EventLog.Add(new ProbeEvent { ProbeId = "pr1", At = T, Kind = ProbeKind.Gift, Trigger = Trigger.Friend, Outcome = Outcome.Verified, Context = "4 s po postupu na 2. místo", ViaAsk = true });
        p.GiftLookalike = new LookalikeRecord { Original = "Mlžný Sumec", Fake = "Mlzný Sumec" };
        p.Arms.Alpha[0] = 2.0;
        p.Arms.Beta[0] = 1.5;
        p.Arms.Events[0] = 2;
        p.Arms.LastPicks.AddRange([Arm.Reward, Arm.Reward]);
        p.Cosmetics.Add("detectiveHat");

        var key = new AnswerKey
        {
            ScenarioIds = ["sc-test-01"], IsScam = true, Trigger = Trigger.Friend, FlagZoneIds = ["z2", "z3"],
            CorrectItemId = "i2", FlaggedItemIds = ["i2"], Breakdown = new Breakdown(Trigger.Friend, ["Řádek."]),
            Verify = new VerifyResult("+420 7XX XXX 731 · účet založený včera", "Ověř si to osobně."),
            Cards = [new BlitzCardKey { CardId = "k1", ScenarioId = "sc-test-01", IsScam = true, Trigger = Trigger.Friend, FlagZoneIds = ["z2"], Verify = new VerifyResult("x", null) }],
        };
        s.Quiz = new QuizState
        {
            StartedAt = T, HardRevealAt = T.AddMinutes(10), NextPlanIndex = 1, Step = QuizStep.RoundOpen, StepEndsAt = null,
            Plan = new RoundPlan { Rounds = [new PlannedRound { Index = 1, Kind = RoundKind.Team, Mode = RoundMode.Common, Modifiers = [Modifier.Chaos], ShopAfter = true }] },
            SeenCommonScenarioIds = ["sc-test-01"],
            History = [new RoundSummary { RoundId = "r0", Index = 0, Kind = RoundKind.TapFlag, Mode = RoundMode.Common, StartedAt = T, EndedAt = T, Answered = 2, Players = 3 }],
            Current = new RoundState
            {
                RoundId = "r1", Index = 1, Total = 14, Kind = RoundKind.Team, Mode = RoundMode.Common, Modifiers = [Modifier.Fog],
                StartedAt = T, UnlockAt = T.AddMilliseconds(1500), EndsAt = T.AddSeconds(61.5),
                CommonContent = new TeamContent(SampleScenario(), [new Option("o1", "ne"), new Option("o2", "ano")]),
                CommonKey = key,
                Teams = new Dictionary<string, TeamColor> { ["p1"] = TeamColor.Red, ["p2"] = TeamColor.Blue },
                TeamScores = new Dictionary<TeamColor, int> { [TeamColor.Red] = 900 },
                Players =
                {
                    ["p1"] = new PlayerRoundState
                    {
                        Content = new BlitzContent([new BlitzCard("k1", SampleScenario())]), Key = key,
                        Card = new RoundCard("⚡ Těžká", 2), PickedTrigger = Trigger.Friend, World = World.Marketplace, Level = 3,
                        ClassmateId = "p2", Final = true, VerifiedAt = T.AddSeconds(5), VerifiedCardIds = ["k1"], AskId = "a1",
                        Submissions =
                        [
                            new Submission { At = T.AddSeconds(3), Answer = new SwipeAnswer([new SwipeMark("k1", true)]), Correct = true },
                            new Submission { At = T.AddSeconds(4), Answer = new BetAnswer("o1", 50), Correct = false },
                        ],
                        Result = RoundResult.Correct, PointsGained = 900, CardResults = new Dictionary<string, bool> { ["k1"] = true }, ChestId = "c1",
                    },
                },
            },
        };
        s.Probes = new ProbeBook
        {
            Delivered = 4, NextScanAt = T.AddSeconds(3),
            Open = [new ProbeState { ProbeId = "pr2", PlayerId = "p1", Kind = ProbeKind.Lag, Trigger = Trigger.Authority, DeliveredAt = T, ExpiresAt = T.AddSeconds(20), Payload = new LagPayload(5000, "Vapor", "vapor-login.net", 10000) }],
            Pending = [new PendingProbe { PlayerId = "p1", Kind = ProbeKind.SupportRestore, Trigger = Trigger.Authority, DueAt = T.AddSeconds(22), Context = "hned po výpadku" }],
        };
        s.Asks.Add(new AskState { AskId = "a1", Origin = AskOrigin.Gift, AskerId = "p1", TargetId = "p2", Quote = "🎁 Posílám ti skin", CreatedAt = T, ExpiresAt = T.AddSeconds(15), ProbeId = "pr1" });
        s.Chests.Add(new ChestState { ChestId = "c1", PlayerId = "p1", RoundId = "r1", OfferedAt = T, ExpiresAt = T.AddSeconds(7), ProbeArmed = true });
        s.Reveal = new RevealState
        {
            BuiltAt = T,
            Host = new RevealHost(4, [new RevealCounter("Dalo kód z SMS", null)], [new RevealStat("21 137", "činů", "https://policie.gov.cz/")],
                new TeacherCaught("Turbo Jezevec", 1), null, 200, [new LeaderboardEntry("p1", "Lagující Krtek", new Avatar(AvatarKind.Skin, "cap-red"), [], 1200, 1)], [new RevealHero("Mlžný Sumec", "cleanSheet")]),
            Players = { ["p1"] = new RevealPlayer([new ChainStep(T, ProbeKind.Gift, ChainOutcome.Verified, "Ověřil jsi.", null)], new MainTrick(Trigger.Friend, "Nejvíc na tebe zabírá kamarád", null), new RevealLookalike("Mlžný Sumec", "Mlzný Sumec"), [new SameTrick(World.Sms, "T", "P")], 200, 1400, 1, ["detectiveHat"], "x") },
        };
        return s;
    }

    [Fact]
    public void Populated_state_round_trips_byte_for_byte()
    {
        var json = RoomStateJson.Serialize(Populated());
        var again = RoomStateJson.Serialize(RoomStateJson.Deserialize(json));
        Assert.Equal(Encoding.UTF8.GetString(json), Encoding.UTF8.GetString(again));
    }

    [Fact]
    public void Fresh_lobby_round_trips_and_keeps_rng_position()
    {
        var state = TestKit.NewState(players: 2);
        var rng = new SeededRandom(state.Rng);
        var before = Enumerable.Range(0, 3).Select(_ => rng.Next(1000)).ToList();

        var restored = RoomStateJson.Deserialize(RoomStateJson.Serialize(state));
        Assert.Equal(3UL, restored.Rng.Counter);

        var a = new SeededRandom(state.Rng).Next(1000);
        var b = new SeededRandom(restored.Rng).Next(1000);
        Assert.Equal(a, b);
        Assert.Equal(3, before.Count);
    }

    [Fact]
    public void Tokens_are_stored_hashed_and_match_in_constant_time()
    {
        var state = TestKit.NewState();
        Assert.DoesNotContain("host-token-for-tests-00", Encoding.UTF8.GetString(RoomStateJson.Serialize(state)));
        Assert.True(RoomTokens.Matches("host-token-for-tests-00", state.HostTokenHash));
        Assert.False(RoomTokens.Matches("teacher-token-for-test", state.HostTokenHash));
        Assert.False(RoomTokens.Matches(null, state.HostTokenHash));
    }

    [Fact]
    public void Codes_and_tokens_have_contract_shape()
    {
        for (var i = 0; i < 50; i++)
        {
            Assert.Matches("^[A-HJ-NP-Z2-9]{6}$", RoomTokens.NewCode());
            Assert.Matches("^[A-Za-z0-9_-]{22}$", RoomTokens.NewToken());
        }
        Assert.True(RoomTokens.IsValidSessionId(Guid.NewGuid().ToString("D")));
        Assert.False(RoomTokens.IsValidSessionId("not-a-uuid"));
    }

    [Fact]
    public void Arm_and_Trigger_share_names_and_order()
    {
        Assert.Equal(Enum.GetNames<Trigger>(), Enum.GetNames<Arm>());
    }
}
