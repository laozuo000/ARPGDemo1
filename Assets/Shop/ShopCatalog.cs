using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>商品在当前商店中的物品配置与单价。</summary>
public readonly struct ShopOffer
{
    public ItemDefinition Item { get; }
    public int Price { get; }

    internal ShopOffer(ItemDefinition item, int price)
    {
        Item = item;
        Price = price;
    }
}

public sealed class ShopCatalog
{
    public ItemDefinition Currency { get; }
    public IReadOnlyList<ShopOffer> Offers { get; }

    private ShopCatalog(ItemDefinition currency, ShopOffer[] offers)
    {
        Currency = currency;
        Offers = Array.AsReadOnly(offers);
    }

    public static ShopCatalog Load()
    {
        var currency = Resources.Load<ItemDefinition>("Items/GoldCoin");
        var potion = Resources.Load<ItemDefinition>("Items/HealthPotion");
        var offers = new[]
        {
            LoadTradeGood("WildApple"),
            LoadTradeGood("WheatCake"),
            LoadTradeGood("Herb"),
            LoadTradeGood("Linen"),
            new ShopOffer(potion, 12)
        };
        if (currency == null || currency.Category != ItemCategory.Currency ||
            Array.Exists(offers, offer => offer.Item == null || offer.Price <= 0))
        {
            Debug.LogError("驿站商店无法加载金币或商品，请检查 Resources/Items 内的物品配置。");
            return null;
        }
        return new ShopCatalog(currency, offers);
    }

    private static ShopOffer LoadTradeGood(string name)
    {
        var item = Resources.Load<ShopItemDefinition>("Items/" + name);
        return item == null ? default : new ShopOffer(item, item.UnitPrice);
    }
}
