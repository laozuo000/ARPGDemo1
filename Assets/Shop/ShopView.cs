using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>展示商品与背包余额。按钮只发出购买或关闭请求。</summary>
public sealed class ShopView : IDisposable
{
    private static readonly Color32 Ivory = new Color32(246, 237, 216, 255);
    private static readonly Color32 Gold = new Color32(236, 197, 126, 255);
    private static readonly Color32 Muted = new Color32(199, 186, 160, 255);
    private static readonly Color32 Warning = new Color32(255, 158, 112, 255);

    private readonly ShopCatalog catalog;
    private readonly RectTransform overlay;
    private readonly Text coins;
    private readonly Text feedback;
    private readonly Text[] amounts;
    private readonly Text[] prices;

    public ShopView(RectTransform parent, ShopCatalog catalog)
    {
        this.catalog = catalog;
        overlay = GameUI.Image("shop", parent, new Color32(14, 12, 9, 160), true).rectTransform;
        GameUI.Stretch(overlay);
        var panel = GameUI.Image("Shop Panel", overlay, new Color32(39, 33, 26, 253)).rectTransform;
        GameUI.Place(panel, Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, new Vector2(788, 566));
        Box("Gold Trim", panel, Gold, 0, 0, 788, 3);
        var title = Label("shop-title", panel, "驿站商店", 28, Gold, 28, 16, 292, 40);
        title.fontStyle = FontStyle.Bold;
        Icon("Currency", panel, catalog.Currency.Icon, 484, 21, 30);
        coins = Label("shop-coins", panel, "", 18, Gold, 523, 17, 122, 38);
        var close = ActionButton("shop-close", panel, "关闭  Esc", 657, 18, 103, false);
        close.onClick.AddListener(RequestClose);

        Box("Header Divider", panel, new Color32(106, 86, 57, 255), 26, 69, 736, 1);
        Label("Goods", panel, "商品", 14, Muted, 42, 74, 150, 27);
        Label("Price", panel, "单价", 14, Muted, 433, 74, 96, 27, TextAnchor.MiddleCenter);
        Label("Owned", panel, "持有", 14, Muted, 538, 74, 84, 27, TextAnchor.MiddleCenter);

        amounts = new Text[catalog.Offers.Count];
        prices = new Text[catalog.Offers.Count];
        for (int i = 0; i < catalog.Offers.Count; i++)
            CreateRow(panel, i, catalog.Offers[i]);

        feedback = Label("shop-feedback", panel, "", 16, Ivory, 28, 509, 732, 42, TextAnchor.MiddleCenter);
    }

    private void CreateRow(RectTransform panel, int index, ShopOffer offer)
    {
        RectTransform row = Box($"shop-row-{index}", panel, new Color32(54, 46, 36, 255), 26, 105 + index * 80, 736, 74);
        Box("Icon Well", row, new Color32(32, 27, 21, 255), 12, 9, 56, 56);
        Icon($"shop-icon-{index}", row, offer.Item.Icon, 16, 13, 48);
        var name = Label($"shop-name-{index}", row, offer.Item.DisplayName, 18, Ivory, 83, 10, 315, 26);
        name.fontStyle = FontStyle.Bold;
        string description = offer.Item.HealAmount > 0
            ? $"使用后最多恢复 {offer.Item.HealAmount} 点生命。"
            : offer.Item.Description;
        Label($"shop-description-{index}", row, description, 14, Muted, 83, 36, 318, 30);
        prices[index] = Label($"shop-price-{index}", row, $"{offer.Price} 金币", 16, Gold,
            407, 18, 96, 38, TextAnchor.MiddleCenter);
        amounts[index] = Label($"shop-owned-{index}", row, "", 16, Ivory, 512, 18, 84, 38, TextAnchor.MiddleCenter);
        var buy = ActionButton($"shop-buy-{index}", row, "购买", 617, 19, 103, true);
        buy.onClick.AddListener(() => EventCenter.Instance.EventTriggerFrom(this, E_EventType.ShopBuyRequested, index));
    }

    public void Refresh(ItemContainer backpack)
    {
        int balance = backpack.CountOf(catalog.Currency);
        coins.text = $"{balance} 金币";
        for (int i = 0; i < catalog.Offers.Count; i++)
        {
            ShopOffer offer = catalog.Offers[i];
            amounts[i].text = backpack.CountOf(offer.Item).ToString();
            prices[i].color = balance < offer.Price ? Warning : Gold;
        }
    }

    public void ShowFeedback(string message, bool warning)
    {
        feedback.color = warning ? Warning : Ivory;
        feedback.text = message;
    }

    private void RequestClose() => EventCenter.Instance.EventTriggerFrom(this, E_EventType.ShopCloseRequested);

    private static RectTransform Box(string name, Transform parent, Color color, float x, float y, float width, float height)
    {
        var rect = GameUI.Image(name, parent, color).rectTransform;
        GameUI.Place(rect, Vector2.up, Vector2.up, new Vector2(x, -y), new Vector2(width, height));
        return rect;
    }

    private static Text Label(string name, Transform parent, string text, int size, Color color,
        float x, float y, float width, float height, TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        var label = GameUI.Label(name, parent, text, size, color, alignment);
        GameUI.Place(label.rectTransform, Vector2.up, Vector2.up, new Vector2(x, -y), new Vector2(width, height));
        return label;
    }

    private static void Icon(string name, Transform parent, Sprite sprite, float x, float y, float size)
    {
        var image = GameUI.Image(name, parent, Color.white);
        image.sprite = sprite;
        image.preserveAspect = true;
        image.enabled = sprite != null;
        GameUI.Place(image.rectTransform, Vector2.up, Vector2.up, new Vector2(x, -y), new Vector2(size, size));
    }

    private static Button ActionButton(string name, Transform parent, string text, float x, float y, float width, bool primary)
    {
        var image = GameUI.Image(name, parent, Color.white, true);
        GameUI.Place(image.rectTransform, Vector2.up, Vector2.up, new Vector2(x, -y), new Vector2(width, 36));
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = primary ? new Color32(219, 184, 123, 255) : new Color32(74, 63, 49, 255);
        colors.highlightedColor = primary ? new Color32(249, 221, 171, 255) : new Color32(103, 87, 68, 255);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = primary ? new Color32(187, 151, 93, 255) : new Color32(59, 49, 39, 255);
        button.colors = colors;
        var label = GameUI.Label("Label", image.transform, text, 16,
            primary ? new Color32(45, 33, 17, 255) : Ivory, TextAnchor.MiddleCenter);
        GameUI.Stretch(label.rectTransform);
        return button;
    }

    public void Dispose()
    {
        if (overlay == null) return;
        overlay.gameObject.SetActive(false);
        UnityEngine.Object.Destroy(overlay.gameObject);
    }
}
