using UnityEngine;
using UnityEngine.UI;

internal static class BattleHUDWidgets
{
    internal static readonly Color32 Ivory = new Color32(247, 240, 225, 255);
    internal static readonly Color32 Gold = new Color32(217, 179, 113, 255);
    internal static readonly Color32 Panel = new Color32(18, 21, 23, 222);

    internal static RectTransform Overlay(string name, Transform parent, Color color)
    {
        RectTransform rect = GameUI.Image(name, parent, color, true).rectTransform;
        GameUI.Stretch(rect);
        return rect;
    }

    internal static RectTransform Card(RectTransform overlay, Vector2 size)
    {
        var card = GameUI.Image("Result Card", overlay, new Color32(27, 32, 30, 250)).rectTransform;
        GameUI.Place(card, Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, size);
        TopLine(card);
        return card;
    }

    internal static RectTransform TopLine(RectTransform parent)
    {
        RectTransform line = GameUI.Image("Accent", parent, Gold).rectTransform;
        line.anchorMin = Vector2.up;
        line.anchorMax = Vector2.one;
        line.offsetMin = new Vector2(0, -2);
        line.offsetMax = Vector2.zero;
        return line;
    }

    internal static Button Button(string name, RectTransform parent, string label, float x, float width, bool primary)
    {
        var background = GameUI.Image(name, parent, Color.white, true);
        GameUI.Place(background.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0),
            new Vector2(x, 35), new Vector2(width, 36));
        var button = background.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        var colors = button.colors;
        colors.normalColor = primary ? new Color32(219, 188, 133, 255) : new Color32(58, 62, 57, 255);
        colors.highlightedColor = primary ? new Color32(249, 221, 171, 255) : new Color32(78, 83, 76, 255);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = primary ? new Color32(190, 158, 106, 255) : new Color32(49, 52, 46, 255);
        button.colors = colors;
        var text = GameUI.Label("Label", background.transform, label, 16,
            primary ? new Color32(30, 27, 23, 255) : Ivory, TextAnchor.MiddleCenter);
        GameUI.Stretch(text.rectTransform);
        return button;
    }

    internal static void Remove(RectTransform rect)
    {
        if (rect == null) return;
        rect.gameObject.SetActive(false);
        Object.Destroy(rect.gameObject);
    }
}
