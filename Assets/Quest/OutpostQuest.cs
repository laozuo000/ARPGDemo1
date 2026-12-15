using System;
using System.Collections.Generic;
using UnityEngine;

public enum OutpostStage { MeetGuide, ClearCourtyard, ReturnToGuide, UnlockGate, LeaveOutpost, Complete }

/// <summary>驿站任务订阅对话完成与敌人死亡事件，任务进度和背包写入同一份检查点。</summary>
[DefaultExecutionOrder(20)]
[DisallowMultipleComponent]
[RequireComponent(typeof(SampleBattleEncounter), typeof(InventoryController), typeof(DialogueController))]
public sealed class OutpostQuest : MonoBehaviour
{
    [SerializeField] private DialogueNpc guide;
    [SerializeField] private OutpostGate gate;

    [Serializable]
    private sealed class Progress
    {
        public OutpostStage stage;
        public List<string> defeated = new();
    }

    private Progress progress = new();
    private SampleBattleEncounter battle;
    private InventoryController inventory;
    private DialogueController dialogue;
    private PlayerInputReader input;
    private ItemDefinition key;
    private DialogueDefinition introduction;
    private DialogueDefinition reminder;
    private DialogueDefinition handIn;
    private DialogueDefinition farewell;
    private string clearObjective;
    private bool bagFull;

    public DialogueNpc Guide => guide;
    public OutpostStage Stage => progress.stage;
    public int DefeatedCount => progress.defeated.Count;
    public int EnemyCount => battle == null ? 0 : battle.Enemies.Count;
    public string Objective => Stage switch
    {
        OutpostStage.MeetGuide => "与入口的引路人交谈",
        OutpostStage.ClearCourtyard => clearObjective,
        OutpostStage.ReturnToGuide => bagFull ? "背包已满，腾出一格后再向引路人领取钥匙" : "回到入口，向引路人领取北门钥匙",
        OutpostStage.UnlockGate => "沿主路前往北门，使用钥匙开门",
        OutpostStage.LeaveOutpost => "穿过北门，离开驿站",
        _ => "驿站已夺回"
    };
    public string Prompt
    {
        get
        {
            if (gate == null || gate.IsOpen || input == null || input.UiOwnsInput ||
                battle.Player == null || !battle.Player.IsAlive || !gate.CanReach(transform.position))
                return string.Empty;
            return Stage == OutpostStage.UnlockGate ? "E　打开北门" : "北门已锁";
        }
    }

    private void Start()
    {
        battle = GetComponent<SampleBattleEncounter>();
        inventory = GetComponent<InventoryController>();
        dialogue = GetComponent<DialogueController>();
        input = GetComponent<PlayerInputReader>();
        if (guide == null) guide = FindAnyObjectByType<DialogueNpc>();
        if (gate == null) gate = FindAnyObjectByType<OutpostGate>();
        key = Resources.Load<ItemDefinition>("Items/Key");
        reminder = Resources.Load<DialogueDefinition>("OutpostDialogue/PatrolReminder");
        handIn = Resources.Load<DialogueDefinition>("OutpostDialogue/DeliverKey");
        farewell = Resources.Load<DialogueDefinition>("OutpostDialogue/NorthGate");
        if (guide == null || gate == null || key == null || reminder == null || handIn == null || farewell == null ||
            battle.Enemies.Count == 0)
        {
            Debug.LogError("驿站任务缺少引路人、门、对白、钥匙或敌人。", this);
            enabled = false;
            return;
        }
        introduction = guide.Dialogue;
        inventory.CaptureCheckpoint = Capture;
        if (UIManager.Instance.Scenes.ConsumeNewRun(gameObject.scene))
        {
            // 目标场景已具备全部依赖才重置。格子未变化时不会触发自动存档，仍需清空旧任务。
            inventory.RestoreStartingItems();
            if (inventory.SavedCheckpoint != Capture()) inventory.SaveCheckpoint();
        }
        else ReadProgress(inventory.SavedCheckpoint);
        inventory.IsRequiredItem = item => item == key && Stage == OutpostStage.UnlockGate;
        int keyCount = inventory.Backpack.CountOf(key);
        int spareKeys = keyCount - (Stage == OutpostStage.UnlockGate ? 1 : 0);
        if (spareKeys > 0) inventory.Backpack.TryRemove(key, spareKeys);
        foreach (Combatant enemy in battle.Enemies)
        {
            if (progress.defeated.Contains(enemy.name)) battle.RestoreDefeatedEnemy(enemy);
            EventCenter.Instance.AddEventListener<Combatant>(E_EventType.CombatantDied, OnEnemyDied, enemy);
        }
        EventCenter.Instance.AddEventListener<DialogueNpc>(E_EventType.DialogueCompleted, OnDialogueCompleted, dialogue);
        UpdateKillCounter();
        if (Stage >= OutpostStage.LeaveOutpost) gate.Open(true);
        RefreshGuide();
    }

    private void ReadProgress(string checkpoint)
    {
        if (string.IsNullOrWhiteSpace(checkpoint)) return;
        try
        {
            progress = JsonUtility.FromJson<Progress>(checkpoint) ?? new Progress();
        }
        catch (ArgumentException)
        {
            Debug.LogWarning("驿站任务记录无法读取，将从引路人处重新开始。", this);
            progress = new Progress();
        }
        if (!Enum.IsDefined(typeof(OutpostStage), progress.stage)) progress.stage = OutpostStage.MeetGuide;
        var validIds = new HashSet<string>();
        foreach (Combatant enemy in battle.Enemies) validIds.Add(enemy.name);
        progress.defeated ??= new List<string>();
        // 每个场景守卫只有一个稳定名称。旧关卡中的名字和重复项都不计数。
        progress.defeated.RemoveAll(id => !validIds.Remove(id));
        bool cleared = DefeatedCount == EnemyCount;
        if (Stage == OutpostStage.ClearCourtyard && cleared)
            progress.stage = OutpostStage.ReturnToGuide;
        if (Stage > OutpostStage.ClearCourtyard && !cleared)
            progress.stage = OutpostStage.ClearCourtyard;
        if (Stage == OutpostStage.UnlockGate && inventory.Backpack.CountOf(key) == 0)
            progress.stage = OutpostStage.ReturnToGuide;
    }

    private void Update()
    {
        if (input.UiOwnsInput || battle.Player == null || !battle.Player.IsAlive || Time.timeScale <= 0f) return;
        if (Stage == OutpostStage.LeaveOutpost && gate.HasPassed(transform.position))
            SetStage(OutpostStage.Complete);
        else if (Stage == OutpostStage.UnlockGate && gate.CanReach(transform.position) && input.InteractPressed)
            UnlockGate();
    }

    private void OnEnemyDied(Combatant enemy)
    {
        if (progress.defeated.Contains(enemy.name)) return;
        progress.defeated.Add(enemy.name);
        UpdateKillCounter();
        if (Stage == OutpostStage.ClearCourtyard && DefeatedCount == EnemyCount)
            SetStage(OutpostStage.ReturnToGuide);
        else
            inventory.SaveCheckpoint();
    }

    private void OnDialogueCompleted(DialogueNpc npc)
    {
        if (npc != guide) return;
        switch (Stage)
        {
            case OutpostStage.MeetGuide:
                SetStage(DefeatedCount == EnemyCount ? OutpostStage.ReturnToGuide : OutpostStage.ClearCourtyard);
                break;
            case OutpostStage.ReturnToGuide:
                // Changed 同步保存背包，此时快照必须已经包含领取后的任务阶段。
                progress.stage = OutpostStage.UnlockGate;
                if (!inventory.Backpack.TryAdd(key, 1))
                {
                    bagFull = true;
                    progress.stage = OutpostStage.ReturnToGuide;
                    return;
                }
                bagFull = false;
                RefreshGuide();
                break;
        }
    }

    private void UnlockGate()
    {
        progress.stage = OutpostStage.LeaveOutpost;
        if (!inventory.Backpack.TryRemove(key, 1))
        {
            SetStage(OutpostStage.ReturnToGuide);
            return;
        }
        gate.Open();
    }

    private void SetStage(OutpostStage next)
    {
        progress.stage = next;
        RefreshGuide();
        inventory.SaveCheckpoint();
    }

    private void RefreshGuide()
    {
        guide.SetDialogue(Stage switch
        {
            OutpostStage.MeetGuide => introduction,
            OutpostStage.ClearCourtyard => reminder,
            OutpostStage.ReturnToGuide => handIn,
            _ => farewell
        });
    }

    private string Capture() => JsonUtility.ToJson(progress);

    private void UpdateKillCounter() => clearObjective = $"击败驿站守卫　{DefeatedCount} / {EnemyCount}";

    public void RestartRun()
    {
        if (Stage == OutpostStage.Complete) UIManager.Instance.Scenes.StartNewGame();
    }

    private void OnDestroy()
    {
        if (dialogue is not null)
            EventCenter.Instance.RemoveEventListener<DialogueNpc>(E_EventType.DialogueCompleted, OnDialogueCompleted, dialogue);
        if (inventory != null)
        {
            inventory.CaptureCheckpoint = null;
            inventory.IsRequiredItem = null;
        }
        if (battle is null) return;
        foreach (Combatant enemy in battle.Enemies)
            EventCenter.Instance.RemoveEventListener<Combatant>(E_EventType.CombatantDied, OnEnemyDied, enemy);
    }
}
