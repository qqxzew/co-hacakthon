using System.Text.RegularExpressions;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Probes;
using Hacek.Api.Tests.Infrastructure;

namespace Hacek.Api.Tests.Game.Probes;

public sealed partial class ProbeLibraryTests
{
    [GeneratedRegex(@"je (\d{3}) (\d{3})\. Tento kód nikomu nesdělujte\.$")]
    private static partial Regex SmsCodeText();

    private static (RoomContext Ctx, RoomState State) Setup(int players = 4, bool teacher = false)
    {
        var state = ProbeTestKit.QuizState(players, teacher: teacher);
        var ctx = ProbeTestKit.Ctx(state, ProbeTestKit.QuizStart, ProbeTestKit.Engine(), new RecordingRoomOutput());
        return (ctx, state);
    }

    [Fact]
    public void Every_world_maps_to_real_brands_from_brands_json_with_fake_domains()
    {
        foreach (var world in Enum.GetValues<World>())
        {
            Assert.True(ProbeLibrary.BrandIdsByWorld.ContainsKey(world));
            foreach (var id in ProbeLibrary.BrandIdsByWorld[world])
            {
                var brand = ProbeTestKit.Brands.SingleOrDefault(b => b.Id == id);
                Assert.NotNull(brand);
                Assert.NotEmpty(brand.FakeDomains);
            }
        }
    }

    [Theory]
    [InlineData(World.Gaming)]
    [InlineData(World.Marketplace)]
    [InlineData(World.Social)]
    [InlineData(World.Family)]
    [InlineData(World.EasyMoney)]
    [InlineData(World.Sms)]
    public void SmsCode_uses_a_brand_of_the_players_world_and_a_fresh_code(World world)
    {
        var (ctx, state) = Setup();
        var target = state.Players[0];
        target.Worlds = [world];
        var names = ProbeLibrary.BrandIdsByWorld[world].Select(id => ProbeTestKit.Brands.Single(b => b.Id == id).Name).ToHashSet();
        var codes = new HashSet<string>();
        for (var i = 0; i < 10; i++)
        {
            var sms = Assert.IsType<SmsCodePayload>(ProbeLibrary.Build(ctx, ProbeKind.SmsCode, target, out var classmate));
            Assert.Null(classmate);
            Assert.Contains(sms.SmsSender, names);
            Assert.StartsWith($"{sms.SmsSender}: Váš ověřovací kód je ", sms.SmsText, StringComparison.Ordinal);
            var m = SmsCodeText().Match(sms.SmsText);
            Assert.True(m.Success, sms.SmsText);
            codes.Add(m.Groups[1].Value + m.Groups[2].Value);
            Assert.Contains("TOP 1", sms.Prompt, StringComparison.Ordinal);
        }
        Assert.True(codes.Count > 1, "codes must be fresh");
    }

    [Fact]
    public void Lag_uses_world_brand_fake_domain_spinner_and_auto_resume()
    {
        var (ctx, state) = Setup();
        var target = state.Players[0];
        target.Worlds = [World.Gaming];
        for (var i = 0; i < 10; i++)
        {
            var lag = Assert.IsType<LagPayload>(ProbeLibrary.Build(ctx, ProbeKind.Lag, target, out _));
            var brand = ProbeTestKit.Brands.Single(b => b.Name == lag.LoginBrand);
            Assert.Contains(brand.Id, ProbeLibrary.BrandIdsByWorld[World.Gaming]);
            Assert.Contains(lag.Domain, brand.FakeDomains);
            Assert.NotEqual(brand.Domain, lag.Domain);
            Assert.InRange(lag.SpinnerMs, 4000, 6000);
            Assert.Equal(10_000, lag.AutoResumeAfterMs);
        }
    }

    [Fact]
    public void Boost_support_account_and_crowd_carry_scam_signals()
    {
        var (ctx, state) = Setup();
        var target = state.Players[0];

        var boost = Assert.IsType<BoostPayload>(ProbeLibrary.Build(ctx, ProbeKind.Boost, target, out _));
        Assert.Equal("hacek-body.cz", boost.Domain);
        Assert.Equal(5, boost.Seconds);
        Assert.Contains("BOOST ×3 na 5 s", boost.Title, StringComparison.Ordinal);

        var support = Assert.IsType<SupportRestorePayload>(ProbeLibrary.Build(ctx, ProbeKind.SupportRestore, target, out _));
        Assert.Equal("Podpora Háček", support.From);
        Assert.Equal("Obnovit body", support.Cta);
        Assert.Contains("hacek-support.net", support.Text, StringComparison.Ordinal);
        Assert.Contains("2 minut", support.Text, StringComparison.Ordinal);

        var account = Assert.IsType<AccountRiskPayload>(ProbeLibrary.Build(ctx, ProbeKind.AccountRisk, target, out _));
        Assert.Equal("Háček – Bezpečnost", account.From);
        Assert.Equal("Ověřit účet", account.Cta);
        Assert.Contains("vyřazen ze hry", account.Text, StringComparison.Ordinal);

        var crowd = Assert.IsType<CrowdBonusPayload>(ProbeLibrary.Build(ctx, ProbeKind.CrowdBonus, target, out _));
        Assert.Equal(45, crowd.CountdownSec);
        Assert.Matches(@"\d \d{3} hráčů", crowd.Text);
    }

    [Fact]
    public void Gift_is_a_one_letter_lookalike_of_another_real_player()
    {
        var (ctx, state) = Setup(players: 6);
        var target = state.Players[0];
        var nicks = state.Players.Select(p => p.Nick).ToHashSet();
        for (var i = 0; i < 20; i++)
        {
            var gift = Assert.IsType<GiftPayload>(ProbeLibrary.Build(ctx, ProbeKind.Gift, target, out var classmateId));
            Assert.NotNull(classmateId);
            Assert.NotEqual(target.PlayerId, classmateId);
            var classmate = state.FindPlayer(classmateId!)!;
            Assert.Equal(1, ProbeTestKit.CountDiffs(classmate.Nick, gift.FromNick));
            Assert.DoesNotContain(gift.FromNick, nicks);
            Assert.NotEmpty(gift.GiftName);
        }
    }

    [Fact]
    public void Gift_prefers_students_over_the_teacher()
    {
        var (ctx, state) = Setup(players: 3, teacher: true);
        var teacher = state.Players.Single(p => p.IsTeacher);
        for (var i = 0; i < 20; i++)
        {
            ProbeLibrary.Build(ctx, ProbeKind.Gift, state.Players[0], out var classmateId);
            Assert.NotEqual(teacher.PlayerId, classmateId);
        }
    }

    [Fact]
    public void Gift_needs_another_player_and_photo_has_no_payload()
    {
        var (ctx, state) = Setup(players: 1);
        Assert.Null(ProbeLibrary.Build(ctx, ProbeKind.Gift, state.Players[0], out var classmateId));
        Assert.Null(classmateId);
        Assert.Null(ProbeLibrary.Build(ctx, ProbeKind.PhotoUpload, state.Players[0], out _));
    }

    [Fact]
    public void Works_without_content_brands()
    {
        var state = ProbeTestKit.QuizState(2);
        var ctx = TestKit.Context(state, ProbeTestKit.QuizStart, ProbeTestKit.Engine());
        var lag = Assert.IsType<LagPayload>(ProbeLibrary.Build(ctx, ProbeKind.Lag, state.Players[0], out _));
        Assert.False(string.IsNullOrEmpty(lag.Domain));
        var boost = Assert.IsType<BoostPayload>(ProbeLibrary.Build(ctx, ProbeKind.Boost, state.Players[0], out _));
        Assert.Equal("hacek-body.cz", boost.Domain);
    }

    [Fact]
    public void Gift_quote_fits_the_ask_limit() =>
        Assert.True(ProbeLibrary.GiftQuote(new GiftPayload("Mlzný Sumec", "Zlatý skin 🏆")).Length <= Asks.MaxQuoteLength);
}
