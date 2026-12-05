// Owner: rounds-scoring.

using Hacek.Api.Features.Game.Domain;

namespace Hacek.Api.Features.Game.Rounds;

public static class Shop
{
    /// <summary>cheapVerify "Levnější ověření", shield "Štít", x2 "Dvojnásobek" with prices from GameOptions.</summary>
    public static IReadOnlyList<ShopItem> Items(GameOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return
        [
            new ShopItem(ShopItemId.CheapVerify, options.PriceCheapVerify, "Levnější ověření"),
            new ShopItem(ShopItemId.Shield, options.PriceShield, "Štít"),
            new ShopItem(ShopItemId.X2, options.PriceX2, "Dvojnásobek"),
        ];
    }

    public static int Price(ShopItemId itemId, GameOptions options) => itemId switch
    {
        ShopItemId.CheapVerify => options.PriceCheapVerify,
        ShopItemId.Shield => options.PriceShield,
        ShopItemId.X2 => options.PriceX2,
        _ => throw Guard.Fail(HubErrorCode.Invalid),
    };

    /// <summary>WrongPhase (not quiz) · ShopClosed (Step ≠ Shop) · NotEnoughPoints (score &lt; price) · Invalid
    /// (cheapVerify already owned). Deducts the price, updates inventory, emits Inventory. Returns the new total.</summary>
    public static BuyResult Buy(RoomContext ctx, PlayerState player, ShopItemId itemId)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(player);
        Guard.Ensure(ctx.State.Phase == Phase.Quiz, HubErrorCode.WrongPhase);
        Guard.Ensure(ctx.State.Quiz.Step == QuizStep.Shop, HubErrorCode.ShopClosed);
        var price = Price(itemId, ctx.Options);
        Guard.Ensure(player.Score >= price, HubErrorCode.NotEnoughPoints);
        Guard.Ensure(!(itemId == ShopItemId.CheapVerify && player.Inventory.CheapVerify), HubErrorCode.Invalid);
        Guard.Ensure(!(itemId == ShopItemId.Shield && player.Inventory.Shields >= ctx.Options.MaxShields), HubErrorCode.Invalid);
        Guard.Ensure(!(itemId == ShopItemId.X2 && player.Inventory.X2 >= ctx.Options.MaxX2), HubErrorCode.Invalid);

        player.Score -= price;
        switch (itemId)
        {
            case ShopItemId.CheapVerify:
                player.Inventory.CheapVerify = true;
                break;
            case ShopItemId.Shield:
                player.Inventory.Shields++;
                break;
            case ShopItemId.X2:
                player.Inventory.X2++;
                break;
        }

        ctx.Out.ToPlayer(player.PlayerId, PlayerEvent.Inventory(player.Inventory.ToContract()));
        return new BuyResult(player.Score);
    }
}
