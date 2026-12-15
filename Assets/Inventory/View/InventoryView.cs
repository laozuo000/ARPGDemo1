using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>显示背包和鼠标交互，将物品操作提交给 InventoryController。</summary>
[DisallowMultipleComponent]
public sealed class InventoryView : MonoBehaviour
{
    public Func<int, bool> CanUse { get; set; }

    internal static readonly Color32 Ink = new Color32(240, 233, 216, 255);
    private static readonly Color32 Gold = new Color32(213, 178, 115, 255);
    private static readonly Color32 Muted = new Color32(200, 191, 169, 255);
    private static readonly Color32 PanelColor = new Color32(28, 30, 31, 255);
    private static readonly Vector2 TopLeft = new Vector2(0, 1);
    private const int Columns = 5;
    private const float RowHeight = 82f;
    private const float Gap = 6f;
    private const float HoverDelay = .42f;

    private ItemContainer container;
    private RectTransform overlay, window, content, menu, tooltip, ghost;
    private ScrollRect scroll;
    private GridLayoutGroup grid;
    private Text capacity, feedback, menuTitle, tipCategory, tipName, tipDescription, tipEffect, ghostCount;
    private Image ghostIcon;
    private Button use, split;
    private InventorySlotView[] slots;
    private Vector2 layoutSize, hoverPoint, menuPoint;
    private int selected = -1, menuSlot = -1, hoverSlot = -1, dragSource = -1, dropTarget = -1, dragPointerId;
    private float showHoverAt, hideFeedbackAt;
    private bool dragging;

    public void Initialize(ItemContainer model)
    {
        if (model == null) throw new ArgumentNullException(nameof(model));
        if (overlay != null)
        {
            if (slots.Length == model.Capacity)
            {
                container = model;
                Refresh();
                return;
            }
            SetOpen(false);
            overlay.gameObject.SetActive(false);
            Destroy(overlay.gameObject);
        }

        container = model;
        var backdrop = GameUI.Image("inventory-overlay", UIManager.Instance.InventoryRoot,
            new Color32(12, 15, 17, 144), true);
        overlay = backdrop.rectTransform;
        GameUI.Stretch(overlay);
        var trigger = backdrop.gameObject.AddComponent<EventTrigger>();
        var outsidePress = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
        outsidePress.callback.AddListener(data =>
        {
            var target = ((PointerEventData)data).pointerCurrentRaycast.gameObject;
            if (target != null && target.transform.IsChildOf(menu)) return;
            CloseMenu();
            CancelHover();
        });
        trigger.triggers.Add(outsidePress);

        window = GameUI.Image("inventory-window", overlay, PanelColor, true).rectTransform;
        GameUI.Place(window, Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, new Vector2(570, 410));
        var accent = GameUI.Image("inventory-window-rule", window, Gold);
        accent.rectTransform.anchorMin = TopLeft;
        accent.rectTransform.anchorMax = Vector2.one;
        accent.rectTransform.pivot = TopLeft;
        accent.rectTransform.sizeDelta = new Vector2(0, 3);
        accent.rectTransform.anchoredPosition = Vector2.zero;

        capacity = GameUI.Label("inventory-capacity", window, "", 15, Muted);
        feedback = GameUI.Label("inventory-feedback", window, "", 13, Ink);
        foreach (var label in new[] { capacity, feedback })
        {
            RectTransform r = label.rectTransform;
            r.anchorMin = TopLeft;
            r.anchorMax = Vector2.one;
            r.pivot = TopLeft;
            r.offsetMin = new Vector2(25, -49);
            r.offsetMax = new Vector2(-186, -9);
        }
        feedback.gameObject.SetActive(false);
        Button sort = MakeButton("inventory-sort", window, "整理物品", () =>
        {
            CloseMenu();
            CancelHover();
            EventCenter.Instance.EventTriggerFrom(this, E_EventType.InventorySortRequested);
        });
        GameUI.Place(sort.GetComponent<RectTransform>(), Vector2.one, Vector2.one,
            new Vector2(-82, -14), new Vector2(84, 29));
        Button close = MakeButton("inventory-close", window, "关闭",
            () => EventCenter.Instance.EventTriggerFrom(this, E_EventType.InventoryCloseRequested));
        GameUI.Place(close.GetComponent<RectTransform>(), Vector2.one, Vector2.one,
            new Vector2(-23, -14), new Vector2(52, 29));

        BuildGrid();
        BuildMenu();
        BuildTooltip();
        BuildGhost();
        Resize();
    }

    private void BuildGrid()
    {
        var viewport = GameUI.Image("inventory-scroll", window, Color.clear, true).rectTransform;
        GameUI.Stretch(viewport, 25, 14, 25, 52);
        viewport.gameObject.AddComponent<RectMask2D>();
        scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 28;
        scroll.viewport = viewport;
        content = GameUI.Rect("inventory-grid", viewport);
        content.anchorMin = TopLeft;
        content.anchorMax = Vector2.one;
        content.pivot = TopLeft;
        content.anchoredPosition = Vector2.zero;
        scroll.content = content;
        grid = content.gameObject.AddComponent<GridLayoutGroup>();
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = Columns;
        grid.spacing = Vector2.one * Gap;
        grid.childAlignment = TextAnchor.UpperLeft;
        slots = new InventorySlotView[container.Capacity];
        for (int index = 0; index < slots.Length; index++)
        {
            var tile = GameUI.Image($"slot-{index}", content, Color.white, true);
            var slot = tile.gameObject.AddComponent<InventorySlotView>();
            slot.Initialize(this, scroll, index);
            slots[index] = slot;
        }

        // 留在窗口右边距内，显示滚动条时五列格子的宽度不变。
        var track = GameUI.Image("inventory-scrollbar", window, new Color32(43, 45, 44, 255), true);
        var barRect = track.rectTransform;
        barRect.anchorMin = new Vector2(1, 0);
        barRect.anchorMax = Vector2.one;
        barRect.offsetMin = new Vector2(-20, 14);
        barRect.offsetMax = new Vector2(-10, -52);
        var handle = GameUI.Image("handle", barRect, Muted, true);
        GameUI.Stretch(handle.rectTransform);
        var bar = track.gameObject.AddComponent<Scrollbar>();
        bar.targetGraphic = handle;
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.handleRect = handle.rectTransform;
        scroll.verticalScrollbar = bar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
    }

    private void BuildMenu()
    {
        menu = GameUI.Image("item-menu", overlay, PanelColor, true).rectTransform;
        GameUI.Place(menu, TopLeft, TopLeft, Vector2.zero, new Vector2(150, 135));
        menuTitle = GameUI.Label("menu-title", menu, "", 14, Gold);
        PlaceTop(menuTitle.rectTransform, 9, 3, 130, 26);
        use = MakeButton("menu-use", menu, "使用", () => RequestMenuAction(E_EventType.InventoryUseRequested));
        split = MakeButton("menu-split", menu, "拆分一半", () => RequestMenuAction(E_EventType.InventorySplitRequested));
        var discard = MakeButton("menu-discard", menu, "丢弃一个",
            () => RequestMenuAction(E_EventType.InventoryDiscardRequested));
        PlaceTop(use.GetComponent<RectTransform>(), 7, 31, 136, 29);
        PlaceTop(split.GetComponent<RectTransform>(), 7, 64, 136, 29);
        PlaceTop(discard.GetComponent<RectTransform>(), 7, 97, 136, 29);
        menu.gameObject.SetActive(false);
    }

    private void BuildTooltip()
    {
        tooltip = GameUI.Image("item-tooltip", overlay, new Color32(35, 36, 34, 255)).rectTransform;
        GameUI.Place(tooltip, TopLeft, TopLeft, Vector2.zero, new Vector2(242, 104));
        tipCategory = GameUI.Label("tooltip-category", tooltip, "", 12, Gold);
        tipName = GameUI.Label("tooltip-name", tooltip, "", 19, Ink);
        tipName.fontStyle = FontStyle.Bold;
        tipDescription = GameUI.Label("tooltip-description", tooltip, "", 14, Ink, TextAnchor.UpperLeft);
        tipEffect = GameUI.Label("tooltip-effect", tooltip, "", 13, Gold);
        tooltip.gameObject.SetActive(false);
    }

    private void BuildGhost()
    {
        ghost = GameUI.Image("drag-ghost", overlay, new Color32(55, 50, 40, 238)).rectTransform;
        GameUI.Place(ghost, TopLeft, TopLeft, Vector2.zero, Vector2.one * 52);
        ghostIcon = GameUI.Image("drag-icon", ghost, Color.white);
        GameUI.Stretch(ghostIcon.rectTransform, 5, 5, 5, 5);
        ghostIcon.preserveAspect = true;
        ghostCount = GameUI.Label("drag-count", ghost, "", 13, Ink, TextAnchor.UpperRight);
        GameUI.Stretch(ghostCount.rectTransform, 2, 2, 3, 1);
        ghost.gameObject.SetActive(false);
    }

    private static Button MakeButton(string name, Transform parent, string title, Action clicked)
    {
        var surface = GameUI.Image(name, parent, Color.white, true);
        var button = surface.gameObject.AddComponent<Button>();
        button.targetGraphic = surface;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        var colors = button.colors;
        colors.normalColor = new Color32(55, 55, 49, 255);
        colors.highlightedColor = new Color32(82, 74, 55, 255);
        colors.pressedColor = new Color32(104, 88, 60, 255);
        colors.disabledColor = new Color32(46, 46, 44, 255);
        button.colors = colors;
        var label = GameUI.Label("text", surface.transform, title, 14, Ink, TextAnchor.MiddleCenter);
        GameUI.Stretch(label.rectTransform);
        button.onClick.AddListener(() => clicked());
        return button;
    }

    private static void PlaceTop(RectTransform r, float x, float y, float width, float height) =>
        GameUI.Place(r, TopLeft, TopLeft, new Vector2(x, -y), new Vector2(width, height));

    private void Resize()
    {
        layoutSize = overlay.rect.size;
        float width = Mathf.Min(570f, layoutSize.x * .94f);
        float height = Mathf.CeilToInt(slots.Length / (float)Columns) * (RowHeight + Gap) - Gap;
        window.sizeDelta = new Vector2(width, Mathf.Min(height + 66f, layoutSize.y * .94f));
        grid.cellSize = new Vector2(Mathf.Max(1, (width - 50f - (Columns - 1) * Gap) / Columns), RowHeight);
        content.sizeDelta = new Vector2(0, Mathf.Max(0, height));
        if (menuSlot >= 0) PlacePopup(menu, menuPoint, Vector2.zero);
        if (hoverSlot >= 0 && tooltip.gameObject.activeSelf) ShowTooltip();
    }

    public void SetOpen(bool open)
    {
        if (overlay == null) return;
        CloseMenu();
        CancelDrag();
        CancelHover();
        Select(-1);
        ClearFeedback();
        scroll.StopMovement();
        if (open)
        {
            Resize();
            scroll.verticalNormalizedPosition = 1;
            Refresh();
        }
        else
        {
            foreach (var slot in slots) slot.ClearHover();
        }
    }

    public void Refresh()
    {
        if (overlay == null || !overlay.gameObject.activeInHierarchy) return;
        CloseMenu();
        CancelHover();
        CancelDrag();
        int occupied = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            ItemStack stack = container[i];
            slots[i].Render(stack);
            if (!stack.IsEmpty) occupied++;
        }
        capacity.text = $"已用 {occupied} / {container.Capacity} 格";
        if (selected >= 0 && container[selected].IsEmpty) Select(-1);
    }

    private void LateUpdate()
    {
        if (overlay == null || !overlay.gameObject.activeInHierarchy) return;
        if (layoutSize != overlay.rect.size) Resize();
        if (hoverSlot >= 0 && !tooltip.gameObject.activeSelf && Time.unscaledTime >= showHoverAt)
            ShowTooltip();
        if (feedback.gameObject.activeSelf && Time.unscaledTime >= hideFeedbackAt)
            ClearFeedback();
    }

    public void ShowFeedback(string message)
    {
        if (overlay == null || !overlay.gameObject.activeInHierarchy) return;
        if (string.IsNullOrEmpty(message)) { ClearFeedback(); return; }
        feedback.text = message;
        capacity.gameObject.SetActive(false);
        feedback.gameObject.SetActive(true);
        hideFeedbackAt = Time.unscaledTime + 2.6f;
    }

    private void ClearFeedback()
    {
        feedback.gameObject.SetActive(false);
        capacity.gameObject.SetActive(true);
    }

    public bool DismissOverlay()
    {
        if (menuSlot >= 0) { CloseMenu(); return true; }
        if (dragSource >= 0) { CancelDrag(); return true; }
        return false;
    }

    private void Select(int index)
    {
        if (selected >= 0) slots[selected].SetSelected(false);
        selected = index;
        if (index >= 0) slots[index].SetSelected(true);
    }

    internal void PressSlot(int index, PointerEventData e)
    {
        if (dragSource >= 0) return;
        CloseMenu();
        CancelHover();
        Select(container[index].IsEmpty ? -1 : index);
        if (container[index].IsEmpty) return;
        if (e.button == PointerEventData.InputButton.Right)
        {
            OpenMenu(index, e.position);
            return;
        }
        if (e.button == PointerEventData.InputButton.Left)
        {
            dragSource = index;
            dragPointerId = e.pointerId;
        }
    }

    internal void ReleaseSlot(int index, PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left || dragSource != index ||
            dragPointerId != e.pointerId || dragging) return;
        CancelDrag();
        HoverSlot(index, e);
    }

    internal void BeginSlotDrag(int index, PointerEventData e)
    {
        if (dragSource != index || dragPointerId != e.pointerId) return;
        dragging = true;
        slots[index].SetDragging(true);
        ItemStack stack = container[index];
        ghostIcon.sprite = stack.Item.Icon;
        ghostIcon.enabled = ghostIcon.sprite != null;
        ghostCount.text = stack.Count > 1 ? stack.Count.ToString() : "";
        ghost.gameObject.SetActive(true);
        UpdateSlotDrag(index, e);
    }

    internal void UpdateSlotDrag(int index, PointerEventData e)
    {
        if (!dragging || dragSource != index || dragPointerId != e.pointerId) return;
        PlacePopup(ghost, e.position, new Vector2(8, -8));
        SetDropTarget(SlotUnderPointer(e));
    }

    internal void EndSlotDrag(int index, PointerEventData e)
    {
        if (!dragging || dragSource != index || dragPointerId != e.pointerId) return;
        int target = SlotUnderPointer(e);
        CancelDrag();
        if (target < 0) return;
        if (target != index)
            EventCenter.Instance.EventTriggerFrom(this, E_EventType.InventoryMoveRequested,
                new InventoryMoveRequest(index, target));
        HoverSlot(target, e);
    }

    private static int SlotUnderPointer(PointerEventData e)
    {
        GameObject hit = e.pointerCurrentRaycast.gameObject;
        var slot = hit == null ? null : hit.GetComponentInParent<InventorySlotView>();
        return slot != null ? slot.Index : -1;
    }

    private void SetDropTarget(int index)
    {
        if (index == dragSource) index = -1;
        if (dropTarget == index) return;
        if (dropTarget >= 0) slots[dropTarget].SetDropTarget(false);
        dropTarget = index;
        if (index >= 0) slots[index].SetDropTarget(true);
    }

    private void CancelDrag()
    {
        if (dragSource >= 0) slots[dragSource].SetDragging(false);
        SetDropTarget(-1);
        dragSource = -1;
        dragging = false;
        ghost.gameObject.SetActive(false);
    }

    internal void HoverSlot(int index, PointerEventData e)
    {
        if (menuSlot >= 0 || dragSource >= 0 || container[index].IsEmpty) return;
        hoverPoint = e.position;
        if (hoverSlot != index)
        {
            CancelHover();
            hoverSlot = index;
            showHoverAt = Time.unscaledTime + HoverDelay;
        }
        if (tooltip.gameObject.activeSelf)
            PlacePopup(tooltip, hoverPoint, new Vector2(16, -18));
    }

    internal void LeaveSlot(int index)
    {
        if (hoverSlot == index) CancelHover();
    }

    private void CancelHover()
    {
        hoverSlot = -1;
        tooltip.gameObject.SetActive(false);
    }

    private static string CategoryLabel(ItemCategory category)
    {
        switch (category)
        {
            case ItemCategory.Consumable: return "消耗品";
            case ItemCategory.Currency: return "货币";
            case ItemCategory.Key: return "钥匙";
            case ItemCategory.Equipment: return "装备";
            case ItemCategory.TradeGoods: return "商品";
            default: return "物品";
        }
    }

    private void ShowTooltip()
    {
        ItemDefinition item = container[hoverSlot].Item;
        if (item == null) { CancelHover(); return; }
        float width = Mathf.Min(242f, overlay.rect.width * .92f);
        float textWidth = Mathf.Max(1, width - 28);
        tipCategory.text = CategoryLabel(item.Category);
        tipName.text = item.DisplayName;
        tipDescription.text = item.Description;
        tipDescription.horizontalOverflow = HorizontalWrapMode.Wrap;
        tooltip.gameObject.SetActive(true);
        PlaceTop(tipCategory.rectTransform, 14, 8, textWidth, 19);
        PlaceTop(tipName.rectTransform, 14, 27, textWidth, 30);
        PlaceTop(tipDescription.rectTransform, 14, 61, textWidth, 20);
        float bodyHeight = Mathf.Max(19, Mathf.Ceil(tipDescription.preferredHeight));
        tipDescription.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, bodyHeight);
        bool heals = item.Category == ItemCategory.Consumable && item.HealAmount > 0;
        tipEffect.gameObject.SetActive(heals);
        if (heals)
        {
            tipEffect.text = $"使用后最多恢复 {item.HealAmount} 点生命";
            PlaceTop(tipEffect.rectTransform, 14, 66 + bodyHeight, textWidth, 20);
        }
        tooltip.sizeDelta = new Vector2(width, 72 + bodyHeight + (heals ? 25 : 0));
        PlacePopup(tooltip, hoverPoint, new Vector2(16, -18));
    }

    private void OpenMenu(int index, Vector2 position)
    {
        menuSlot = index;
        menuPoint = position;
        ItemStack stack = container[index];
        menuTitle.text = stack.Item.DisplayName;
        SetAvailable(use, CanUse?.Invoke(index) == true);
        SetAvailable(split, stack.Count > 1 && container.FirstEmptyFor(stack.Item) >= 0);
        menu.gameObject.SetActive(true);
        PlacePopup(menu, menuPoint, Vector2.zero);
    }

    private static void SetAvailable(Button button, bool available)
    {
        button.interactable = available;
        button.GetComponentInChildren<Text>(true).color = available ? Ink : new Color32(149, 143, 129, 255);
    }

    private void CloseMenu()
    {
        menuSlot = -1;
        menu.gameObject.SetActive(false);
    }

    private void RequestMenuAction(E_EventType request)
    {
        int index = menuSlot;
        CloseMenu();
        if (index >= 0) EventCenter.Instance.EventTriggerFrom(this, request, index);
    }

    private void PlacePopup(RectTransform popup, Vector2 screenPoint, Vector2 offset)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(overlay, screenPoint, null, out var local)) return;
        Rect area = overlay.rect;
        float x = local.x - area.xMin + offset.x;
        float y = area.yMax - local.y - offset.y;
        popup.anchoredPosition = new Vector2(
            Mathf.Clamp(x, 4, Mathf.Max(4, area.width - popup.rect.width - 4)),
            -Mathf.Clamp(y, 4, Mathf.Max(4, area.height - popup.rect.height - 4)));
    }

    private void OnDestroy()
    {
        if (overlay != null) Destroy(overlay.gameObject);
    }

    private void OnApplicationFocus(bool focused)
    {
        if (focused || overlay == null || !overlay.gameObject.activeInHierarchy) return;
        CancelDrag();
        CancelHover();
    }
}
