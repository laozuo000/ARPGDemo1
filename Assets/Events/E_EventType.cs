/// <summary>游戏通知的名称。每个事件的参数类型在 EventCenter 注册表中固定。</summary>
public enum E_EventType
{
    WindupStarted,
    SwingStarted,
    HitReceived,
    CombatantDamaged,
    CombatantDied,

    DialogueCompleted,
    UIVisibilityChanged,

    InventoryChanged,
    InventoryMoveRequested,
    InventoryUseRequested,
    InventorySplitRequested,
    InventoryDiscardRequested,
    InventorySortRequested,
    InventoryCloseRequested,

    ShopBuyRequested,
    ShopCloseRequested
}

public readonly struct InventoryMoveRequest
{
    public int SourceIndex { get; }
    public int TargetIndex { get; }

    public InventoryMoveRequest(int sourceIndex, int targetIndex)
    {
        SourceIndex = sourceIndex;
        TargetIndex = targetIndex;
    }
}

public readonly struct UIVisibilityChange
{
    public UIScreen Screen { get; }
    public bool Visible { get; }

    public UIVisibilityChange(UIScreen screen, bool visible)
    {
        Screen = screen;
        Visible = visible;
    }
}
