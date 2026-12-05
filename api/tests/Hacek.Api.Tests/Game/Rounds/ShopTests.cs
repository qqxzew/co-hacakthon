using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Rounds;

namespace Hacek.Api.Tests.Game.Rounds;

public class ShopTests
{
    private static HubErrorCode Code(Action act) => Assert.Throws<GameException>(act).Code;

    private static RoundHarness OpenShop(int score = 1000)
    {
        var h = new RoundHarness(1);
        h.State.Quiz.Step = QuizStep.Shop;
        h.P(1).Score = score;
        return h;
    }

    [Fact]
    public void Items_have_czech_names_and_configured_prices()
    {
        Assert.Equal(
            new[]
            {
                new ShopItem(ShopItemId.CheapVerify, 1200, "Levnější ověření"),
                new ShopItem(ShopItemId.Shield, 1500, "Štít"),
                new ShopItem(ShopItemId.X2, 2000, "Dvojnásobek"),
            },
            Shop.Items(new GameOptions()));
        Assert.Equal(999, Shop.Items(new GameOptions { PriceShield = 999 })[1].Price);
    }

    [Fact]
    public void Buying_deducts_the_price_and_sends_the_inventory()
    {
        var h = OpenShop(5000);
        Assert.Equal(new BuyResult(3500), Shop.Buy(h.Ctx(), h.P(1), ShopItemId.Shield));
        Assert.Equal(new BuyResult(1500), Shop.Buy(h.Ctx(), h.P(1), ShopItemId.X2));
        Assert.Equal(new BuyResult(300), Shop.Buy(h.Ctx(), h.P(1), ShopItemId.CheapVerify));
        Assert.Equal(new Inventory(1, 1, true), h.P(1).Inventory.ToContract());
        Assert.Equal(
            new[] { new Inventory(1, 0, false), new Inventory(1, 1, false), new Inventory(1, 1, true) },
            h.Out.Payloads<Inventory>(h.PlayerEvents(1, "Inventory")));
    }

    [Fact]
    public void Errors_in_order()
    {
        var h = OpenShop(100);
        h.State.Phase = Phase.Reveal;
        Assert.Equal(HubErrorCode.WrongPhase, Code(() => Shop.Buy(h.Ctx(), h.P(1), ShopItemId.Shield)));
        h.State.Phase = Phase.Quiz;
        h.State.Quiz.Step = QuizStep.Gap;
        Assert.Equal(HubErrorCode.ShopClosed, Code(() => Shop.Buy(h.Ctx(), h.P(1), ShopItemId.Shield)));
        h.State.Quiz.Step = QuizStep.Shop;
        Assert.Equal(HubErrorCode.NotEnoughPoints, Code(() => Shop.Buy(h.Ctx(), h.P(1), ShopItemId.Shield)));

        h.P(1).Inventory.CheapVerify = true;
        Assert.Equal(HubErrorCode.NotEnoughPoints, Code(() => Shop.Buy(h.Ctx(), h.P(1), ShopItemId.CheapVerify)));
        h.P(1).Score = 5000;
        Assert.Equal(HubErrorCode.Invalid, Code(() => Shop.Buy(h.Ctx(), h.P(1), ShopItemId.CheapVerify)));
        Assert.Equal(5000, h.P(1).Score);
        Assert.Empty(h.Out.Log);
    }

    [Fact]
    public void Several_shields_and_x2_can_be_stacked_up_to_cap()
    {
        var h = OpenShop(10000);
        Shop.Buy(h.Ctx(), h.P(1), ShopItemId.Shield);
        Shop.Buy(h.Ctx(), h.P(1), ShopItemId.Shield);
        Assert.Equal(HubErrorCode.Invalid, Code(() => Shop.Buy(h.Ctx(), h.P(1), ShopItemId.Shield)));
        Shop.Buy(h.Ctx(), h.P(1), ShopItemId.X2);
        Shop.Buy(h.Ctx(), h.P(1), ShopItemId.X2);
        Assert.Equal(HubErrorCode.Invalid, Code(() => Shop.Buy(h.Ctx(), h.P(1), ShopItemId.X2)));
        Assert.Equal(new Inventory(2, 2, false), h.P(1).Inventory.ToContract());
        Assert.Equal(10000 - 3000 - 4000, h.P(1).Score);
    }

    [Fact]
    public void Cheap_verify_lowers_the_verify_cost()
    {
        var h = new RoundHarness(2);
        h.P(1).Inventory.CheapVerify = true;
        var round = h.Start(RoundKind.TapFlag, RoundMode.Common);
        Assert.Equal(1000, RoundViews.StartedPlayer(round, h.P(1), h.Options).VerifyCostMs);
        Assert.Equal(3000, RoundViews.StartedPlayer(round, h.P(2), h.Options).VerifyCostMs);
    }
}
