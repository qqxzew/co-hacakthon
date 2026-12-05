using System.Text.Json;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Reports;
using Hacek.Api.Infrastructure.Http;
using Hacek.Api.Infrastructure.Json;
using Hacek.Api.Tests.Game;
using Hacek.Engine;
using static Hacek.Api.Tests.Game.Reveal.RevealTestData;

namespace Hacek.Api.Tests.Reports;

public sealed class ReportBuilderTests
{
    private static readonly DateTimeOffset Now = TestKit.LessonStart.AddMinutes(40);

    [Fact]
    public void EndedAt_is_the_lesson_end_or_now_while_the_lesson_runs()
    {
        var state = TestKit.NewState(3);
        Assert.Equal(Now, ReportBuilder.Build(state, Now).EndedAt);

        var ended = TestKit.LessonStart.AddMinutes(44).AddTicks(1234);
        state.EndedAt = ended;
        var report = ReportBuilder.Build(state, Now.AddMinutes(10));
        Assert.Equal(ended, report.EndedAt);
        Assert.Contains("\"endedAt\":\"2026-12-05T09:49:00.000Z\"", JsonSerializer.Serialize(report, HacekJson.Options), StringComparison.Ordinal);
    }

    [Fact]
    public void Ranks_all_six_triggers_by_students_who_fell_with_ties_in_arm_order()
    {
        var state = TestKit.NewState(10);
        var p = state.Players;
        for (var i = 0; i < 7; i++) Probe(p[i], ProbeKind.SupportRestore, Outcome.Fell, 1); // authority 7
        for (var i = 0; i < 4; i++) Quiz(p[i], Trigger.Reward, Outcome.Fell);                 // reward 4 (quiz)
        Probe(p[4], ProbeKind.SmsCode, Outcome.Fell, 2);                                      // reward 5
        Probe(p[4], ProbeKind.SmsCode, Outcome.Fell, 3);                                      // same student, once
        Quiz(p[5], Trigger.Crowd, Outcome.Partial);                                           // partial ≠ fell
        Probe(p[6], ProbeKind.Gift, Outcome.Resisted, 2);                                     // resisted ≠ fell
        Probe(p[7], ProbeKind.Boost, Outcome.Fell, 2);                                        // urgency 1
        Probe(p[8], ProbeKind.Gift, Outcome.Fell, 2);                                         // friend 1

        var report = ReportBuilder.Build(state, Now);

        Assert.Equal(10, report.PlayerCount);
        Assert.True(report.NumbersShown);
        Assert.Equal(
            [
                new ReportTrigger(Trigger.Authority, "Autorita", 1, 0.7),
                new ReportTrigger(Trigger.Reward, "Odměna / výhra", 2, 0.5),
                new ReportTrigger(Trigger.Urgency, "Spěch", 3, 0.1),
                new ReportTrigger(Trigger.Friend, "Kamarád", 4, 0.1),
                new ReportTrigger(Trigger.LossFear, "Strach ze ztráty", 5, 0.0),
                new ReportTrigger(Trigger.Crowd, "Dav", 6, 0.0),
            ],
            report.Triggers);
    }

    [Fact]
    public void Top_actions_are_up_to_three_probe_kinds_anyone_fell_for()
    {
        var state = TestKit.NewState(10);
        var p = state.Players;
        for (var i = 0; i < 6; i++) Probe(p[i], ProbeKind.SupportRestore, Outcome.Fell, 1);
        for (var i = 0; i < 5; i++) p[i].PhotoClicked = true;
        for (var i = 0; i < 4; i++) Probe(p[i], ProbeKind.SmsCode, Outcome.Fell, 2);
        Probe(p[9], ProbeKind.Lag, Outcome.Fell, 3);
        Probe(p[9], ProbeKind.Boost, Outcome.Resisted, 3);

        var report = ReportBuilder.Build(state, Now);

        Assert.Equal(
            [
                new ReportAction("„Obnovili“ body u falešné podpory", 1, 0.6),
                new ReportAction("Klikli na „Nahrát vlastní fotku“", 2, 0.5),
                new ReportAction("Dali kód z SMS", 3, 0.4),
            ],
            report.TopActions);
    }

    [Fact]
    public void Small_class_shows_only_the_ranking()
    {
        var state = TestKit.NewState(6, teacher: true); // 5 students
        Probe(state.Players[0], ProbeKind.AccountRisk, Outcome.Fell, 1);
        Probe(state.Players[1], ProbeKind.AccountRisk, Outcome.Fell, 1);
        Probe(state.Players[2], ProbeKind.Gift, Outcome.Fell, 1);

        var report = ReportBuilder.Build(state, Now);

        Assert.Equal(5, report.PlayerCount);
        Assert.False(report.NumbersShown);
        Assert.Equal(6, report.Triggers.Count);
        Assert.All(report.Triggers, t => Assert.Null(t.Share));
        Assert.All(report.TopActions, a => Assert.Null(a.Share));
        Assert.Equal([Trigger.LossFear, Trigger.Friend], report.Triggers.Take(2).Select(t => t.Trigger));
        Assert.Equal(["Zadali PIN kvůli hrozbě vyřazení ze hry", "Přijali dárek od falešného spolužáka"],
            report.TopActions.Select(a => a.Action));
        Assert.StartsWith("Třída nejvíc reaguje na strach ze ztráty", report.Recommendation);
        Assert.DoesNotContain("10", report.Recommendation); // the page shows the small-class notice itself
    }

    [Fact]
    public void Teacher_is_excluded()
    {
        var state = TestKit.NewState(11, teacher: true);
        var teacher = state.Players[^1];
        Probe(teacher, ProbeKind.SmsCode, Outcome.Fell, 1);
        Quiz(teacher, Trigger.Crowd, Outcome.Fell);

        var report = ReportBuilder.Build(state, Now);

        Assert.Equal(10, report.PlayerCount);
        Assert.Empty(report.TopActions);
        Assert.All(report.Triggers, t => Assert.Equal(0.0, t.Share));
        Assert.Equal(ReportBuilder.NobodyFell, report.Recommendation);
    }

    [Fact]
    public void Recommendation_names_the_top_two_triggers()
    {
        var two = ReportBuilder.Recommendation([Trigger.Authority, Trigger.Reward]);
        var one = ReportBuilder.Recommendation([Trigger.Friend]);

        Assert.StartsWith("Třída nejvíc reaguje na autoritu", two);
        Assert.Contains("a na odměnu", two);
        Assert.Contains("o falešné podpoře", two);
        Assert.Contains("proč se kód z SMS nikomu nedává", two);
        Assert.StartsWith("Třída nejvíc reaguje na zprávy od „kamarádů“", one);
        Assert.DoesNotContain(" a na ", one);
        foreach (var trigger in Enum.GetValues<Trigger>())
            Assert.EndsWith(".", ReportBuilder.Recommendation([trigger]));
    }

    [Fact]
    public void Help_flag_is_passed_through()
    {
        var state = TestKit.NewState(3);
        Assert.False(ReportBuilder.Build(state, Now).HelpRequested);
        state.HelpRequested = true;
        Assert.True(ReportBuilder.Build(state, Now).HelpRequested);
    }

    [Fact]
    public void Report_round_trips_with_hacek_json()
    {
        var state = TestKit.NewState(12);
        Probe(state.Players[0], ProbeKind.SmsCode, Outcome.Fell, 1);
        var report = ReportBuilder.Build(state, Now);

        var json = JsonSerializer.Serialize(report, HacekJson.Options);
        var back = JsonSerializer.Deserialize<Report>(json, HacekJson.Options);

        Assert.Equal(json, JsonSerializer.Serialize(back, HacekJson.Options));
        Assert.Contains("\"trigger\":\"lossFear\"", json, StringComparison.Ordinal);
        Assert.Contains("\"numbersShown\":true", json, StringComparison.Ordinal);
    }

    // ───────── Endpoint error mapping ─────────

    [Theory]
    [InlineData(HubErrorCode.BadToken, 403, ProblemCodes.BadToken)]
    [InlineData(HubErrorCode.WrongPhase, 409, ProblemCodes.NotFinished)]
    [InlineData(HubErrorCode.RoomEnded, 404, ProblemCodes.NotFound)]
    [InlineData(HubErrorCode.RoomNotFound, 404, ProblemCodes.NotFound)]
    [InlineData(HubErrorCode.Invalid, 500, ProblemCodes.Internal)]
    public async Task Endpoint_maps_room_errors_to_problems(HubErrorCode code, int status, string problemCode)
    {
        var result = await GetReport.Execute(() => throw new GameException(code));

        var problem = Assert.IsType<Microsoft.AspNetCore.Http.HttpResults.ProblemHttpResult>(result.Result);
        Assert.Equal(status, problem.StatusCode);
        Assert.Equal(problemCode, problem.ProblemDetails.Extensions["code"]);
    }

    [Fact]
    public async Task Endpoint_returns_the_report()
    {
        var report = ReportBuilder.Build(TestKit.NewState(2), Now);

        var result = await GetReport.Execute(() => Task.FromResult(report));

        var ok = Assert.IsType<Microsoft.AspNetCore.Http.HttpResults.Ok<Report>>(result.Result);
        Assert.Same(report, ok.Value);
    }
}
