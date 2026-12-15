using UnityEngine;
using UnityEngine.UI;

/// <summary>在 HUD 上跟随 NPC 显示交谈提示，在对话层显示说话人和台词。</summary>
[DefaultExecutionOrder(110)]
[DisallowMultipleComponent]
public sealed class DialogueView : MonoBehaviour
{
    private Camera lens;
    private UIManager ui;
    private DialogueNpc promptNpc;
    private RectTransform prompt;
    private RectTransform tradePrompt;
    private OutpostQuest quest;
    private RectTransform layer;
    private RectTransform panel;
    private RectTransform speakerRule;
    private Text speaker;
    private Text body;
    private ScrollRect scroll;
    private Vector2 layoutSize;

    public void Initialize(Camera camera)
    {
        lens = camera != null ? camera : Camera.main;
        ui = UIManager.Instance;
        quest = GetComponent<OutpostQuest>();
    }

    public void ShowPrompt(DialogueNpc npc)
    {
        promptNpc = npc;
        if (npc == null)
        {
            if (prompt != null) prompt.gameObject.SetActive(false);
            return;
        }
        if (ui == null) ui = UIManager.Instance;
        if (ui == null || ui.HudRoot == null) return;
        if (prompt == null) CreatePrompt();
        bool canTrade = quest != null && npc == quest.Guide;
        tradePrompt.gameObject.SetActive(canTrade);
        prompt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, canTrade ? 181f : 88f);
        UpdatePrompt();
    }

    private void CreatePrompt()
    {
        var background = GameUI.Image("dialogue-prompt", ui.HudRoot, new Color32(25, 27, 27, 244));
        prompt = background.rectTransform;
        GameUI.Place(prompt, Vector2.one * 0.5f, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(88f, 34f));
        var keycap = GameUI.Image("dialogue-keycap", prompt, new Color32(235, 223, 191, 255));
        GameUI.Place(keycap.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(5f, 0f), new Vector2(25f, 25f));
        var key = GameUI.Label("dialogue-key", keycap.transform, "E", 15, new Color32(41, 40, 34, 255), TextAnchor.MiddleCenter);
        key.fontStyle = FontStyle.Bold;
        GameUI.Stretch(key.rectTransform);
        var verb = GameUI.Label("dialogue-verb", prompt, "对话", 15, new Color32(247, 242, 227, 255), TextAnchor.MiddleCenter);
        GameUI.Place(verb.rectTransform, new Vector2(0f, .5f), new Vector2(0f, .5f), new Vector2(33, 0), new Vector2(49, 34));

        tradePrompt = GameUI.Rect("trade-prompt", prompt);
        GameUI.Place(tradePrompt, new Vector2(1f, .5f), new Vector2(1f, .5f), Vector2.zero, new Vector2(90, 34));
        var tradeKey = GameUI.Image("trade-keycap", tradePrompt, new Color32(234, 196, 125, 255));
        GameUI.Place(tradeKey.rectTransform, new Vector2(0f, .5f), new Vector2(0f, .5f), new Vector2(2, 0), new Vector2(25, 25));
        var keyLabel = GameUI.Label("trade-key", tradeKey.transform, "F", 15, new Color32(41, 40, 34, 255), TextAnchor.MiddleCenter);
        keyLabel.fontStyle = FontStyle.Bold;
        GameUI.Stretch(keyLabel.rectTransform);
        var trade = GameUI.Label("trade-verb", tradePrompt, "交易", 15, new Color32(244, 215, 159, 255), TextAnchor.MiddleCenter);
        GameUI.Stretch(trade.rectTransform, 30f, 0f, 7f, 0f);
    }

    public void ShowLine(DialogueLine line)
    {
        ShowPrompt(null);
        if (ui == null) ui = UIManager.Instance;
        if (ui == null || ui.DialogueRoot == null) return;
        if (layer == null) CreatePanel();
        layer.gameObject.SetActive(true);
        speaker.text = line.Speaker;
        body.text = line.Text;
        LayoutPanel();
        scroll.StopMovement();
        scroll.verticalNormalizedPosition = 1f;
    }

    private void CreatePanel()
    {
        layer = GameUI.Rect("dialogue-layer", ui.DialogueRoot);
        GameUI.Stretch(layer);

        panel = GameUI.Image("dialogue-panel", layer, new Color32(26, 28, 29, 250), true).rectTransform;
        GameUI.Place(panel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
        var accent = GameUI.Image("dialogue-top-rule", panel, new Color32(192, 164, 111, 255));
        accent.rectTransform.anchorMin = new Vector2(0f, 1f);
        accent.rectTransform.anchorMax = Vector2.one;
        accent.rectTransform.pivot = new Vector2(0.5f, 1f);
        accent.rectTransform.anchoredPosition = Vector2.zero;
        accent.rectTransform.sizeDelta = new Vector2(0f, 2f);

        speaker = GameUI.Label("dialogue-speaker", panel, string.Empty, 18, new Color32(230, 200, 144, 255));
        speaker.fontStyle = FontStyle.Bold;
        speaker.verticalOverflow = VerticalWrapMode.Truncate;
        GameUI.Place(speaker.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(25f, -13f), new Vector2(0f, 27f));
        speakerRule = GameUI.Image("dialogue-speaker-rule", panel, new Color32(81, 76, 62, 255)).rectTransform;
        GameUI.Place(speakerRule, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.one);

        var viewport = GameUI.Image("dialogue-lines", panel, Color.clear, true).rectTransform;
        GameUI.Stretch(viewport, 25f, 13f, 25f, 48f);
        viewport.gameObject.AddComponent<RectMask2D>();
        body = GameUI.Label("dialogue-line", viewport, string.Empty, 18, new Color32(246, 242, 232, 255), TextAnchor.UpperLeft);
        body.horizontalOverflow = HorizontalWrapMode.Wrap;
        body.verticalOverflow = VerticalWrapMode.Overflow;
        body.rectTransform.anchorMin = new Vector2(0f, 1f);
        body.rectTransform.anchorMax = Vector2.one;
        body.rectTransform.pivot = new Vector2(0.5f, 1f);
        body.rectTransform.anchoredPosition = Vector2.zero;

        scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = body.rectTransform;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.inertia = false;
        scroll.scrollSensitivity = 28f;
    }

    private void LayoutPanel()
    {
        layoutSize = ui.DialogueRoot.rect.size;
        float width = Mathf.Min(824f, layoutSize.x * 0.84f);
        panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        panel.anchoredPosition = new Vector2(0f, layoutSize.y * 0.045f);

        float textWidth = Mathf.Max(0f, width - 50f);
        float nameWidth = Mathf.Min(Mathf.Ceil(speaker.preferredWidth) + 1f, textWidth * 0.8f);
        speaker.rectTransform.sizeDelta = new Vector2(nameWidth, 27f);
        speakerRule.anchoredPosition = new Vector2(25f + nameWidth + 12f, -26f);
        speakerRule.sizeDelta = new Vector2(Mathf.Max(0f, textWidth - nameWidth - 12f), 1f);

        float lineHeight = Mathf.Max(36f, Mathf.Ceil(body.preferredHeight));
        float maxVisibleHeight = Mathf.Clamp(layoutSize.y * 0.58f - 61f, 24f, 138f);
        panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Min(lineHeight, maxVisibleHeight) + 61f);
        body.rectTransform.sizeDelta = new Vector2(0f, lineHeight);
    }

    public void HideDialogue()
    {
        if (layer != null) layer.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (layer != null && layer.gameObject.activeInHierarchy && layoutSize != ui.DialogueRoot.rect.size)
            LayoutPanel();
        if (promptNpc != null || (prompt != null && prompt.gameObject.activeSelf))
            UpdatePrompt();
    }

    private void UpdatePrompt()
    {
        if (prompt == null) return;
        if (lens == null || !lens.isActiveAndEnabled) lens = Camera.main;
        if (promptNpc == null || !promptNpc.isActiveAndEnabled || lens == null)
        {
            prompt.gameObject.SetActive(false);
            return;
        }

        Vector3 world = promptNpc.PromptPosition;
        Vector3 viewport = lens.WorldToViewportPoint(world);
        bool visible = !ui.BlocksGameplay && viewport.z >= lens.nearClipPlane && viewport.z <= lens.farClipPlane &&
                       viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;
        prompt.gameObject.SetActive(visible);
        if (!visible) return;

        // HUD 使用屏幕叠加 Canvas。通过实际屏幕像素换算，不受分辨率或 CanvasScaler 比例影响。
        if (RectTransformUtility.ScreenPointToWorldPointInRectangle(ui.HudRoot, lens.WorldToScreenPoint(world),
                null, out Vector3 position))
            prompt.position = position;
    }

    private void OnDisable()
    {
        ShowPrompt(null);
        HideDialogue();
    }

    private void OnDestroy()
    {
        if (prompt != null) Destroy(prompt.gameObject);
        if (layer != null) Destroy(layer.gameObject);
    }
}
