using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>复用确认框与加载遮罩，暂停期间也能操作。下层按钮同时屏蔽指针和键盘提交。</summary>
internal sealed class SceneTransitionView
{
    private static readonly Vector2 Center = new(.5f, .5f);
    private readonly UIManager ui;
    private readonly RectTransform prompt;
    private readonly Text heading;
    private readonly Text message;
    private readonly Button accept;
    private readonly Button cancel;
    private readonly RectTransform loading;
    private readonly RectTransform fill;
    private readonly Text title;
    private readonly Text hint;
    private CanvasGroup blocked;

    internal SceneTransitionView(UIManager ui, Action onConfirm, Action onCancel)
    {
        this.ui = ui;
        prompt = BattleHUDWidgets.Overlay("scene-confirmation", ui.transform, new Color32(4, 13, 15, 188));
        var card = BattleHUDWidgets.Card(prompt, new Vector2(482, 213));
        heading = Label(card, "prompt-title", 53, 26, BattleHUDWidgets.Gold);
        heading.fontStyle = FontStyle.Bold;
        message = Label(card, "prompt-text", 6, 16, BattleHUDWidgets.Ivory);
        accept = BattleHUDWidgets.Button("new-confirm", card, "", 74, 136, true);
        cancel = BattleHUDWidgets.Button("new-cancel", card, "取消", -74, 136, false);
        accept.onClick.AddListener(() => onConfirm());
        cancel.onClick.AddListener(() => onCancel());
        prompt.gameObject.SetActive(false);

        loading = BattleHUDWidgets.Overlay("scene-loading", ui.transform, new Color32(12, 32, 33, 253));
        title = Label(loading, "load-title", 38, 32, BattleHUDWidgets.Ivory);
        title.fontStyle = FontStyle.Bold;
        var track = GameUI.Image("load-track", loading, new Color32(55, 72, 64, 255)).rectTransform;
        GameUI.Place(track, Center, Center, new Vector2(0, -7), new Vector2(426, 4));
        fill = GameUI.Image("load-fill", track, BattleHUDWidgets.Gold).rectTransform;
        GameUI.Stretch(fill);
        hint = Label(loading, "load-hint", -47, 16, BattleHUDWidgets.Gold);
        loading.gameObject.SetActive(false);
    }

    private static Text Label(RectTransform parent, string name, int y, int size, Color32 color)
    {
        var text = GameUI.Label(name, parent, "", size, color, TextAnchor.MiddleCenter);
        GameUI.Place(text.rectTransform, Center, Center, new Vector2(0, y), new Vector2(458, 48));
        return text;
    }

    internal void ShowPrompt(string caption, string body, string action)
    {
        heading.text = caption;
        message.text = body;
        bool choice = action != null;
        accept.gameObject.SetActive(choice);
        if (choice) accept.GetComponentInChildren<Text>(true).text = action;
        cancel.GetComponentInChildren<Text>(true).text = choice ? "取消" : "返回";
        ((RectTransform)cancel.transform).anchoredPosition = new Vector2(choice ? -74 : 0, 35);
        Show(prompt);
    }

    internal void ShowLoading(string caption, bool enteringWorld)
    {
        title.text = caption;
        hint.text = enteringWorld ? "按鼠标中键锁定敌人，按空格闪避攻击。" : "";
        SetProgress(0f);
        Show(loading);
    }

    internal void SetProgress(float value) => fill.anchorMax = new Vector2(Mathf.Clamp01(value), 1);

    private void Show(RectTransform overlay)
    {
        RectTransform layer = ui.LayerFor(ui.ActiveScreen);
        if (layer != null)
        {
            if (!layer.TryGetComponent(out blocked)) blocked = layer.gameObject.AddComponent<CanvasGroup>();
            blocked.interactable = false;
        }
        EventSystem.current?.SetSelectedGameObject(null);
        overlay.SetAsLastSibling();
        overlay.gameObject.SetActive(true);
    }

    internal void Hide()
    {
        loading.gameObject.SetActive(false);
        prompt.gameObject.SetActive(false);
        if (blocked != null) blocked.interactable = true;
        blocked = null;
    }
}
