/// <summary>一个格子的只读内容。空格的数量为 0。</summary>
public readonly struct ItemStack
{
    public ItemDefinition Item { get; }
    public int Count { get; }
    public bool IsEmpty => Item == null;

    internal ItemStack(ItemDefinition item, int count)
    {
        Item = count > 0 ? item : null;
        Count = Item != null ? count : 0;
    }
}
