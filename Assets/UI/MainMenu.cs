using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>启动场景只展示标题界面。点击进入后才加载角色、任务和存档。</summary>
[DisallowMultipleComponent]
public sealed class MainMenu : MonoBehaviour
{
    private static readonly Vector2 Center = new(.5f, .5f);
    private static readonly Color32 Gold = new(239, 198, 125, 255);
    private static readonly Color32 Ivory = new(255, 242, 210, 255);

    private UIManager ui;
    private RectTransform content;
    private RectTransform choices;
    private Texture2D backdrop;

    private void Start()
    {
        var menuCamera = gameObject.AddComponent<Camera>();
        menuCamera.clearFlags = CameraClearFlags.SolidColor;
        menuCamera.backgroundColor = new Color32(14, 37, 36, 255);
        menuCamera.cullingMask = 0;
        gameObject.AddComponent<AudioListener>();

        ui = UIManager.Instance;
        ui.ShowMainMenu(gameObject.scene);
        content = GameUI.Rect("Title Screen", ui.MainMenuRoot);
        GameUI.Stretch(content);
        CreateBackdrop();

        choices = GameUI.Rect("Menu", content);
        EventCenter.Instance.AddEventListener<UIVisibilityChange>(E_EventType.UIVisibilityChanged, OnVisibilityChanged);
        GameUI.Place(choices, new Vector2(.215f, .5f), Center, Vector2.zero, new Vector2(326, 414));

        var title = GameUI.Label("main-title", choices, "夺回驿站", 66, Ivory, TextAnchor.MiddleCenter);
        title.fontStyle = FontStyle.Bold;
        GameUI.Place(title.rectTransform, Center, Center, new Vector2(0, 135), new Vector2(326, 110));
        var shadow = title.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color32(7, 21, 23, 190);
        shadow.effectDistance = new Vector2(2f, -3f);
        Trim(choices, -79, 66, 126, 1, Gold);
        Trim(choices, 79, 66, 126, 1, Gold);
        Trim(choices, 0, 66, 12, 12, Gold).localRotation = Quaternion.Euler(0, 0, 45);

        bool hasSave = ui.Scenes.HasSave;
        if (hasSave)
            AddButton(choices, "main-play", "继续游戏", 9, true, () => ui.Scenes.ContinueGame());
        float newGameY = hasSave ? -61 : -8;
        AddButton(choices, hasSave ? "main-new" : "main-play", "新游戏", newGameY, !hasSave,
            () => ui.Scenes.StartNewGame());
        AddButton(choices, "main-settings", "游戏设置", newGameY - 70, false, ui.OpenMenuSettings);
        AddButton(choices, "main-quit", "退出游戏", newGameY - 140, false, Quit);
    }

    private void OnVisibilityChanged(UIVisibilityChange change)
    {
        if (change.Screen == UIScreen.Settings && choices != null)
            choices.gameObject.SetActive(!change.Visible);
    }

    private void CreateBackdrop()
    {
        backdrop = Resources.Load<Texture2D>("OutpostMenuArtwork");
        if (backdrop == null)
        {
            Debug.LogWarning("主菜单封面未加载，已使用纯色背景。");
            return;
        }
        var root = GameUI.Rect("Outpost", content);
        var image = root.gameObject.AddComponent<RawImage>();
        image.texture = backdrop;
        image.raycastTarget = false;
        var fitter = root.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectRatio = (float)backdrop.width / backdrop.height;
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        GameUI.Stretch(GameUI.Image("Shade", content, new Color32(3, 17, 20, 37)).rectTransform);
    }

    private static RectTransform Trim(Transform parent, float x, float y, float width, float height, Color color)
    {
        var trim = GameUI.Image("Trim", parent, color).rectTransform;
        GameUI.Place(trim, Center, Center, new Vector2(x, y), new Vector2(width, height));
        return trim;
    }

    private void AddButton(RectTransform parent, string name, string caption, float y, bool primary, Action action)
    {
        var image = GameUI.Image(name, parent, primary ? Gold : new Color32(11, 36, 36, 215), true);
        GameUI.Place(image.rectTransform, Center, Center, new Vector2(0, y), new Vector2(280, 58));
        var outline = image.gameObject.AddComponent<Outline>();
        outline.effectColor = primary ? Ivory : new Color32(184, 155, 102, 215);
        outline.effectDistance = new Vector2(1, -1);
        var label = GameUI.Label(name + "-label", image.transform, caption, 22,
            primary ? new Color32(45, 34, 22, 255) : Ivory, TextAnchor.MiddleCenter);
        label.fontStyle = FontStyle.Bold;
        GameUI.Stretch(label.rectTransform);
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1.25f, 1.2f, 1.15f);
        colors.pressedColor = new Color(.76f, .74f, .7f);
        button.colors = colors;
        button.onClick.AddListener(() =>
        {
            if (!ui.Scenes.IsBusy && ui.IsOpen(UIScreen.MainMenu)) action();
        });
    }

    private static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void OnDestroy()
    {
        EventCenter.Instance.RemoveEventListener<UIVisibilityChange>(E_EventType.UIVisibilityChanged, OnVisibilityChanged);
        if (content != null) Destroy(content.gameObject);
        if (backdrop != null) Resources.UnloadAsset(backdrop);
    }
}
