using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>按 F1 观察状态机和动画窗口。只读战斗数据，不接管角色输入或游戏时间。</summary>
[DefaultExecutionOrder(110)]
[DisallowMultipleComponent]
public sealed class CombatInspectorHUD : MonoBehaviour
{
    private static readonly Color32 Mint = new(116, 220, 187, 255);
    private static readonly Color32 Amber = new(245, 176, 92, 255);
    private static readonly Color32 Muted = new(186, 199, 194, 255);
    private static readonly Vector2 LeftTop = Vector2.up;
    private PlayerController player;
    private ThirdPersonCamera rig;
    private Combatant owner;
    private RectTransform root, panel, activeWindow, cancelWindow, cursor;
    private Text motion, targetInfo, action, windowInfo, message, status;
    private Transform lastTarget;
    private EnemyController targetAI;
    private Combatant targetFighter;
    private float refreshAt, messageUntil;
    private bool expanded;
    private int dodges;
    private AttackDefinition lastMove;
    private bool lastRolling, lastVisible;
    private string lastState;
    private int lastPercent = -1;

    public void Bind(PlayerController controller, ThirdPersonCamera cameraRig, Combatant fighter)
    {
        player = controller;
        rig = cameraRig;
        owner = fighter;
        owner.DodgeSucceeded += OnEvaded;
        root = GameUI.Rect("Combat inspection", UIManager.Instance.HudRoot);
        GameUI.Place(root, new Vector2(.03f, .96f), LeftTop, new Vector2(0, -61), new Vector2(266, 212));
        message = Line(root, "combat-note", 0, 15, Mint);
        message.fontStyle = FontStyle.Bold;
        var shadow = message.gameObject.AddComponent<Shadow>();
        shadow.effectDistance = new Vector2(1, -1);
        shadow.effectColor = new Color32(0, 0, 0, 220);
        message.text = "F1    查看战斗判定";
        messageUntil = Time.time + 6f;
    }

    private void BuildPanel()
    {
        panel = GameUI.Image("Combat timing", root, new Color32(15, 26, 27, 237)).rectTransform;
        GameUI.Place(panel, LeftTop, LeftTop, Vector2.zero, new Vector2(266, 178));
        BattleHUDWidgets.TopLine(panel);
        var title = Line(panel, "title", 9, 15, BattleHUDWidgets.Gold);
        title.fontStyle = FontStyle.Bold;
        title.text = "战斗判定";
        var key = Line(panel, "collapse", 9, 13, Muted);
        key.alignment = TextAnchor.MiddleRight;
        key.text = "F1  收起";
        motion = Line(panel, "motion", 34, 14, BattleHUDWidgets.Ivory);
        targetInfo = Line(panel, "target", 56, 14, Muted);
        action = Line(panel, "action", 84, 14, BattleHUDWidgets.Ivory);
        var track = GameUI.Image("Timeline", panel, new Color32(66, 77, 79, 255)).rectTransform;
        GameUI.Place(track, LeftTop, LeftTop, new Vector2(12, -111), new Vector2(242, 7));
        activeWindow = GameUI.Image("Active interval", track, Amber).rectTransform;
        cancelWindow = GameUI.Image("Dodge interval", track, Mint).rectTransform;
        cursor = GameUI.Image("Progress", track, Color.white).rectTransform;
        windowInfo = Line(panel, "windows", 122, 13, Amber);
        status = Line(panel, "input", 145, 14, Mint);
    }

    private static Text Line(RectTransform parent, string name, int top, int size, Color color)
    {
        var label = GameUI.Label(name, parent, "", size, color);
        GameUI.Place(label.rectTransform, LeftTop, LeftTop, new Vector2(12, -top), new Vector2(242, 22));
        return label;
    }

    private void OnEvaded(Combatant attacker)
    {
        dodges++;
        message.text = "闪避成功";
        messageUntil = Time.time + .95f;
    }

    private void LateUpdate()
    {
        if (root == null || player == null || rig == null) return;
        bool visible = owner.IsAlive && !player.InputReader.UiOwnsInput;
        if (root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
        if (!visible) return;
        if (Keyboard.current?.f1Key.wasPressedThisFrame == true)
        {
            expanded = !expanded;
            if (panel == null) BuildPanel();
            panel.gameObject.SetActive(expanded);
            message.rectTransform.anchoredPosition = new Vector2(12, expanded ? -184 : 0);
            if (dodges == 0) messageUntil = 0;
            refreshAt = 0f;
            lastPercent = -1;
        }
        message.enabled = Time.time < messageUntil;
        if (!expanded) return;

        AttackDefinition move = player.ActiveAttack;
        bool rolling = player.IsDodging;
        float progress = Mathf.Clamp01(player.ActionProgress);
        cursor.anchorMin = new Vector2(progress, 0);
        cursor.anchorMax = new Vector2(progress, 1);
        cursor.offsetMin = new Vector2(-1, -3);
        cursor.offsetMax = new Vector2(1, 3);

        // 锁定、状态、窗口一旦变化就立即更新。只对连续变化的速度和距离限频。
        bool changed = lastMove != move || lastRolling != rolling;
        if (changed || lastState != player.StateLabel || lastTarget != rig.LockedTarget ||
            lastVisible != rig.LockedTargetVisible || Time.unscaledTime >= refreshAt)
        {
            refreshAt = Time.unscaledTime + .1f;
            lastState = player.StateLabel;
            lastVisible = rig.LockedTargetVisible;
            motion.text = rolling || move != null ? $"{lastState}   /   {(player.Animation.UsesRootMotion ? "根运动" : "原地动作")}" :
                $"{lastState}   /   走跑速度 {player.Motor.CurrentSpeed:0.0} m/s";
            RefreshTarget();
        }

        if (changed || lastPercent < 0)
        {
            lastMove = move;
            lastRolling = rolling;
            SetInterval(activeWindow, move != null ? new Vector2(move.HitStart, move.HitEnd) : Vector2.zero);
            SetInterval(cancelWindow, rolling ? player.DodgeWindow :
                move != null ? new Vector2(move.DodgeCancelStart, 1f) : Vector2.zero);
            windowInfo.color = move != null ? Amber : rolling ? Mint : Muted;
            windowInfo.text = move != null
                ? $"命中 {move.HitStart:0.#%}–{move.HitEnd:0.#%}    可闪避 {move.DodgeCancelStart:0.#%} 起"
                : rolling ? $"无敌区间   {player.DodgeWindow.x:0.#%}–{player.DodgeWindow.y:0.#%}"
                : "橙色为命中区间，绿色为闪避区间";
            if (move == null && !rolling)
                status.text = $"本次成功闪避   {dodges}";
        }

        int percent = Mathf.RoundToInt(progress * 100);
        if (changed || percent != lastPercent)
        {
            lastPercent = percent;
            action.text = move != null ? $"{move.name}     {percent}%     距离 {move.Reach:0.##} m"
                : rolling ? $"翻滚     {percent}%" : "左键攻击    /    空格翻滚";
        }
        if (move != null)
            status.text = player.HasBufferedDodge ? "已缓存闪避" : player.HasBufferedCombo ? "已缓存下一击" :
                player.CanCancelIntoDodge ? "空格可取消收招" : move.CanBufferNext(progress) ? "可输入下一击" : "动作进行中";
        else if (rolling)
            status.text = player.IsDodgeInvulnerable ? "无敌生效" : "可能受击";
    }

    private static void SetInterval(RectTransform bar, Vector2 range)
    {
        bar.anchorMin = new Vector2(range.x, 0);
        bar.anchorMax = new Vector2(range.y, 1);
        bar.offsetMin = bar.offsetMax = Vector2.zero;
    }

    private void RefreshTarget()
    {
        var target = rig.LockedTarget;
        if (target != lastTarget)
        {
            lastTarget = target;
            targetAI = target == null ? null : target.GetComponent<EnemyController>();
            targetFighter = target == null ? null : target.GetComponent<Combatant>();
        }
        if (target == null || targetAI == null || targetFighter == null)
        {
            targetInfo.text = "自由视角    /    中键锁定目标";
            return;
        }
        var offset = target.position - player.transform.position;
        offset.y = 0;
        var phase = rig.LockedTargetVisible ? targetAI.StateLabel : "遮挡";
        targetInfo.text = $"{targetFighter.DisplayName}   {offset.magnitude:0.0} m   /   {phase}";
    }

    private void OnDestroy()
    {
        if (owner is not null) owner.DodgeSucceeded -= OnEvaded;
        BattleHUDWidgets.Remove(root);
    }
}
