using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>刷新任务目标与北门提示，在穿过出口后打开通关页。</summary>
public sealed class OutpostQuestView : IDisposable
{
    private readonly UIManager ui;
    private readonly OutpostQuest quest;
    private readonly PlayerInputReader input;
    private readonly RectTransform tracker;
    private readonly Text objective;
    private readonly RectTransform promptFrame;
    private readonly Text prompt;
    private readonly RectTransform completion;
    private readonly Button replay;
    private readonly Button menu;
    private readonly Button quit;
    private readonly InventoryController inventory;
    private readonly RectTransform saveWarning;

    public OutpostQuestView(UIManager ui, RectTransform hud, OutpostQuest quest, PlayerInputReader input)
    {
        this.ui = ui;
        this.quest = quest;
        this.input = input;
        inventory = input != null ? input.GetComponent<InventoryController>() : null;

        tracker = GameUI.Image("quest-tracker", hud, new Color32(22, 26, 25, 224)).rectTransform;
        GameUI.Place(tracker, new Vector2(.97f, .96f), Vector2.one, Vector2.zero, new Vector2(250, 73));
        var trim = GameUI.Image("Accent", tracker, BattleHUDWidgets.Gold).rectTransform;
        trim.anchorMin = Vector2.zero;
        trim.anchorMax = Vector2.up;
        trim.offsetMin = Vector2.zero;
        trim.offsetMax = new Vector2(2, 0);
        var name = GameUI.Label("quest-name", tracker, "夺回驿站", 15, new Color32(232, 193, 121, 255));
        name.fontStyle = FontStyle.Bold;
        GameUI.Place(name.rectTransform, Vector2.up, Vector2.up, new Vector2(14, -6), new Vector2(220, 23));
        objective = GameUI.Label("quest-objective", tracker, "", 14, BattleHUDWidgets.Ivory, TextAnchor.UpperLeft);
        objective.horizontalOverflow = HorizontalWrapMode.Wrap;
        GameUI.Stretch(objective.rectTransform, 14, 6, 12, 30);
        tracker.gameObject.SetActive(false);

        saveWarning = GameUI.Image("save-warning", hud, new Color32(55, 31, 23, 235)).rectTransform;
        GameUI.Place(saveWarning, new Vector2(.97f, .96f), Vector2.one, new Vector2(0, -78), new Vector2(250, 48));
        var warning = GameUI.Label("save-warning-text", saveWarning,
            "存档暂时不可用，更改仅在本次游戏中生效。", 14, BattleHUDWidgets.Ivory);
        GameUI.Stretch(warning.rectTransform, 14, 3, 12, 3);
        saveWarning.gameObject.SetActive(false);

        promptFrame = GameUI.Image("Gate prompt background", hud, new Color32(22, 26, 25, 240)).rectTransform;
        GameUI.Place(promptFrame, new Vector2(.5f, .21f), new Vector2(.5f, 0), Vector2.zero, new Vector2(142, 34));
        prompt = GameUI.Label("gate-prompt", promptFrame, "", 16, BattleHUDWidgets.Ivory, TextAnchor.MiddleCenter);
        GameUI.Stretch(prompt.rectTransform);
        promptFrame.gameObject.SetActive(false);

        completion = BattleHUDWidgets.Overlay("quest-complete", ui.CompletionRoot, new Color32(13, 18, 17, 173));
        var card = BattleHUDWidgets.Card(completion, new Vector2(480, 214));
        var title = GameUI.Label("completion-title", card, "驿站已夺回", 35, new Color32(245, 221, 170, 255), TextAnchor.MiddleCenter);
        title.fontStyle = FontStyle.Bold;
        GameUI.Place(title.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -29), new Vector2(400, 49));
        var caption = GameUI.Label("completion-caption", card, "巡逻兵已退，驿站的大门再次为旅人敞开。", 15,
            BattleHUDWidgets.Ivory, TextAnchor.MiddleCenter);
        GameUI.Stretch(caption.rectTransform, 12, 86, 12, 84);
        replay = BattleHUDWidgets.Button("quest-replay", card, "重新试玩", -128, 116, true);
        menu = BattleHUDWidgets.Button("quest-menu", card, "返回主菜单", 0, 116, false);
        quit = BattleHUDWidgets.Button("quest-quit", card, "退出游戏", 128, 116, false);
        replay.onClick.AddListener(Replay);
        menu.onClick.AddListener(ReturnToMenu);
        quit.onClick.AddListener(Quit);
    }

    public void Refresh(bool defeated)
    {
        if (quest == null || input == null || ui == null) return;
        bool complete = quest.Stage == OutpostStage.Complete;
        if (complete && !defeated && !ui.IsOpen(UIScreen.Completion) && !input.UiOwnsInput)
            ui.TryOpen(UIScreen.Completion, input);
        else if (!complete && ui.IsOpen(UIScreen.Completion))
            HideCompletion();

        bool inWorld = !defeated && !complete && !input.UiOwnsInput;
        tracker.gameObject.SetActive(inWorld);
        saveWarning.gameObject.SetActive(inWorld && inventory != null && inventory.SaveFailed);
        if (inWorld) objective.text = quest.Objective;
        string next = inWorld ? quest.Prompt : null;
        bool show = !string.IsNullOrEmpty(next);
        if (show && prompt.text != next)
        {
            prompt.text = next;
            promptFrame.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(94, prompt.preferredWidth + 26));
        }
        promptFrame.gameObject.SetActive(show);
    }

    internal void HideCompletion()
    {
        if (ui != null && ui.IsOpen(UIScreen.Completion))
            ui.Close(UIScreen.Completion);
    }

    private void Replay()
    {
        if (quest != null && ui.IsOpen(UIScreen.Completion)) quest.RestartRun();
    }

    private void ReturnToMenu() => ui.Scenes.ReturnToMenu();

    private void Quit()
    {
        if (!ui.IsOpen(UIScreen.Completion) || ui.Scenes.IsBusy) return;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void Dispose()
    {
        if (replay != null) replay.onClick.RemoveListener(Replay);
        if (menu != null) menu.onClick.RemoveListener(ReturnToMenu);
        if (quit != null) quit.onClick.RemoveListener(Quit);
        HideCompletion();
        BattleHUDWidgets.Remove(completion);
        // 任务追踪与交互提示随 BattleHUD 的根节点一起销毁。
    }
}
