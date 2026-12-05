using System.Text.Json;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Rounds;
using Hacek.Api.Features.Game.Scoring;
using Hacek.Api.Infrastructure.Json;
using Scheduler = Hacek.Api.Features.Game.Domain.LessonScheduler;

namespace Hacek.Api.Tests.Game.Rounds;

/// <summary>Every planned round of a 20-minute lesson against the repo seed content: builds, answers, closes,
/// chests and shops without errors, and every view serializes with the contract JSON rules.</summary>
public class SeedLessonTests
{
    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    public void A_whole_plan_runs_on_the_seed_content(ulong seed)
    {
        var h = new RoundHarness(13, RoundTestContent.Seed(), teacher: true, seed: seed);
        h.P(1).Worlds = [World.Gaming, World.Social];
        h.P(2).Worlds = [World.Sms];
        h.State.Quiz.Plan = Scheduler.BuildPlan(h.State.Settings, h.Options, new SeededRandom(h.State.Rng));
        Scorer.Rerank(h.Ctx());
        var rng = new Random((int)seed);

        foreach (var slot in h.State.Quiz.Plan.Rounds)
        {
            var round = RoundFlow.Start(h.Ctx(), slot);
            h.State.Quiz.Current = round;
            h.State.Quiz.Step = QuizStep.RoundOpen;
            Serialize(RoundViews.StartedHost(round));
            foreach (var p in h.State.Players)
                Serialize(RoundViews.StartedPlayer(round, p, h.Options));

            for (var i = 1; i <= h.State.Players.Count; i++)
            {
                if (rng.Next(5) == 0)
                    continue;                                   // timeout
                var kind = AnswerEvaluator.KindOf(h.ContentOf(i));
                if (kind != RoundKind.Domain && rng.Next(3) == 0)
                    h.Verify(i, kind == RoundKind.Blitz ? h.Key(i).Cards![0].CardId : null, 100);
                var ms = 200 + rng.Next((int)(round.EndsAt - round.UnlockAt).TotalMilliseconds - 300);
                if (h.P(i).LockedUntil > h.At(ms))
                    continue;
                h.Answer(i, AnyAnswer(h, i, kind, rng), ms);
            }

            h.Close();
            Serialize(RoundViews.EndedHost(round, h.State));
            foreach (var p in h.State.Players)
            {
                var ended = RoundViews.EndedPlayer(round, p, h.State);
                Serialize(ended);
                if (ended.Chest is { } chest)
                    Serialize(Chests.Open(h.Ctx(round.EndsAt), p, chest.ChestId, 1));
            }

            Serialize(Scorer.Leaderboard(h.State));
            if (slot.ShopAfter)
            {
                h.State.Quiz.Step = QuizStep.Shop;
                foreach (var p in h.State.Players.Where(p => p.Score >= h.Options.PriceShield))
                    Shop.Buy(h.Ctx(round.EndsAt), p, ShopItemId.Shield);
            }

            h.Now = round.EndsAt.AddMilliseconds(h.Options.GapMs);
            h.State.Players.ForEach(p => p.LockedUntil = null);
            Chests.ExpireDue(h.Ctx());
        }

        var plan = h.State.Quiz.Plan.Rounds;
        Assert.Equal(plan.Count, h.State.Quiz.History.Count);
        Assert.All(h.State.Players, p => Assert.True(p.Score >= 0));
        Assert.All(h.State.Players, p => Assert.Equal(plan.Count(r => r.Mode == RoundMode.Personal), p.PersonalRounds));
        Assert.Contains(h.State.Players, p => p.QuizLog.Count > 0);
        Assert.Equal(10, Scorer.Leaderboard(h.State).Entries.Count);
        Assert.Equal(3, Scorer.Podium(h.State).Count);
        Assert.DoesNotContain(Scorer.Podium(h.State), e => e.PlayerId == h.P(13).PlayerId);
        Assert.Empty(h.State.Chests);
    }

    private static Answer AnyAnswer(RoundHarness h, int player, RoundKind kind, Random rng)
    {
        T Pick<T>(IReadOnlyList<T> list) => list[rng.Next(list.Count)];
        return h.ContentOf(player) switch
        {
            TapFlagContent c => new TapAnswer(Pick(c.Scenario.Items.SelectMany(i => i.Parts).ToList()).ZoneId),
            VarContent c => new StopAnswer(Pick(c.Scenario.Items).ItemId),
            LiveChatContent c => new OptionAnswer(Pick(c.Replies).OptionId),
            TeamContent c => new OptionAnswer(Pick(c.Options).OptionId),
            DomainContent c => new OptionAnswer(Pick(c.Options).OptionId),
            BetContent c => new BetAnswer(Pick(c.Options).OptionId, rng.Next(101)),
            BlitzContent c => new SwipeAnswer([.. c.Cards.Select(card => new SwipeMark(card.CardId, rng.Next(2) == 0))]),
            _ => throw new InvalidOperationException(kind.ToString()),
        };
    }

    private static void Serialize<T>(T value)
    {
        var json = JsonSerializer.Serialize(value, HacekJson.Options);
        var back = JsonSerializer.Deserialize<T>(json, HacekJson.Options);
        Assert.Equal(json, JsonSerializer.Serialize(back, HacekJson.Options));
    }
}
