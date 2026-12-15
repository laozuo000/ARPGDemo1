using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public enum InventoryLoadResult { Missing, Loaded, Unavailable }

/// <summary>以物品编号保存格子。背包容量可以增加，缩小时有物品的格子必须仍在范围内。</summary>
public sealed class InventorySaveStore
{
    private const int FormatVersion = 1;
    private readonly string path;
    private readonly Dictionary<string, ItemDefinition> items = new Dictionary<string, ItemDefinition>(StringComparer.Ordinal);
    private readonly string catalogError;
    private bool writeBlocked;
    private bool canReplaceFile;
    public string Checkpoint { get; set; }

    public static string DefaultPath => PathForSlot("backpack.json");

    public static string PathForSlot(string fileName)
    {
#if UNITY_EDITOR
        if (!string.IsNullOrEmpty(EditorPathOverride)) return EditorPathOverride;
#endif
        return Path.Combine(Application.persistentDataPath, Path.GetFileName(fileName));
    }

#if UNITY_EDITOR
    // 编辑器内可用独立的测试存档验证背包。
    public static string EditorPathOverride { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEditorPath() => EditorPathOverride = null;
#endif

    public InventorySaveStore(string path, IEnumerable<ItemDefinition> definitions)
    {
        this.path = Path.GetFullPath(path);
        foreach (ItemDefinition item in definitions)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.ItemId) || items.ContainsKey(item.ItemId))
            {
                catalogError = "物品配置缺少编号或有重复编号。";
                break;
            }
            items.Add(item.ItemId, item);
        }
    }

    public InventoryLoadResult Load(ItemContainer target)
    {
        // 解析失败时保留原文件，避免一次失败的载入覆盖先前的背包。
        writeBlocked = true;
        canReplaceFile = false;
        if (catalogError != null) return Unavailable(catalogError);
        try
        {
            SaveData data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
            if (data == null || data.version != FormatVersion || data.slots == null || data.capacity != data.slots.Length)
                return Unavailable("背包格式无效或版本不兼容。");

            var restored = new ItemStack[target.Capacity];
            for (int i = 0; i < data.slots.Length; i++)
            {
                SlotData slot = data.slots[i];
                if (string.IsNullOrEmpty(slot.itemId) && slot.count == 0) continue;
                if (i >= restored.Length || slot.count < 1 || string.IsNullOrEmpty(slot.itemId) ||
                    !items.TryGetValue(slot.itemId, out ItemDefinition item))
                    return Unavailable($"第 {i + 1} 格超出容量、物品已缺失或数量无效。");
                restored[i] = new ItemStack(item, slot.count);
            }

            if (!target.TryRestore(restored)) return Unavailable("物品与当前格子规则不匹配。");
            writeBlocked = false;
            canReplaceFile = true;
            Checkpoint = data.checkpoint;
            return InventoryLoadResult.Loaded;
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }
        catch (Exception exception) when (IsFileError(exception) || exception is ArgumentException)
        {
            return Unavailable(exception.Message);
        }
        writeBlocked = false;
        return InventoryLoadResult.Missing;
    }

    public bool Save(ItemContainer source)
    {
        if (writeBlocked || catalogError != null) return false;

        var data = new SaveData { version = FormatVersion, capacity = source.Capacity,
            slots = new SlotData[source.Capacity], checkpoint = Checkpoint };
        for (int i = 0; i < source.Capacity; i++)
        {
            ItemStack stack = source[i];
            if (stack.IsEmpty) continue;
            string id = stack.Item.ItemId;
            if (string.IsNullOrWhiteSpace(id) || !items.TryGetValue(id, out ItemDefinition item) || item != stack.Item)
            {
                Debug.LogWarning($"背包没有保存：第 {i + 1} 格的物品缺少对应配置。");
                return false;
            }
            data.slots[i] = new SlotData { itemId = id, count = stack.Count };
        }

        string temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(temporaryPath, JsonUtility.ToJson(data, true));
            if (canReplaceFile && File.Exists(path)) File.Replace(temporaryPath, path, null);
            else File.Move(temporaryPath, path);
            canReplaceFile = true;
            return true;
        }
        catch (Exception exception) when (IsFileError(exception))
        {
            Debug.LogWarning($"无法保存背包（{path}）：{exception.Message}");
            return false;
        }
        finally
        {
            try { File.Delete(temporaryPath); }
            catch (Exception exception) when (IsFileError(exception))
            {
                Debug.LogWarning($"无法清理背包临时文件：{exception.Message}");
            }
        }
    }

    private InventoryLoadResult Unavailable(string message)
    {
        Debug.LogWarning($"无法载入背包（{path}）：{message} 原存档将被保留。");
        return InventoryLoadResult.Unavailable;
    }

    private static bool IsFileError(Exception exception) =>
        exception is IOException || exception is UnauthorizedAccessException || exception is NotSupportedException;

    [Serializable]
    private sealed class SaveData
    {
        public int version;
        public string checkpoint;
        public int capacity;
        public SlotData[] slots;
    }

    [Serializable]
    private struct SlotData
    {
        public string itemId;
        public int count;
    }
}
