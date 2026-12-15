using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>绘制一个格子，把带有索引的指针操作交给背包视图。</summary>
[DisallowMultipleComponent]
public sealed class InventorySlotView : MonoBehaviour, IPointerDownHandler,
    IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private InventoryView inventory;
    private ScrollRect scroller;
    private int index;
    private Image edge, surface, icon;
    private Text itemName, quantity;
    private CanvasGroup group;
    private bool filled, selected, hovered, dropTarget;
    private bool scrolling;

    internal void Initialize(InventoryView owner, ScrollRect scroll, int slotIndex)
    {
        inventory = owner;
        scroller = scroll;
        index = slotIndex;
        edge = GetComponent<Image>();
        group = gameObject.AddComponent<CanvasGroup>();
        surface = GameUI.Image("slot-surface", transform, Color.white);
        GameUI.Stretch(surface.rectTransform, 1, 1, 1, 1);

        icon = GameUI.Image("slot-icon", transform, Color.white);
        icon.preserveAspect = true;
        GameUI.Place(icon.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, 6), new Vector2(52, 50));
        itemName = GameUI.Label("slot-name", transform, "", 12, InventoryView.Ink, TextAnchor.LowerCenter);
        GameUI.Stretch(itemName.rectTransform, 2, 4, 2, 0);
        quantity = GameUI.Label("slot-count", transform, "", 13, InventoryView.Ink, TextAnchor.UpperRight);
        quantity.fontStyle = FontStyle.Bold;
        GameUI.Stretch(quantity.rectTransform, 2, 0, 5, 2);
        var shadow = quantity.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, .85f);
        shadow.effectDistance = new Vector2(1, -1);
    }

    internal void Render(ItemStack stack)
    {
        filled = !stack.IsEmpty;
        icon.sprite = filled ? stack.Item.Icon : null;
        icon.enabled = icon.sprite != null;
        itemName.text = filled ? stack.Item.DisplayName : "";
        quantity.text = stack.Count > 1 ? stack.Count.ToString() : "";
        ApplyColors();
    }

    internal void SetSelected(bool value) { selected = value; ApplyColors(); }
    internal void SetDropTarget(bool value) { dropTarget = value; ApplyColors(); }
    internal void SetDragging(bool value) => group.alpha = value ? .42f : 1f;

    internal void ClearHover()
    {
        hovered = false;
        ApplyColors();
    }

    private void ApplyColors()
    {
        if (edge == null) return;
        edge.color = dropTarget ? new Color32(255, 223, 153, 255)
            : selected ? new Color32(220, 187, 123, 255)
            : hovered ? new Color32(178, 151, 104, 255)
            : filled ? new Color32(95, 88, 72, 255) : new Color32(63, 64, 60, 255);
        surface.color = dropTarget ? new Color32(82, 72, 54, 255)
            : hovered ? new Color32(56, 54, 46, 255)
            : filled ? new Color32(47, 46, 43, 255) : new Color32(35, 37, 38, 255);
    }

    public void OnPointerDown(PointerEventData e) => inventory.PressSlot(index, e);
    public void OnPointerUp(PointerEventData e) => inventory.ReleaseSlot(index, e);
    public void OnPointerEnter(PointerEventData e)
    {
        hovered = true;
        ApplyColors();
        inventory.HoverSlot(index, e);
    }

    public void OnPointerExit(PointerEventData e)
    {
        ClearHover();
        inventory.LeaveSlot(index);
    }

    public void OnPointerMove(PointerEventData e) => inventory.HoverSlot(index, e);

    public void OnBeginDrag(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left) return;
        scrolling = !filled;
        if (scrolling) scroller.OnBeginDrag(e);
        else inventory.BeginSlotDrag(index, e);
    }

    public void OnDrag(PointerEventData e)
    {
        if (scrolling) scroller.OnDrag(e);
        else inventory.UpdateSlotDrag(index, e);
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (scrolling) scroller.OnEndDrag(e);
        else inventory.EndSlotDrag(index, e);
        scrolling = false;
    }

    internal int Index => index;
}
