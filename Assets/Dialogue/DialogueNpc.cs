using System.Collections.Generic;
using UnityEngine;

/// <summary>挂在 NPC 根节点上，指定可交谈距离和要播放的对白。</summary>
[DisallowMultipleComponent]
public sealed class DialogueNpc : MonoBehaviour
{
    [SerializeField] private DialogueDefinition dialogue;
    [SerializeField, Min(0.2f)] private float interactionRadius = 3f;
    [Tooltip("交谈提示相对于 NPC 脚底的高度。")]
    [SerializeField, Min(0f)] private float promptHeight = 2.1f;

    private static readonly List<DialogueNpc> activeNpcs = new List<DialogueNpc>();

    public DialogueDefinition Dialogue => dialogue;
    public void SetDialogue(DialogueDefinition value) => dialogue = value;
    public float InteractionRadius => interactionRadius;
    public Vector3 PromptPosition => transform.position + Vector3.up * promptHeight;
    internal static IReadOnlyList<DialogueNpc> ActiveNpcs => activeNpcs;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void RemoveStaleEntries()
    {
        // 关闭场景和域重载时，仍在场景中的 NPC 可以保留，无效的上次游戏引用必须释放。
        activeNpcs.RemoveAll(npc => npc == null || !npc.isActiveAndEnabled);
    }

    private void OnEnable()
    {
        if (!activeNpcs.Contains(this)) activeNpcs.Add(this);
    }

    private void OnDisable() => activeNpcs.Remove(this);
}
