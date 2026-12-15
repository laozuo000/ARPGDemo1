using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>只允许在引路人身边开店。单次交易由背包统一检查、扣款和入包。</summary>
[DefaultExecutionOrder(-80)]
[DisallowMultipleComponent]
public sealed class ShopController : MonoBehaviour
{
    private DialogueController dialogue;
    private OutpostQuest quest;
    private PlayerController player;
    private Combatant owner;
    private PlayerInputReader input;
    private InventoryController inventory;
    private ItemContainer backpack;
    private ShopCatalog catalog;
    private UIManager ui;
    private ShopView view;

    public bool IsOpen => view != null && ui != null && ui.IsOpen(UIScreen.Shop);

    private void Awake()
    {
        dialogue = GetComponent<DialogueController>();
        quest = GetComponent<OutpostQuest>();
        player = GetComponent<PlayerController>();
        owner = GetComponent<Combatant>();
        input = GetComponent<PlayerInputReader>();
        inventory = GetComponent<InventoryController>();
    }

    private void Update()
    {
        if (IsOpen)
        {
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true ||
                dialogue == null || !dialogue.isActiveAndEnabled ||
                quest == null || quest.Guide == null || !quest.Guide.isActiveAndEnabled)
                Close();
            return;
        }
        if (input != null && input.TradePressed)
            TryOpen();
    }

    public bool TryOpen()
    {
        if (!isActiveAndEnabled || IsOpen || input == null || input.UiOwnsInput ||
            player == null || !player.CanStartDialogue || owner == null || !owner.IsAlive ||
            inventory == null || inventory.Backpack == null)
            return false;
        if (dialogue == null || !dialogue.isActiveAndEnabled || dialogue.IsTalking ||
            quest == null || quest.Guide == null || !quest.Guide.isActiveAndEnabled ||
            dialogue.NearbyNpc != quest.Guide)
            return false;

        if (view == null)
        {
            catalog = ShopCatalog.Load();
            if (catalog == null || catalog.Currency == null || catalog.Offers.Count == 0)
                return false;
            ui = UIManager.Instance;
            backpack = inventory.Backpack;
            view = new ShopView(ui.ShopRoot, catalog);
            EventCenter.Instance.AddEventListener<int>(E_EventType.ShopBuyRequested, Buy, view);
            EventCenter.Instance.AddEventListener(E_EventType.ShopCloseRequested, Close, view);
            EventCenter.Instance.AddEventListener<ItemContainer>(E_EventType.InventoryChanged, OnInventoryChanged, backpack);
            EventCenter.Instance.AddEventListener<Combatant>(E_EventType.CombatantDied, OnPlayerDied, owner);
        }

        if (!ui.TryOpen(UIScreen.Shop, input)) return false;
        view.Refresh(backpack);
        view.ShowFeedback(inventory.SaveFailed ? "存档暂时不可用，交易只在本次游戏中生效。" : "", inventory.SaveFailed);
        return true;
    }

    private void OnInventoryChanged(ItemContainer changed)
    {
        if (IsOpen) view.Refresh(changed);
    }

    private void OnPlayerDied(Combatant defeated) => Close();

    private void Buy(int index)
    {
        if (!IsOpen || index < 0 || index >= catalog.Offers.Count) return;
        ShopOffer offer = catalog.Offers[index];
        int balance = backpack.CountOf(catalog.Currency);
        if (balance < offer.Price)
        {
            view.ShowFeedback($"金币不足，还差 {offer.Price - balance} 枚金币。", true);
            return;
        }
        if (!backpack.TryPurchase(catalog.Currency, offer.Price, offer.Item))
        {
            view.ShowFeedback("背包已满，请先整理背包。", true);
            return;
        }

        string message = $"已购买 {offer.Item.DisplayName} ×1，花费 {offer.Price} 枚金币。";
        if (inventory.SaveFailed) message += " 本次交易尚未保存。";
        view.ShowFeedback(message, inventory.SaveFailed);
    }

    public void Close()
    {
        if (IsOpen) ui.Close(UIScreen.Shop);
    }

    private void OnDisable()
    {
        if (view == null) return;
        Close();
        EventCenter.Instance.RemoveEventListener<int>(E_EventType.ShopBuyRequested, Buy, view);
        EventCenter.Instance.RemoveEventListener(E_EventType.ShopCloseRequested, Close, view);
        EventCenter.Instance.RemoveEventListener<ItemContainer>(E_EventType.InventoryChanged, OnInventoryChanged, backpack);
        EventCenter.Instance.RemoveEventListener<Combatant>(E_EventType.CombatantDied, OnPlayerDied, owner);
        view.Dispose();
        view = null;
        backpack = null;
    }
}
