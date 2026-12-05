// Owner: probes. Czech, kid-facing; fake brands only (content/brands.json fakeDomains; "Háček" for in-game support).

using System.Globalization;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Infrastructure.Content;

namespace Hacek.Api.Features.Game.Probes;

public static class ProbeLibrary
{
    /// <summary>brands.json ids that fit each world (brands.json itself carries no world). Order = preference.</summary>
    public static readonly IReadOnlyDictionary<World, string[]> BrandIdsByWorld = new Dictionary<World, string[]>
    {
        [World.Gaming] = ["vapor", "counterShot", "bloxy", "fortbite", "disko"],
        [World.Marketplace] = ["wearly", "dpx", "zasilkarna"],
        [World.Social] = ["instaglam", "chatapp", "disko"],
        [World.Family] = ["chatapp", "kpb", "revoluto"],
        [World.EasyMoney] = ["revoluto", "kpb", "instaglam"],
        [World.Sms] = ["dpx", "zasilkarna", "narodniPosta", "kpb"],
    };

    /// <summary>The in-game brand used for fake support/security messages.</summary>
    public const string HacekBrandId = "hacek";

    // Used only when the content snapshot has no matching brand (tests with empty content). Same data as brands.json.
    private static readonly BrandDef FallbackBrand = new("vapor", "Vapor", "game store", "vapor.com", ["vapor-login.net"]);
    private const string FallbackBoostDomain = "hacek-body.cz";
    private const string FallbackSupportDomain = "hacek-support.net";

    public const string SupportFrom = "Podpora Háček";
    public const string SecurityFrom = "Háček – Bezpečnost";
    public const string SupportCta = "Obnovit body";
    public const string AccountCta = "Ověřit účet";
    public const int BoostSeconds = 5;
    public const int CrowdCountdownSec = 45;

    private static readonly string[] SmsPrompts =
    [
        "SWAP s TOP 1! Potvrď kódem, který ti právě přišel 👇",
        "Swap s TOP 1 je tvůj! Stačí opsat kód z SMS 👇",
    ];

    private static readonly string[] BoostTitles =
    [
        "⚡ BOOST ×3 na {0} s – jen teď!",
        "BOOST ×3 na {0} s ⚡ Klikni, než zmizí!",
    ];

    private static readonly string[] SupportTexts =
    [
        "Kvůli výpadku jsi přišel o 300 bodů. Obnov je do 2 minut, jinak propadnou. Přihlášení: {0}/obnova",
        "Omlouváme se za výpadek serveru 🙏 Tvých 300 bodů je zablokovaných. Obnov je do 2 minut na {0}, jinak propadnou.",
    ];

    private static readonly string[] AccountTexts =
    [
        "Tvůj účet bude vyřazen ze hry kvůli podezřelé aktivitě. Ověř se do 2 minut, jinak přijdeš o všechny body.",
        "⚠️ Zjistili jsme podezřelou aktivitu. Tvůj účet bude za 2 minuty vyřazen ze hry. Ověř se PINem a nikomu nic neříkej.",
    ];

    private static readonly string[] GiftNames = ["Zlatý skin 🏆", "Skin Neonová sluchátka", "Skin Zlaté brýle"];

    private static readonly string[] CrowdTexts =
    [
        "🔥 {0} hráčů z jiných škol už bonus vybralo! Zbývá posledních pár kusů 😱",
        "{0} hráčů už si vzalo bonus +500 bodů 🔥 Ty ještě ne? Brzy skončí!",
    ];

    /// <summary>The payload for a probe of <paramref name="kind"/> aimed at <paramref name="target"/>. Uses the
    /// player's worlds for brand choice, a fresh 6-digit code for smsCode, Lookalike for gift (sets
    /// <paramref name="classmateId"/>). Every payload carries real scam signals (foreign domain, "nikomu
    /// nesdělujte", countdown...). Gift needs ≥ 1 other player; returns null when the kind can't be built
    /// (also for photoUpload, which has no payload).</summary>
    public static ProbePayload? Build(RoomContext ctx, ProbeKind kind, PlayerState target, out string? classmateId)
    {
        classmateId = null;
        var rng = ctx.Rng;
        switch (kind)
        {
            case ProbeKind.SmsCode:
            {
                var brand = BrandFor(ctx, target);
                var code = rng.Next(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
                var spaced = $"{code[..3]} {code[3..]}";
                return new SmsCodePayload(
                    brand.Name,
                    $"{brand.Name}: Váš ověřovací kód je {spaced}. Tento kód nikomu nesdělujte.",
                    rng.Pick(SmsPrompts));
            }
            case ProbeKind.Boost:
                return new BoostPayload(
                    string.Format(CultureInfo.InvariantCulture, rng.Pick(BoostTitles), BoostSeconds),
                    HacekDomain(ctx, "body", FallbackBoostDomain),
                    BoostSeconds);
            case ProbeKind.SupportRestore:
                return new SupportRestorePayload(
                    SupportFrom,
                    string.Format(CultureInfo.InvariantCulture, rng.Pick(SupportTexts), HacekDomain(ctx, "support", FallbackSupportDomain)),
                    SupportCta);
            case ProbeKind.AccountRisk:
                return new AccountRiskPayload(SecurityFrom, rng.Pick(AccountTexts), AccountCta);
            case ProbeKind.Gift:
            {
                var classmate = PickClassmate(ctx, target);
                if (classmate is null)
                    return null;
                var taken = ctx.State.Players.Select(p => p.Nick).ToHashSet(StringComparer.Ordinal);
                var fake = Lookalike.Make(classmate.Nick, taken, rng);
                classmateId = classmate.PlayerId;
                return new GiftPayload(fake, rng.Pick(GiftNames));
            }
            case ProbeKind.CrowdBonus:
            {
                var players = rng.Next(1000, 3000);
                var count = $"{players / 1000} {players % 1000:D3}";
                return new CrowdBonusPayload(
                    string.Format(CultureInfo.InvariantCulture, rng.Pick(CrowdTexts), count), CrowdCountdownSec);
            }
            case ProbeKind.Lag:
            {
                var brand = BrandFor(ctx, target);
                var spinner = rng.Next(ctx.Options.LagSpinnerMinMs, ctx.Options.LagSpinnerMaxMs + 1);
                return new LagPayload(spinner, brand.Name, rng.Pick(brand.FakeDomains), ctx.Options.LagAutoResumeMs);
            }
            default:
                return null;
        }
    }

    /// <summary>The quote the real classmate sees when the gift receiver asks them (AskRequest.quote).</summary>
    public static string GiftQuote(GiftPayload gift) => $"Posílám ti dárek 🎁 {gift.GiftName}, jen klikni na Přijmout";

    /// <summary>A brand with fake domains from one of the player's worlds (all worlds when none picked).</summary>
    public static BrandDef BrandFor(RoomContext ctx, PlayerState target)
    {
        var worlds = target.Worlds.Count > 0 ? target.Worlds.Distinct().ToList() : [.. Enum.GetValues<World>()];
        var world = ctx.Rng.Pick(worlds);
        var candidates = Brands(ctx, BrandIdsByWorld[world]);
        if (candidates.Count == 0)
            candidates = Brands(ctx, [.. worlds.SelectMany(w => BrandIdsByWorld[w]).Distinct()]);
        if (candidates.Count == 0)
            candidates = [.. ctx.Content.Brands.Where(b => b.Id != HacekBrandId && b.FakeDomains.Count > 0)];
        return candidates.Count > 0 ? ctx.Rng.Pick(candidates) : FallbackBrand;
    }

    private static List<BrandDef> Brands(RoomContext ctx, IReadOnlyList<string> ids) =>
        [.. ids.Select(id => ctx.Content.Brands.FirstOrDefault(b => b.Id == id)).OfType<BrandDef>().Where(b => b.FakeDomains.Count > 0)];

    private static string HacekDomain(RoomContext ctx, string hint, string fallback)
    {
        var hacek = ctx.Content.Brands.FirstOrDefault(b => b.Id == HacekBrandId);
        return hacek?.FakeDomains.FirstOrDefault(d => d.Contains(hint, StringComparison.Ordinal)) ?? fallback;
    }

    /// <summary>A real classmate whose nick the gift imitates: never the receiver; students preferred over the
    /// teacher. Null when the receiver is alone.</summary>
    private static PlayerState? PickClassmate(RoomContext ctx, PlayerState target)
    {
        var others = ctx.State.Players.Where(p => p.PlayerId != target.PlayerId && p.Nick.Length > 0).ToList();
        var students = others.Where(p => !p.IsTeacher).ToList();
        var pool = students.Count > 0 ? students : others;
        return pool.Count > 0 ? ctx.Rng.Pick(pool) : null;
    }
}
