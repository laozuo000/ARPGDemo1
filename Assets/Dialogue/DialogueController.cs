using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>选择附近可交谈的 NPC，维护当前对白，并在开始和结束时交还游戏输入。</summary>
[DefaultExecutionOrder(-145)]
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerInputReader), typeof(DialogueView))]
public sealed class DialogueController : MonoBehaviour
{
    [Tooltip("会遮挡玩家与 NPC 交谈的场景层。")]
    [SerializeField] private LayerMask obstructionMask = Physics.DefaultRaycastLayers;

    private PlayerInputReader input;
    private PlayerController playerController;
    private Combatant player;
    private DialogueView view;
    private UIManager ui;
    private Camera gameplayCamera;
    private DialogueDefinition conversation;
    private readonly Dictionary<Animator, AnimatorUpdateMode> previousAnimationModes = new();
    private int lastInteractionFrame = -1;
    private RaycastHit[] sightHits = new RaycastHit[8];

    public DialogueNpc NearbyNpc { get; private set; }
    public DialogueNpc CurrentNpc { get; private set; }
    public int CurrentLineIndex { get; private set; } = -1;
    public bool IsTalking => CurrentLineIndex >= 0;

    private void Awake()
    {
        input = GetComponent<PlayerInputReader>();
        playerController = GetComponent<PlayerController>();
        player = GetComponent<Combatant>();
        view = GetComponent<DialogueView>();
        gameplayCamera = Camera.main;
        view.Initialize(gameplayCamera);
        if (GetComponent<OutpostQuest>() != null && !TryGetComponent<ShopController>(out _))
            gameObject.AddComponent<ShopController>();
    }

    private void OnEnable()
    {
        if (player != null)
            EventCenter.Instance.AddEventListener<Combatant>(E_EventType.CombatantDied, OnPlayerDied, player);
        ui = UIManager.Instance;
        EventCenter.Instance.AddEventListener<UIVisibilityChange>(E_EventType.UIVisibilityChanged, OnScreenVisibilityChanged);
    }

    private void OnDisable()
    {
        if (player is not null)
            EventCenter.Instance.RemoveEventListener<Combatant>(E_EventType.CombatantDied, OnPlayerDied, player);
        EventCenter.Instance.RemoveEventListener<UIVisibilityChange>(E_EventType.UIVisibilityChanged, OnScreenVisibilityChanged);
        EndDialogue();
        SetNearby(null);
    }

    private void OnPlayerDied(Combatant _) => EndDialogue();

    private void OnScreenVisibilityChanged(UIVisibilityChange change)
    {
        if (!change.Visible && change.Screen == UIScreen.Dialogue) EndDialogue();
    }

    private void Update()
    {
        if (IsTalking)
        {
            if (CurrentNpc == null || !CurrentNpc.isActiveAndEnabled || conversation == null)
                EndDialogue();
            else if (input.DialogueAdvancePressed)
                Advance();
            return;
        }

        if (Time.timeScale <= 0f || input.InventoryOwnsInput || lastInteractionFrame == Time.frameCount ||
            (player != null && !player.IsAlive) || (playerController != null && !playerController.CanStartDialogue))
        {
            SetNearby(null);
            return;
        }
        SetNearby(FindNearbyNpc());
        if (NearbyNpc != null && input.InteractPressed)
            BeginDialogue(NearbyNpc);
    }

    private void SetNearby(DialogueNpc npc)
    {
        if (ReferenceEquals(NearbyNpc, npc)) return;
        NearbyNpc = npc;
        view.ShowPrompt(npc);
    }

    private DialogueNpc FindNearbyNpc()
    {
        if (gameplayCamera == null || !gameplayCamera.isActiveAndEnabled)
        {
            gameplayCamera = Camera.main;
            if (gameplayCamera == null) return null;
            view.Initialize(gameplayCamera);
        }
        DialogueNpc best = null;
        float bestScore = float.PositiveInfinity;
        var candidates = DialogueNpc.ActiveNpcs;
        for (int i = 0; i < candidates.Count; i++)
        {
            DialogueNpc npc = candidates[i];
            if (npc == null) continue;
            float distanceSq = (npc.transform.position - transform.position).sqrMagnitude;
            if (distanceSq > npc.InteractionRadius * npc.InteractionRadius || npc.Dialogue == null ||
                npc.Dialogue.NextLineAfter(-1) < 0) continue;

            Vector3 screen = gameplayCamera.WorldToViewportPoint(npc.PromptPosition);
            if (screen.z <= gameplayCamera.nearClipPlane || screen.x < 0f || screen.x > 1f ||
                screen.y < 0f || screen.y > 1f) continue;

            // 距离几乎相同时，优先选画面中心附近的 NPC。
            float score = distanceSq + 0.2f * ((Vector2)screen - new Vector2(0.5f, 0.5f)).sqrMagnitude;
            if (score >= bestScore || !HasLineOfSight(npc)) continue;
            best = npc;
            bestScore = score;
        }
        return best;
    }

    private bool HasLineOfSight(DialogueNpc npc)
    {
        Vector3 origin = transform.position + Vector3.up * 1.1f;
        Vector3 offset = npc.transform.position + Vector3.up * 1.1f - origin;
        float distance = offset.magnitude;
        if (distance <= 0.001f) return true;
        int count;
        while ((count = Physics.RaycastNonAlloc(origin, offset / distance, sightHits, distance,
                   obstructionMask, QueryTriggerInteraction.Ignore)) == sightHits.Length)
            Array.Resize(ref sightHits, sightHits.Length * 2);
        for (int i = 0; i < count; i++)
        {
            Transform hit = sightHits[i].collider.transform;
            if (!hit.IsChildOf(transform) && !hit.IsChildOf(npc.transform)) return false;
        }
        return true;
    }

    private void BeginDialogue(DialogueNpc npc)
    {
        if (ui == null) ui = UIManager.Instance;
        if (ui == null || input.UiOwnsInput) return;
        // 玩家转身需要仍持有场景输入，先摆好对话姿势，再由界面管理器暂停战斗。
        if (playerController != null) playerController.BeginDialoguePose(npc.transform);
        if (!ui.TryOpen(UIScreen.Dialogue, input)) return;
        CurrentNpc = npc;
        conversation = npc.Dialogue;
        CurrentLineIndex = conversation.NextLineAfter(-1);
        SetNearby(null);
        lastInteractionFrame = Time.frameCount;
        // 战斗暂停，交谈双方的骨骼动画按实际经过的时间播放。
        KeepAnimationsPlaying(gameObject);
        KeepAnimationsPlaying(npc.gameObject);
        ShowCurrentLine();
    }

    private void KeepAnimationsPlaying(GameObject participant)
    {
        foreach (Animator animator in participant.GetComponentsInChildren<Animator>())
        {
            if (!animator.isActiveAndEnabled || !previousAnimationModes.TryAdd(animator, animator.updateMode))
                continue;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        }
    }

    private void Advance()
    {
        if (!IsTalking || lastInteractionFrame == Time.frameCount) return;
        int next = conversation.NextLineAfter(CurrentLineIndex);
        if (next < 0)
        {
            DialogueNpc speaker = CurrentNpc;
            EndDialogue();
            EventCenter.Instance.EventTriggerFrom(this, E_EventType.DialogueCompleted, speaker);
            return;
        }
        lastInteractionFrame = Time.frameCount;
        CurrentLineIndex = next;
        ShowCurrentLine();
    }

    private void ShowCurrentLine() => view.ShowLine(conversation[CurrentLineIndex]);

    private void EndDialogue()
    {
        if (!IsTalking) return;
        lastInteractionFrame = Time.frameCount;
        CurrentLineIndex = -1;
        CurrentNpc = null;
        conversation = null;
        foreach (var entry in previousAnimationModes)
            if (entry.Key != null) entry.Key.updateMode = entry.Value;
        previousAnimationModes.Clear();
        view.HideDialogue();
        if (ui != null && ui.IsOpen(UIScreen.Dialogue)) ui.Close(UIScreen.Dialogue);
    }
}
