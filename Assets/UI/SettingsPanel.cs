using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>显示配置保留在面板内，按应用才提交。音量在拖动时即可试听。</summary>
public sealed class SettingsPanel
{
    private static readonly Color Gold = new Color32(229, 195, 135, 255);
    private static readonly Color Ivory = new Color32(246, 237, 215, 255);
    private static readonly Color Brown = new Color32(44, 33, 25, 255);
    private static readonly Color Control = new Color32(80, 62, 45, 255);
    private static readonly Color Rule = new Color32(119, 93, 63, 255);
    private static readonly Vector2 Center = new(0.5f, 0.5f);

    private readonly RectTransform panel;
    private readonly Text resolutionValue;
    private readonly Text modeValue;
    private readonly Text volumeValue;
    private readonly Text status;
    private readonly Text backLabel;
    private readonly Button apply;
    private readonly Button returnToMenu;
    private readonly Slider volume;
    private List<Vector2Int> resolutions;
    private int resolutionIndex;
    private bool fullscreen;
    private Vector2Int appliedSize;
    private bool appliedFullscreen;

    public SettingsPanel(UIManager ui, Action onClose)
    {
        var overlay = GameUI.Image("settings-overlay", ui.SettingsRoot, new Color32(14, 10, 6, 155), true);
        GameUI.Stretch(overlay.rectTransform);
        panel = GameUI.Image("settings-panel", overlay.transform, Brown, true).rectTransform;
        Place(panel, 0, 0, 600, 418);
        var outline = panel.gameObject.AddComponent<Outline>();
        outline.effectColor = Rule;
        outline.effectDistance = new Vector2(1f, -1f);

        Place(GameUI.Image("settings-accent", panel, Gold).rectTransform, 0, 208, 600, 2);
        Label("settings-title", "游戏设置", -106, 165, 300, 26, Gold).fontStyle = FontStyle.Bold;
        Place(GameUI.Image("settings-header-rule", panel, Rule).rectTransform, 0, 127, 512, 1);

        resolutionValue = Choice("settings-resolution", "分辨率", 84, ChangeResolution);
        modeValue = Choice("settings-mode", "显示模式", 22, _ => ToggleFullscreen());
        Label("settings-volume-label", "总音量", -177, -43, 158, 18, Ivory);
        volumeValue = Label("settings-volume-value", "", 219, -43, 74, 18, Gold, TextAnchor.MiddleRight);
        volume = CreateVolumeSlider();

        Place(GameUI.Image("settings-footer-rule", panel, Rule).rectTransform, 0, -94, 512, 1);
        status = Label("settings-status", "", 112, 165, 288, 15, Gold, TextAnchor.MiddleRight);
        returnToMenu = MakeButton("settings-menu", "返回主菜单", -177, -149, 158, 44,
            () => ui.Scenes.ReturnToMenu());
        backLabel = MakeButton("settings-back", "返回", -5, -149, 116, 44, onClose)
            .GetComponentInChildren<Text>(true);
        apply = MakeButton("settings-apply", "应用显示设置", 165, -149, 182, 44, Apply, true);
    }

    public void Show(bool inGame)
    {
        returnToMenu.gameObject.SetActive(inGame);
        backLabel.text = inGame ? "继续游戏" : "返回";
        // 从实际画面重新取值，关闭时未应用的选择不会带入下一次打开。
        resolutions = GameSettings.AvailableResolutions();
        appliedSize = new Vector2Int(Screen.width, Screen.height);
        resolutionIndex = Mathf.Max(0, resolutions.IndexOf(appliedSize));
        fullscreen = appliedFullscreen = Screen.fullScreen;
        volume.SetValueWithoutNotify(AudioListener.volume);
        ShowVolume(volume.value);
        RefreshDisplay();
    }

    private void ChangeResolution(int step)
    {
        resolutionIndex = (resolutionIndex + step + resolutions.Count) % resolutions.Count;
        RefreshDisplay();
    }

    private void ToggleFullscreen()
    {
        fullscreen = !fullscreen;
        RefreshDisplay();
    }

    private void RefreshDisplay()
    {
        Vector2Int size = resolutions[resolutionIndex];
        resolutionValue.text = $"{size.x} × {size.y}";
        modeValue.text = fullscreen ? "全屏" : "窗口";
        apply.interactable = size != appliedSize || fullscreen != appliedFullscreen;
        status.text = apply.interactable ? "显示设置尚未应用" : "";
    }

    private void Apply()
    {
        appliedSize = resolutions[resolutionIndex];
        appliedFullscreen = fullscreen;
        bool saved = GameSettings.ApplyDisplay(appliedSize, fullscreen);
        RefreshDisplay();
        status.text = saved ? "显示设置已应用" : "设置仅在本次游戏中生效";
    }

    private Text Choice(string name, string caption, float y, Action<int> change)
    {
        Label(name + "-label", caption, -177, y, 158, 18, Ivory);
        Place(GameUI.Image(name + "-field", panel, new Color32(31, 23, 18, 255)).rectTransform,
            100, y, 222, 40);
        MakeButton(name + "-prev", "<", -35, y, 42, 40, () => change(-1));
        MakeButton(name + "-next", ">", 235, y, 42, 40, () => change(1));
        return Label(name + "-value", "", 100, y, 216, 18, Ivory, TextAnchor.MiddleCenter);
    }

    private Slider CreateVolumeSlider()
    {
        var track = GameUI.Image("settings-volume", panel, Color.clear, true);
        Place(track.rectTransform, 57, -43, 226, 44);
        var groove = GameUI.Image("settings-volume-track", track.transform, Control);
        GameUI.Stretch(groove.rectTransform, 8f, 19f, 8f, 19f);
        var fill = GameUI.Image("settings-volume-fill", groove.transform, Gold);
        GameUI.Stretch(fill.rectTransform);
        var handle = GameUI.Image("settings-volume-handle", groove.transform, Ivory);
        Place(handle.rectTransform, 0, 0, 14, 24);

        var slider = track.gameObject.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.onValueChanged.AddListener(value =>
        {
            GameSettings.SetVolume(value);
            ShowVolume(value);
        });
        // 拖动时实时调节音量，松开鼠标后才写入配置文件。
        var events = track.gameObject.AddComponent<EventTrigger>();
        var released = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        released.callback.AddListener(_ =>
        {
            if (!GameSettings.Save()) status.text = "设置仅在本次游戏中生效";
        });
        events.triggers.Add(released);
        return slider;
    }

    private void ShowVolume(float value) => volumeValue.text = $"{Mathf.RoundToInt(value * 100f)}%";

    private Text Label(string name, string value, float x, float y, float width, int size, Color color,
        TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        var label = GameUI.Label(name, panel, value, size, color, alignment);
        Place(label.rectTransform, x, y, width, 42);
        return label;
    }

    private Button MakeButton(string name, string caption, float x, float y, float width, float height,
        Action onClick, bool primary = false)
    {
        var image = GameUI.Image(name, panel, primary ? Gold : Control, true);
        Place(image.rectTransform, x, y, width, height);
        var label = GameUI.Label(name + "-text", image.transform, caption, 17,
            primary ? Brown : Ivory, TextAnchor.MiddleCenter);
        GameUI.Stretch(label.rectTransform);
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1.18f, 1.16f, 1.12f);
        colors.pressedColor = new Color(0.78f, 0.74f, 0.68f);
        colors.disabledColor = new Color(0.70f, 0.70f, 0.70f);
        button.colors = colors;
        button.onClick.AddListener(() => onClick());
        return button;
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height) =>
        GameUI.Place(rect, Center, Center, new Vector2(x, y), new Vector2(width, height));
}
