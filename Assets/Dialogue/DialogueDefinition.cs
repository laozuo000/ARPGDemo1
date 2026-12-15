using System;
using UnityEngine;

[Serializable]
public struct DialogueLine
{
    [SerializeField] private string speaker;
    [SerializeField, TextArea(2, 5)] private string text;

    public string Speaker => speaker;
    public string Text => text;
}

/// <summary>一段可复用的对话资产。每次交谈的进度保存在玩家的 DialogueController 中。</summary>
[CreateAssetMenu(menuName = "ARPG/Dialogue/Conversation", fileName = "NewDialogue")]
public sealed class DialogueDefinition : ScriptableObject
{
    [SerializeField] private DialogueLine[] lines = Array.Empty<DialogueLine>();

    public int Count => lines == null ? 0 : lines.Length;
    public DialogueLine this[int index] => lines[index];

    public int NextLineAfter(int index)
    {
        for (int i = index + 1; i < Count; i++)
            if (!string.IsNullOrWhiteSpace(lines[i].Text)) return i;
        return -1;
    }
}
