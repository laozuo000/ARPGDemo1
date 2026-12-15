using System;
using System.Collections.Generic;

/// <summary>通用物品容器。可以为每个格子指定收纳条件，并限制一格可放的数量。</summary>
public sealed class ItemContainer
{
    private readonly ItemStack[] slots;
    private readonly Func<int, ItemDefinition, bool> acceptsItem;
    private readonly int slotStackLimit;

    public int Capacity => slots.Length;
    public ItemStack this[int index] => slots[index];

    private void NotifyChanged() =>
        EventCenter.Instance.EventTriggerFrom(this, E_EventType.InventoryChanged, this);

    public ItemContainer(int capacity, Func<int, ItemDefinition, bool> acceptsItem = null,
        int slotStackLimit = int.MaxValue)
    {
        if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
        if (slotStackLimit < 1) throw new ArgumentOutOfRangeException(nameof(slotStackLimit));

        slots = new ItemStack[capacity];
        this.acceptsItem = acceptsItem;
        this.slotStackLimit = slotStackLimit;
    }

    private bool InBounds(int index) => index >= 0 && index < Capacity;

    private bool Accepts(int index, ItemDefinition item) =>
        item != null && (acceptsItem == null || acceptsItem(index, item));

    private int StackLimit(ItemDefinition item) => Math.Min(item.MaxStack, slotStackLimit);

    private int SpaceFor(int index, ItemDefinition item)
    {
        ItemStack slot = slots[index];
        if ((!slot.IsEmpty && slot.Item != item) || !Accepts(index, item)) return 0;
        return Math.Max(0, StackLimit(item) - slot.Count);
    }

    public int FirstEmptyFor(ItemDefinition item)
    {
        for (int i = 0; i < Capacity; i++)
            if (slots[i].IsEmpty && Accepts(i, item)) return i;
        return -1;
    }

    public int CountOf(ItemDefinition item)
    {
        if (item == null) return 0;
        long total = 0;
        foreach (ItemStack slot in slots)
            if (slot.Item == item) total += slot.Count;
        return (int)Math.Min(total, int.MaxValue);
    }

    /// <summary>整批放得下才写入。优先补满已有的堆叠，再占用空格。</summary>
    public bool TryAdd(ItemDefinition item, int count)
    {
        if (item == null || count <= 0) return false;
        long space = 0;
        for (int i = 0; i < Capacity && space < count; i++)
            space += SpaceFor(i, item);
        if (space < count) return false;

        int remaining = Fill(item, count, emptySlots: false);
        Fill(item, remaining, emptySlots: true);
        NotifyChanged();
        return true;
    }

    private int Fill(ItemDefinition item, int remaining, bool emptySlots)
    {
        for (int i = 0; i < Capacity && remaining > 0; i++)
        {
            if (slots[i].IsEmpty != emptySlots) continue;
            int added = Math.Min(remaining, SpaceFor(i, item));
            if (added == 0) continue;
            slots[i] = new ItemStack(item, slots[i].Count + added);
            remaining -= added;
        }
        return remaining;
    }

    public bool TryRemoveAt(int index, int count)
    {
        if (!InBounds(index) || count <= 0 || slots[index].Count < count) return false;
        ItemStack slot = slots[index];
        slots[index] = new ItemStack(slot.Item, slot.Count - count);
        NotifyChanged();
        return true;
    }

    /// <summary>按物品扣除，可跨多格。物品不足时保留原数量。</summary>
    public bool TryRemove(ItemDefinition item, int count)
    {
        if (count <= 0 || CountOf(item) < count) return false;
        RemoveFromStacks(item, count);
        NotifyChanged();
        return true;
    }

    private void RemoveFromStacks(ItemDefinition item, int count)
    {
        for (int i = Capacity - 1; i >= 0 && count > 0; i--)
        {
            ItemStack slot = slots[i];
            if (slot.Item != item) continue;
            int removed = Math.Min(count, slot.Count);
            slots[i] = new ItemStack(item, slot.Count - removed);
            count -= removed;
        }
    }

    /// <summary>先在副本上完成付款与入包，成功后一次性提交并通知存档。</summary>
    public bool TryPurchase(ItemDefinition currency, int unitPrice, ItemDefinition item, int quantity = 1)
    {
        if (currency == null || currency.Category != ItemCategory.Currency || item == null ||
            item == currency || unitPrice <= 0 || quantity <= 0) return false;

        long total = (long)unitPrice * quantity;
        if (CountOf(currency) < total) return false;

        var draft = new ItemContainer(Capacity, acceptsItem, slotStackLimit);
        Array.Copy(slots, draft.slots, Capacity);
        int remaining = draft.Fill(item, quantity, emptySlots: false);
        remaining = draft.Fill(item, remaining, emptySlots: true);
        int due = (int)total;

        // 没有空格时，优先付清能放商品的最小钱堆，避免拆开的金币挡住商品。
        while (remaining > 0)
        {
            int index = draft.FindPaymentSlot(currency, item, due);
            if (index < 0) return false;
            due -= draft.slots[index].Count;
            int added = Math.Min(remaining, StackLimit(item));
            draft.slots[index] = new ItemStack(item, added);
            remaining -= added;
        }

        draft.RemoveFromStacks(currency, due);
        Array.Copy(draft.slots, slots, Capacity);
        NotifyChanged();
        return true;
    }

    private int FindPaymentSlot(ItemDefinition currency, ItemDefinition item, int due)
    {
        int best = -1;
        for (int i = 0; i < Capacity; i++)
        {
            ItemStack stack = slots[i];
            if (stack.Item != currency || stack.Count > due || !Accepts(i, item)) continue;
            if (best < 0 || stack.Count < slots[best].Count) best = i;
        }
        return best;
    }

    /// <summary>拖放会填满目标格，余量留在原格。拖到不同物品上时，仅允许合法的整叠交换。</summary>
    public bool TryTransfer(int sourceIndex, ItemContainer destination, int destinationIndex, int count)
    {
        if (destination == null || !InBounds(sourceIndex) || !destination.InBounds(destinationIndex))
            return false;
        if (destination == this && sourceIndex == destinationIndex) return false;

        ItemStack source = slots[sourceIndex];
        ItemStack target = destination.slots[destinationIndex];
        if (count <= 0 || count > source.Count || !destination.Accepts(destinationIndex, source.Item))
            return false;

        if (target.IsEmpty || source.Item == target.Item)
        {
            int moved = Math.Min(count, destination.StackLimit(source.Item) - target.Count);
            if (moved <= 0) return false;
            slots[sourceIndex] = new ItemStack(source.Item, source.Count - moved);
            destination.slots[destinationIndex] = new ItemStack(source.Item, target.Count + moved);
        }
        else
        {
            if (count != source.Count || source.Count > destination.StackLimit(source.Item) ||
                !Accepts(sourceIndex, target.Item) || target.Count > StackLimit(target.Item))
                return false;
            slots[sourceIndex] = target;
            destination.slots[destinationIndex] = source;
        }

        NotifyChanged();
        if (destination != this) destination.NotifyChanged();
        return true;
    }

    public bool TrySplit(int index, int count)
    {
        if (!InBounds(index) || count <= 0 || count >= slots[index].Count) return false;
        int empty = FirstEmptyFor(slots[index].Item);
        return TryTransfer(index, this, empty, count);
    }

    /// <summary>从存档恢复每格的位置。任意一格不符合规则，整个容器保持原样。</summary>
    public bool TryRestore(IReadOnlyList<ItemStack> contents)
    {
        if (contents == null || contents.Count != Capacity) return false;
        var restored = new ItemStack[Capacity];
        bool changed = false;
        for (int i = 0; i < Capacity; i++)
        {
            ItemStack entry = contents[i];
            if (entry.IsEmpty ? entry.Count != 0 :
                entry.Count < 1 || entry.Count > StackLimit(entry.Item) || !Accepts(i, entry.Item))
                return false;
            restored[i] = entry;
            if (entry.Item != slots[i].Item || entry.Count != slots[i].Count) changed = true;
        }
        if (changed)
        {
            Array.Copy(restored, slots, Capacity);
            NotifyChanged();
        }
        return true;
    }

    /// <summary>先合堆，再按物品类别和编号排列。受限格始终只接收适合它的物品。</summary>
    public void Sort()
    {
        bool changed = false;
        for (int i = 0; i < Capacity; i++)
        {
            ItemStack first = slots[i];
            if (first.IsEmpty) continue;
            int limit = StackLimit(first.Item);
            for (int j = i + 1; first.Count < limit && j < Capacity; j++)
            {
                ItemStack next = slots[j];
                if (first.Item != next.Item) continue;
                int moved = Math.Min(next.Count, limit - first.Count);
                first = new ItemStack(first.Item, first.Count + moved);
                slots[i] = first;
                slots[j] = new ItemStack(next.Item, next.Count - moved);
                changed = true;
            }
        }

        for (int i = 0; i < Capacity; i++)
        {
            int best = i;
            for (int j = i + 1; j < Capacity; j++)
            {
                if (slots[j].IsEmpty || Compare(slots[j], slots[best]) >= 0) continue;
                if (Accepts(i, slots[j].Item) && (slots[i].IsEmpty || Accepts(j, slots[i].Item)))
                    best = j;
            }
            if (best == i) continue;
            (slots[i], slots[best]) = (slots[best], slots[i]);
            changed = true;
        }
        if (changed) NotifyChanged();
    }

    private static int Compare(ItemStack a, ItemStack b)
    {
        if (b.IsEmpty) return -1;
        int category = a.Item.Category.CompareTo(b.Item.Category);
        if (category != 0) return category;
        int id = string.CompareOrdinal(a.Item.ItemId, b.Item.ItemId);
        return id != 0 ? id : b.Count.CompareTo(a.Count);
    }
}
