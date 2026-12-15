using UnityEngine;

public enum ItemCategory
{
    Consumable,
    Currency,
    Key,
    Equipment,
    TradeGoods
}

/// <summary>同一种物品共享一份配置；每一叠的数量保存在容器格子里。</summary>
[CreateAssetMenu(menuName = "ARPG/Inventory/Item Definition", fileName = "NewItem")]
public class ItemDefinition : ScriptableObject
{
    [Tooltip("稳定的物品编号，例如 health_potion。")]
    [SerializeField] private string itemId;
    [SerializeField] private string displayName;
    [SerializeField, TextArea(2, 5)] private string description;
    [SerializeField] private Sprite icon;
    [SerializeField] private ItemCategory category;
    [SerializeField, Min(1)] private int maxStack = 1;
    [Tooltip("使用此消耗品时恢复的生命值。")]
    [SerializeField, Min(0)] private int healAmount;

    public string ItemId => itemId;
    public string DisplayName => displayName;
    public string Description => description;
    public Sprite Icon => icon == null && category == ItemCategory.TradeGoods
        ? ShopItemIcons.Get(itemId)
        : icon;
    public ItemCategory Category => category;
    public int MaxStack => Mathf.Max(1, maxStack);
    public int HealAmount => Mathf.Max(0, healAmount);
}
