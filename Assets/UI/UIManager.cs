using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public enum UIScreen { None, Inventory, Dialogue, Defeat, Completion, MainMenu, Settings, Shop }

/// <summary>整个游戏共用一个 Canvas。场景视图提供内容，管理器负责层级、互斥、暂停和输入交接。</summary>
[DefaultExecutionOrder(-500)]
[DisallowMultipleComponent]
[RequireComponent(typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster))]
public sealed class UIManager : MonoBehaviour
{
    public static UIManager Current { get; private set; }
    public static UIManager Instance
    {
        get
        {
            if (Current != null) return Current;
            return new GameObject(nameof(UIManager), typeof(RectTransform)).AddComponent<UIManager>();
        }
    }

    public RectTransform HudRoot { get; private set; }
    public RectTransform InventoryRoot { get; private set; }
    public RectTransform DialogueRoot { get; private set; }
    public RectTransform DefeatRoot { get; private set; }
    public RectTransform CompletionRoot { get; private set; }
    public RectTransform MainMenuRoot { get; private set; }
    public RectTransform SettingsRoot { get; private set; }
    public RectTransform ShopRoot { get; private set; }
    public Font Font { get; private set; }
    public UIScreen ActiveScreen { get; private set; }
    public OutpostSceneFlow Scenes { get; private set; }
    public bool BlocksGameplay => ActiveScreen != UIScreen.None || closedFrame == Time.frameCount || Scenes.IsBusy;
    internal bool InGame => inputOwner != null;
    internal bool HasUnsavedChanges => InGame && inputOwner.TryGetComponent(out InventoryController inventory)
        && inventory.SaveFailed;

    private GameObject eventSystemHost;
    private PlayerInputReader inputOwner;
    private Scene ownerScene;
    private UIScreen lastClosed;
    private int closedFrame = -1;
    private float previousTimeScale;
    private bool ownsFont;
    private SettingsPanel settings;

    private void Awake()
    {
        if (Current != null && Current != this)
        {
            Destroy(gameObject);
            return;
        }
        Current = this;
        DontDestroyOnLoad(gameObject);
        GameSettings.Load();
        gameObject.layer = LayerMask.NameToLayer("UI");
        var canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        Font = GameUIFont.Acquire(28, out ownsFont);
        HudRoot = CreateLayer("HUD", true);
        DialogueRoot = CreateLayer("Dialogue");
        InventoryRoot = CreateLayer("Inventory");
        DefeatRoot = CreateLayer("Defeat");
        CompletionRoot = CreateLayer("Completion");
        ShopRoot = CreateLayer("Shop");
        MainMenuRoot = CreateLayer("MainMenu");
        SettingsRoot = CreateLayer("Settings");
        Scenes = new OutpostSceneFlow(this);
        EnsureEventSystem();
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    private RectTransform CreateLayer(string layerName, bool visible = false)
    {
        RectTransform root = GameUI.Rect(layerName, transform);
        GameUI.Stretch(root);
        root.gameObject.SetActive(visible);
        return root;
    }

    private void Update()
    {
        if (Keyboard.current?.escapeKey.wasPressedThisFrame != true) return;
        if (Scenes.IsConfirming) Scenes.Cancel();
        else if (!Scenes.IsLoading && ActiveScreen == UIScreen.Settings) Close(UIScreen.Settings);
    }

    public bool IsOpen(UIScreen screen) => ActiveScreen == screen;

    // 主菜单场景没有 PlayerInputReader。进入关卡后，输入由场景里的玩家接管。
    public void ShowMainMenu(Scene scene)
    {
        if (ActiveScreen != UIScreen.None) return;
        ownerScene = scene;
        ActiveScreen = UIScreen.MainMenu;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        HudRoot.gameObject.SetActive(false);
        MainMenuRoot.gameObject.SetActive(true);
        EventCenter.Instance.EventTrigger(E_EventType.UIVisibilityChanged, new UIVisibilityChange(UIScreen.MainMenu, true));
    }

    public void OpenMenuSettings()
    {
        if (Scenes.IsBusy || ActiveScreen != UIScreen.MainMenu) return;
        ActiveScreen = UIScreen.Settings;
        SettingsRoot.gameObject.SetActive(true);
        ShowSettings();
        EventCenter.Instance.EventTrigger(E_EventType.UIVisibilityChanged, new UIVisibilityChange(UIScreen.Settings, true));
    }

    private void ShowSettings()
    {
        settings ??= new SettingsPanel(this, () => Close(UIScreen.Settings));
        settings.Show(InGame);
    }

    // 关闭面板的同一次点击不会再触发角色出招或与 NPC 交谈。
    public bool OwnsInput(UIScreen screen) => IsOpen(screen) ||
        (closedFrame == Time.frameCount && lastClosed == screen);

    public bool TryOpen(UIScreen screen, PlayerInputReader input)
    {
        if (Scenes.IsBusy || input == null || !input.isActiveAndEnabled || screen == UIScreen.None || screen == UIScreen.MainMenu) return false;
        if (ActiveScreen == screen) return inputOwner == input;
        if (ActiveScreen != UIScreen.None) return false;
        RectTransform layer = LayerFor(screen);
        if (layer == null) return false;

        ActiveScreen = screen;
        inputOwner = input;
        ownerScene = input.gameObject.scene;
        previousTimeScale = Time.timeScale;
        if (screen != UIScreen.Defeat) Time.timeScale = 0f;
        input.BeginUIInput();
        layer.gameObject.SetActive(true);
        if (screen == UIScreen.Settings) ShowSettings();
        EventCenter.Instance.EventTrigger(E_EventType.UIVisibilityChanged, new UIVisibilityChange(screen, true));
        return true;
    }

    public void Close(UIScreen screen)
    {
        if (screen == UIScreen.None || ActiveScreen != screen) return;
        ActiveScreen = UIScreen.None;
        lastClosed = screen;
        closedFrame = Time.frameCount;
        RectTransform layer = LayerFor(screen);
        if (layer != null) layer.gameObject.SetActive(false);
        if (screen == UIScreen.Settings) GameSettings.Save();
        if (screen == UIScreen.MainMenu && HudRoot != null) HudRoot.gameObject.SetActive(true);
        if (screen == UIScreen.Settings && ReferenceEquals(inputOwner, null))
        {
            ActiveScreen = UIScreen.MainMenu;
            EventCenter.Instance.EventTrigger(E_EventType.UIVisibilityChanged, new UIVisibilityChange(screen, false));
            return;
        }
        if (screen != UIScreen.Defeat && screen != UIScreen.MainMenu) Time.timeScale = previousTimeScale;
        if (inputOwner != null) inputOwner.EndUIInput();
        inputOwner = null;
        ownerScene = default;
        EventCenter.Instance.EventTrigger(E_EventType.UIVisibilityChanged, new UIVisibilityChange(screen, false));
    }

    internal RectTransform LayerFor(UIScreen screen) => screen switch
    {
        UIScreen.Inventory => InventoryRoot,
        UIScreen.Dialogue => DialogueRoot,
        UIScreen.Defeat => DefeatRoot,
        UIScreen.Completion => CompletionRoot,
        UIScreen.MainMenu => MainMenuRoot,
        UIScreen.Settings => SettingsRoot,
        UIScreen.Shop => ShopRoot,
        _ => null
    };

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureEventSystem();

    private void OnSceneUnloaded(Scene scene)
    {
        if (scene == ownerScene)
        {
            Close(ActiveScreen);
            if (ActiveScreen == UIScreen.MainMenu) Close(UIScreen.MainMenu);
        }
        // 卸载叠加场景后，原场景中自带的 EventSystem 也可能已随之销毁。
        if (SceneManager.sceneCount > 0) EnsureEventSystem();
    }

    private void EnsureEventSystem()
    {
        foreach (EventSystem events in FindObjectsByType<EventSystem>())
        {
            if (!events.isActiveAndEnabled || events.gameObject == eventSystemHost) continue;
            if (eventSystemHost != null) eventSystemHost.SetActive(false);
            return;
        }
        if (eventSystemHost == null)
        {
            eventSystemHost = new GameObject("EventSystem");
            eventSystemHost.SetActive(false);
            eventSystemHost.transform.SetParent(transform, false);
            eventSystemHost.AddComponent<EventSystem>();
            eventSystemHost.AddComponent<InputSystemUIInputModule>();
        }
        eventSystemHost.SetActive(true);
    }

    private void OnDestroy()
    {
        if (Current != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        Close(ActiveScreen);
        Current = null;
        if (ownsFont && Font != null) Destroy(Font);
    }
}
