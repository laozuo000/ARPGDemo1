using UnityEngine;

/// <summary>驿站货架上的旅行商品，价格随各自的物品资源配置。</summary>
[CreateAssetMenu(menuName = "ARPG/Shop/Trade Good", fileName = "NewTradeGood")]
public sealed class ShopItemDefinition : ItemDefinition
{
    [SerializeField, Range(3, 15)] private int unitPrice = 3;

    public int UnitPrice => unitPrice;
}
