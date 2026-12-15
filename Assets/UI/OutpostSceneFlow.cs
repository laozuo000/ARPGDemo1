using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>由常驻 UIManager 托管，所有入口共享同一笔场景切换请求。</summary>
public sealed class OutpostSceneFlow
{
    private const string MenuScene = "MainMenu";
    private const string GameScene = "SampleScene";
    // 对应 SampleScene 的 InventoryController.saveFileName，测试时沿用同一存档路径覆盖。
    private const string RunFileName = "outpost-run-v1.json";

    private readonly UIManager ui;
    private readonly SceneTransitionView view;
    private Action onConfirmed;
    private bool newRun;

    public bool HasSave => File.Exists(InventorySaveStore.PathForSlot(RunFileName));
    public bool IsLoading { get; private set; }
    public bool IsConfirming { get; private set; }
    public bool IsBusy => IsLoading || IsConfirming;

    internal OutpostSceneFlow(UIManager ui)
    {
        this.ui = ui;
        view = new SceneTransitionView(ui, Confirm, Cancel);
    }

    public bool ContinueGame()
    {
        if (IsBusy || !ui.IsOpen(UIScreen.MainMenu)) return false;
        if (HasSave) return BeginLoad(GameScene, "返回驿站");
        Prompt("未找到存档", "请返回主菜单，选择新游戏。", null, null);
        return false;
    }

    public bool StartNewGame()
    {
        if (IsBusy || !(ui.IsOpen(UIScreen.MainMenu) || ui.IsOpen(UIScreen.Completion))) return false;
        if (!HasSave) return BeginLoad(GameScene, "前往驿站", true);
        Prompt("开始新游戏？", "将重置任务和背包，保留画面与音量设置。", "开始新游戏",
            () => BeginLoad(GameScene, "前往驿站", true));
        return true;
    }

    public bool Retry() => !IsBusy && ui.IsOpen(UIScreen.Defeat) && !ui.HasUnsavedChanges &&
        BeginLoad(GameScene, "重新挑战");

    public bool ReturnToMenu()
    {
        if (IsBusy || !ui.InGame || !(ui.IsOpen(UIScreen.Settings) || ui.IsOpen(UIScreen.Defeat)
            || ui.IsOpen(UIScreen.Completion))) return false;
        if (!ui.HasUnsavedChanges) return BeginLoad(MenuScene, "返回主菜单");
        Prompt("进度尚未保存", "存档暂时不可用，返回后将丢失本次未保存的更改。", "仍要返回",
            () => BeginLoad(MenuScene, "返回主菜单"));
        return true;
    }

    // 只允许目标场景在资源检查通过后消费一次。切换失败或取消时不会提前覆盖旧档。
    internal bool ConsumeNewRun(Scene scene)
    {
        if (!newRun || scene.name != GameScene) return false;
        newRun = false;
        return true;
    }

    private void Prompt(string title, string message, string accept, Action onAccept)
    {
        IsConfirming = true;
        onConfirmed = onAccept;
        view.ShowPrompt(title, message, accept);
    }

    private void Confirm()
    {
        Action next = onConfirmed;
        Cancel();
        next?.Invoke();
    }

    public void Cancel()
    {
        if (!IsConfirming) return;
        IsConfirming = false;
        onConfirmed = null;
        view.Hide();
    }

    private bool BeginLoad(string target, string title, bool reset = false)
    {
        if (IsBusy) return false;
        if (!Application.CanStreamedLevelBeLoaded(target))
        {
            ShowError(target, "场景未加入构建列表。");
            return false;
        }
        IsLoading = true;
        newRun = reset;
        view.ShowLoading(title, target == GameScene);
        ui.StartCoroutine(Load(target));
        return true;
    }

    private IEnumerator Load(string target)
    {
        // 先让遮罩绘制一帧。暂停设置中 timeScale 为零，整个流程只等待帧和异步操作。
        yield return null;
        AsyncOperation operation = null;
        string error = null;
        try
        {
            operation = SceneManager.LoadSceneAsync(target, LoadSceneMode.Single);
        }
        catch (Exception ex)
        {
            error = ex.Message;
        }
        if (operation == null)
        {
            ShowError(target, error ?? "未能启动加载。");
            yield break;
        }
        while (!operation.isDone)
        {
            view.SetProgress(operation.progress);
            yield return null;
        }
        view.SetProgress(1f);
        // 保留遮罩到新场景 Start 完成，让角色、任务和 HUD 先完成初始化。
        yield return null;
        if (SceneManager.GetActiveScene().name != target || newRun)
        {
            ShowError(target, "目标场景或驿站任务初始化失败。");
            yield break;
        }
        IsLoading = false;
        view.Hide();
    }

    private void ShowError(string target, string reason)
    {
        Debug.LogWarning($"加载 {target} 失败。{reason}");
        newRun = false;
        IsLoading = false;
        view.Hide();
        Prompt("场景加载失败", "请检查场景配置后重试。", null, null);
    }
}
