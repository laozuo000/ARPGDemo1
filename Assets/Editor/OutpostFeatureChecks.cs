using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>使用临时背包验证交易，不读写玩家进度或本机显示设置。</summary>
public static class OutpostFeatureChecks
{
    [MenuItem("ARPG/检查主菜单与商店")]
    public static void Run()
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        Require(scenes.Length >= 2 && scenes[0] == "Assets/Scenes/MainMenu.unity" &&
                scenes[1] == "Assets/Scenes/SampleScene.unity", "构建场景顺序不正确");
        foreach (string path in scenes.Take(2))
            Require(AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null, "场景不存在 " + path);

        var catalog = ShopCatalog.Load();
        Require(catalog != null && catalog.Offers.Count == 5, "货架应当包含五种商品");
        var currency = catalog.Currency;
        var ids = new HashSet<string> { currency.ItemId };
        foreach (var offer in catalog.Offers)
        {
            Require(!string.IsNullOrEmpty(offer.Item.ItemId) && ids.Add(offer.Item.ItemId), "商品编号为空或重复");
            var bag = new ItemContainer(2);
            Require(bag.TryAdd(currency, offer.Price + 1), "无法准备测试金币");
            int notifications = 0;
            void Changed(ItemContainer _) => notifications++;
            EventCenter.Instance.AddEventListener<ItemContainer>(E_EventType.InventoryChanged, Changed, bag);
            try
            {
                Require(bag.TryPurchase(currency, offer.Price, offer.Item), "购买失败 " + offer.Item.DisplayName);
                Require(bag.CountOf(currency) == 1 && bag.CountOf(offer.Item) == 1 &&
                        notifications == 1, "结算数量或通知次数错误");
                Require(!bag.TryPurchase(currency, offer.Price, offer.Item) &&
                        bag.CountOf(currency) == 1 && bag.CountOf(offer.Item) == 1 &&
                        notifications == 1, "余额不足时背包发生变化");
            }
            finally
            {
                EventCenter.Instance.RemoveEventListener<ItemContainer>(E_EventType.InventoryChanged, Changed, bag);
            }
        }

        var first = catalog.Offers[0];
        var full = new ItemContainer(1);
        Require(full.TryAdd(currency, first.Price + 1), "无法准备单格背包");
        Require(!full.TryPurchase(currency, first.Price, first.Item) &&
                full.CountOf(currency) == first.Price + 1 && full.CountOf(first.Item) == 0, "满包时发生扣款");
        Require(full.TryRemove(currency, 1) && full.TryPurchase(currency, first.Price, first.Item) &&
                full.CountOf(currency) == 0 && full.CountOf(first.Item) == 1, "未复用刚好付清的金币格");
        Debug.Log("主菜单场景顺序、五种商品、背包结算与事件检查通过。");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
