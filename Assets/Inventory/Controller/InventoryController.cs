using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>把背包界面的操作转为容器操作，负责游戏内的物品使用效果。</summary>
[DefaultExecutionOrder(-150)]
[DisallowMultipleComponent]
[RequireComponent(typeof(Combatant), typeof(PlayerInputReader), typeof(InventoryView))]
public sealed class InventoryController : MonoBehaviour
{
    [Serializable]
    private struct StartingItem
    {
        public ItemDefinition item;
        [Min(1)] public int count;
    }

    [SerializeField, Min(1)] private int capacity = 20;
    [SerializeField] private string saveFileName = "backpack.json";
    [Tooltip("首次打开这个存档时放入背包的物品。")]
    [SerializeField] private StartingItem[] startingItems = Array.Empty<StartingItem>();

    public ItemContainer Backpack { get; private set; }
    public bool IsOpen => ui != null && ui.IsOpen(UIScreen.Inventory);
    public bool BlocksGameplayInput => input != null && input.InventoryOwnsInput;
    public string SavedCheckpoint => save.Checkpoint;
    public Func<string> CaptureCheckpoint { private get; set; }
    public Func<ItemDefinition, bool> IsRequiredItem { private get; set; }
    public bool SaveFailed => saveFailed;

    private PlayerInputReader input;
    private Combatant owner;
    private InventoryView view;
    private UIManager ui;
    private InventorySaveStore save;
    private bool saveFailed;
    private int visibilityChangedFrame = -1;

    private void Awake()
    {
        owner = GetComponent<Combatant>();
        input = GetComponent<PlayerInputReader>();
        view = GetComponent<InventoryView>();
        ui = UIManager.Instance;
        Backpack = new ItemContainer(Mathf.Max(1, capacity));
        save = new InventorySaveStore(InventorySaveStore.PathForSlot(saveFileName), Resources.LoadAll<ItemDefinition>("Items"));
        InventoryLoadResult result = save.Load(Backpack);
        if (result != InventoryLoadResult.Loaded)
        {
            RestoreStartingItems();
            saveFailed = result == InventoryLoadResult.Unavailable || !save.Save(Backpack);
        }

        // 初始读档结束后再监听实际背包，临时容器的变化不会触发本角色存档。
        var events = EventCenter.Instance;
        events.AddEventListener<ItemContainer>(E_EventType.InventoryChanged, OnContentsChanged, Backpack);
        events.AddEventListener<Combatant>(E_EventType.CombatantDied, OnOwnerDied, owner);
        events.AddEventListener<InventoryMoveRequest>(E_EventType.InventoryMoveRequested, Move, view);
        events.AddEventListener<int>(E_EventType.InventoryUseRequested, Use, view);
        events.AddEventListener<int>(E_EventType.InventorySplitRequested, Split, view);
        events.AddEventListener<int>(E_EventType.InventoryDiscardRequested, DiscardOne, view);
        events.AddEventListener(E_EventType.InventorySortRequested, Sort, view);
        events.AddEventListener(E_EventType.InventoryCloseRequested, Close, view);
        events.AddEventListener<UIVisibilityChange>(E_EventType.UIVisibilityChanged, OnVisibilityChanged);
        view.CanUse = CanUse;
        view.Initialize(Backpack);
        view.SetOpen(IsOpen);
    }

    private void Update()
    {
        if (visibilityChangedFrame == Time.frameCount) return;
        if (input.InventoryTogglePressed)
            Toggle();
        else if (IsOpen && Keyboard.current?.escapeKey.wasPressedThisFrame == true && !view.DismissOverlay())
            Close();
    }

    public void Toggle() => SetOpen(!IsOpen);

    public void SetOpen(bool open)
    {
        if (ui == null || open == IsOpen) return;
        if (open)
        {
            if (isActiveAndEnabled && owner.IsAlive && !input.UiOwnsInput)
                ui.TryOpen(UIScreen.Inventory, input);
        }
        else ui.Close(UIScreen.Inventory);
    }

    private void OnVisibilityChanged(UIVisibilityChange change)
    {
        if (change.Screen != UIScreen.Inventory) return;
        visibilityChangedFrame = Time.frameCount;
        view.SetOpen(change.Visible);
        if (change.Visible && saveFailed) ReportSaveFailure();
    }

    private void Close() => SetOpen(false);
    private void OnOwnerDied(Combatant _) => Close();
    private void OnDisable() => Close();

    private void OnDestroy()
    {
        var events = EventCenter.Instance;
        events.RemoveEventListener<ItemContainer>(E_EventType.InventoryChanged, OnContentsChanged, Backpack);
        events.RemoveEventListener<Combatant>(E_EventType.CombatantDied, OnOwnerDied, owner);
        events.RemoveEventListener<InventoryMoveRequest>(E_EventType.InventoryMoveRequested, Move, view);
        events.RemoveEventListener<int>(E_EventType.InventoryUseRequested, Use, view);
        events.RemoveEventListener<int>(E_EventType.InventorySplitRequested, Split, view);
        events.RemoveEventListener<int>(E_EventType.InventoryDiscardRequested, DiscardOne, view);
        events.RemoveEventListener(E_EventType.InventorySortRequested, Sort, view);
        events.RemoveEventListener(E_EventType.InventoryCloseRequested, Close, view);
        events.RemoveEventListener<UIVisibilityChange>(E_EventType.UIVisibilityChanged, OnVisibilityChanged);
        if (!ReferenceEquals(view, null)) view.CanUse = null;
    }

    private void OnContentsChanged(ItemContainer _)
    {
        SaveCheckpoint();
        if (!IsOpen) return;
        view.Refresh();
        if (saveFailed) ReportSaveFailure();
    }

    public void SaveCheckpoint()
    {
        if (CaptureCheckpoint != null) save.Checkpoint = CaptureCheckpoint();
        saveFailed = !save.Save(Backpack);
    }

    public void RestoreStartingItems()
    {
        var initial = new ItemContainer(Backpack.Capacity);
        foreach (StartingItem entry in startingItems)
            if (entry.item == null || !initial.TryAdd(entry.item, entry.count))
                Debug.LogWarning("初始物品无效或超出容量。", this);
        var slots = new ItemStack[Backpack.Capacity];
        for (int i = 0; i < slots.Length; i++) slots[i] = initial[i];
        Backpack.TryRestore(slots);
    }

    private void ReportSaveFailure() => view.ShowFeedback("背包暂时无法存档，更改仅在本次游戏中生效。");

    private void Feedback(string message) =>
        view.ShowFeedback(saveFailed ? $"{message} 本次更改尚未保存。" : message);

    private bool HasItem(int index) =>
        index >= 0 && index < Backpack.Capacity && !Backpack[index].IsEmpty;

    private bool CanUse(int index) =>
        HasItem(index) && owner.IsAlive && Backpack[index].Item.Category == ItemCategory.Consumable &&
        Backpack[index].Item.HealAmount > 0;

    private void Use(int index)
    {
        if (!IsOpen || !CanUse(index)) return;
        ItemDefinition item = Backpack[index].Item;
        int restored = owner.TryHeal(item.HealAmount);
        if (restored == 0)
        {
            Feedback($"生命已满，未消耗{item.DisplayName}。");
            return;
        }
        Backpack.TryRemoveAt(index, 1);
        Feedback($"已使用{item.DisplayName}，恢复 {restored} 点生命。");
    }

    private void Move(InventoryMoveRequest request)
    {
        int source = request.SourceIndex;
        int target = request.TargetIndex;
        if (!IsOpen || source == target || !HasItem(source)) return;
        if (!Backpack.TryTransfer(source, Backpack, target, Backpack[source].Count))
            Feedback("无法移到这个格子。");
    }

    private void Split(int index)
    {
        if (!IsOpen || !HasItem(index)) return;
        int count = Backpack[index].Count / 2;
        if (count > 0 && Backpack.TrySplit(index, count))
            Feedback($"已将 {count} 个物品分到空格。");
        else
            Feedback("拆分需要至少两个物品和一个空格。");
    }

    private void DiscardOne(int index)
    {
        if (!IsOpen || !HasItem(index)) return;
        if (IsRequiredItem?.Invoke(Backpack[index].Item) == true)
        {
            Feedback("任务钥匙需要交给对应的门。");
            return;
        }
        string name = Backpack[index].Item.DisplayName;
        if (Backpack.TryRemoveAt(index, 1))
            Feedback($"已丢弃{name} ×1。");
    }

    private void Sort()
    {
        if (!IsOpen) return;
        Backpack.Sort();
        Feedback("已整理背包。");
    }
}
