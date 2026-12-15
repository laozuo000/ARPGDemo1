using UnityEngine;
using UnityEngine.UI;

public static class GameUI
{
    public static RectTransform Rect(string name, Transform parent)
    {
        var child = new GameObject(name, typeof(RectTransform));
        child.layer = parent.gameObject.layer;
        var rect = (RectTransform)child.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    public static void Stretch(RectTransform r, float left = 0f, float bottom = 0f,
        float right = 0f, float top = 0f)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(left, bottom);
        r.offsetMax = new Vector2(-right, -top);
    }

    public static void Place(RectTransform r, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        r.anchorMin = anchor;
        r.anchorMax = anchor;
        r.pivot = pivot;
        r.sizeDelta = size;
        r.anchoredPosition = position;
    }

    public static Image Image(string name, Transform parent, Color color, bool raycast = false)
    {
        Image image = Rect(name, parent).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }

    public static Text Label(string name, Transform parent, string text, int size, Color color,
        TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        Text label = Rect(name, parent).gameObject.AddComponent<Text>();
        label.font = UIManager.Instance.Font;
        label.fontSize = size;
        label.color = color;
        label.alignment = alignment;
        label.text = text;
        label.raycastTarget = false;
        return label;
    }
}
