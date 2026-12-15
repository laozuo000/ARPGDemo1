using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(100)]
[DisallowMultipleComponent]
public sealed class BattleHUD : MonoBehaviour
{
    private readonly List<EnemyRow> enemyRows = new List<EnemyRow>();
    private UIManager ui;
    private Combatant player;
    private PlayerInputReader input;
    private ThirdPersonCamera cameraRig;
    private Camera lens;
    private SampleBattleEncounter encounter;
    private RectTransform hud;
    private RectTransform defeat;
    private BattleLockMarker marker;
    private HealthBar playerBar;
    private OutpostQuestView questView;
    private Button retry;
    private Button menu;

    public void Initialize(SampleBattleEncounter battle, ThirdPersonCamera cameraRig)
    {
        ReleaseViews();
        encounter = battle;
        player = battle.Player;
        input = battle.GetComponent<PlayerInputReader>();
        this.cameraRig = cameraRig;
        lens = cameraRig != null ? cameraRig.GetComponent<Camera>() : null;
        ui = UIManager.Instance;

        hud = GameUI.Rect("Battle HUD", ui.HudRoot);
        GameUI.Stretch(hud);
        RectTransform bars = GameUI.Rect("enemy-bars", hud);
        GameUI.Stretch(bars);
        foreach (Combatant enemy in encounter.Enemies)
        {
            if (enemy != null)
                enemyRows.Add(new EnemyRow(bars, enemy));
        }

        var panel = GameUI.Image("player-health", hud, BattleHUDWidgets.Panel).rectTransform;
        GameUI.Place(panel, new Vector2(.03f, .96f), new Vector2(0, 1), Vector2.zero, new Vector2(266, 53));
        playerBar = new HealthBar(panel, "玩家", true);

        var markerRect = GameUI.Rect("marker", hud);
        GameUI.Place(markerRect, Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, new Vector2(18, 18));
        marker = markerRect.gameObject.AddComponent<BattleLockMarker>();
        marker.raycastTarget = false;
        markerRect.gameObject.SetActive(false);

        defeat = BattleHUDWidgets.Overlay("result", ui.DefeatRoot, new Color32(10, 13, 15, 140));
        RectTransform card = BattleHUDWidgets.Card(defeat, new Vector2(444, 205));
        var title = GameUI.Label("result-title", card, "战斗失败", 32, BattleHUDWidgets.Ivory, TextAnchor.MiddleCenter);
        title.fontStyle = FontStyle.Bold;
        GameUI.Stretch(title.rectTransform, 12, 132, 12, 24);
        var caption = GameUI.Label("retry-hint", card, "按 R 回到入口，已击败的守卫不会复活。", 15,
            BattleHUDWidgets.Ivory, TextAnchor.MiddleCenter);
        GameUI.Stretch(caption.rectTransform, 12, 86, 12, 79);
        retry = BattleHUDWidgets.Button("retry", card, "重新挑战", -69, 126, true);
        retry.onClick.AddListener(Retry);
        menu = BattleHUDWidgets.Button("defeat-menu", card, "返回主菜单", 69, 126, false);
        menu.onClick.AddListener(ReturnToMenu);
        questView = new OutpostQuestView(ui, hud, encounter.GetComponent<OutpostQuest>(), input);

        hud.gameObject.SetActive(isActiveAndEnabled);
        if (isActiveAndEnabled) Refresh();
    }

    private void Retry() => encounter.RestartBattle();
    private void ReturnToMenu() => ui.Scenes.ReturnToMenu();

    private void OnEnable()
    {
        if (hud != null) hud.gameObject.SetActive(true);
    }

    private void LateUpdate() => Refresh();

    private void Refresh()
    {
        if (hud == null || ui == null || player == null) return;

        playerBar.Refresh(player);
        bool defeated = encounter.Outcome == BattleOutcome.Defeat;
        if (defeated && !ui.IsOpen(UIScreen.Defeat))
            ui.TryOpen(UIScreen.Defeat, input);
        else if (!defeated && ui.IsOpen(UIScreen.Defeat))
            ui.Close(UIScreen.Defeat);
        questView.Refresh(defeated);

        Transform target = !defeated && cameraRig != null ? cameraRig.LockedTarget : null;
        bool targetVisible = target != null && cameraRig.LockedTargetVisible;
        EnemyRow locked = null;
        foreach (EnemyRow row in enemyRows)
        {
            if (row.Refresh(hud, lens, player, target, targetVisible, defeated)) locked = row;
        }

        Vector2 point = default;
        bool show = targetVisible && locked != null && TryProject(hud, lens, cameraRig.LockedAimPoint, out point);
        if (show)
        {
            marker.rectTransform.anchoredPosition = point;
            marker.color = locked.IsTelegraphing ? new Color32(255, 158, 76, 255) : new Color32(255, 246, 203, 255);
        }
        marker.gameObject.SetActive(show);
    }

    // 相机给出屏幕像素位置，再换算成共享 Overlay Canvas 缩放后的本地坐标。
    private static bool TryProject(RectTransform layer, Camera camera, Vector3 world, out Vector2 point)
    {
        point = default;
        if (camera == null) return false;
        Vector3 screen = camera.WorldToScreenPoint(world);
        return screen.z >= camera.nearClipPlane && screen.z <= camera.farClipPlane &&
            camera.pixelRect.Contains(new Vector2(screen.x, screen.y)) &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, screen, null, out point);
    }

    private void OnDisable()
    {
        if (hud != null) hud.gameObject.SetActive(false);
        if (ui != null && defeat != null && ui.IsOpen(UIScreen.Defeat)) ui.Close(UIScreen.Defeat);
        questView?.HideCompletion();
    }

    private void OnDestroy() => ReleaseViews();

    private void ReleaseViews()
    {
        if (ui != null && defeat != null && ui.IsOpen(UIScreen.Defeat)) ui.Close(UIScreen.Defeat);
        if (retry != null) retry.onClick.RemoveListener(Retry);
        if (menu != null) menu.onClick.RemoveListener(ReturnToMenu);
        questView?.Dispose();
        questView = null;
        BattleHUDWidgets.Remove(defeat);
        BattleHUDWidgets.Remove(hud);
        defeat = null;
        hud = null;
        enemyRows.Clear();
    }

    private sealed class HealthBar
    {
        private readonly RectTransform fill;
        private readonly Text value;
        private int current = -1;
        private int maximum = -1;

        public HealthBar(RectTransform card, string name, bool isPlayer)
        {
            var color = isPlayer ? BattleHUDWidgets.Gold : new Color32(202, 84, 62, 255);
            int margin = isPlayer ? 12 : 6;
            var label = GameUI.Label(isPlayer ? "player-name" : "name", card, name, isPlayer ? 17 : 12, BattleHUDWidgets.Ivory);
            label.fontStyle = FontStyle.Bold;
            int baseline = isPlayer ? 21 : 9;
            int headerHeight = isPlayer ? 26 : 16;
            SetHeader(label.rectTransform, margin, isPlayer ? 73 : 49, baseline, headerHeight);
            value = GameUI.Label("health-value", card, "", isPlayer ? 13 : 11,
                new Color32(214, 206, 188, 255), TextAnchor.MiddleRight);
            SetHeader(value.rectTransform, margin, margin, baseline, headerHeight);
            var track = GameUI.Image("track", card, new Color32(58, 55, 52, 255)).rectTransform;
            SetHeader(track, margin, margin, isPlayer ? 10 : 4, isPlayer ? 7 : 4);
            fill = GameUI.Image("fill", track, color).rectTransform;
            GameUI.Stretch(fill);
        }

        private static void SetHeader(RectTransform rect, int left, int right, int bottom, int height)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.right;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, bottom + height);
        }

        public void Refresh(Combatant fighter)
        {
            if (fighter.CurrentHealth == current && fighter.MaxHealth == maximum) return;
            current = fighter.CurrentHealth;
            maximum = fighter.MaxHealth;
            value.text = $"{current} / {maximum}";
            fill.anchorMax = new Vector2(maximum > 0 ? (float)current / maximum : 0f, 1);
        }
    }

    private sealed class EnemyRow
    {
        private const float VisibleDistance = 12f;
        private readonly Combatant enemy;
        private readonly EnemyController ai;
        private readonly CharacterController capsule;
        private readonly Transform head;
        private readonly RectTransform card;
        private readonly GameObject highlight;
        private readonly GameObject warning;
        private readonly HealthBar health;

        public bool IsTelegraphing => ai != null && ai.IsTelegraphing;

        public EnemyRow(RectTransform layer, Combatant enemy)
        {
            this.enemy = enemy;
            ai = enemy.GetComponent<EnemyController>();
            capsule = enemy.GetComponent<CharacterController>();
            var animator = enemy.GetComponentInChildren<Animator>();
            if (animator != null && animator.avatar != null && animator.avatar.isValid && animator.isHuman)
                head = animator.GetBoneTransform(HumanBodyBones.Head);
            card = GameUI.Image("enemy-health", layer, BattleHUDWidgets.Panel).rectTransform;
            GameUI.Place(card, Vector2.one * .5f, new Vector2(.5f, 0), Vector2.zero, new Vector2(150, 27));
            health = new HealthBar(card, enemy.DisplayName, false);
            var top = BattleHUDWidgets.TopLine(card);
            highlight = top.gameObject;
            var label = GameUI.Label("warning", card, "蓄力", 11, new Color32(255, 186, 113, 255));
            label.fontStyle = FontStyle.Bold;
            GameUI.Place(label.rectTransform, Vector2.up, Vector2.up, new Vector2(6, -2), new Vector2(134, 15));
            warning = label.gameObject;
            card.gameObject.SetActive(false);
        }

        public bool Refresh(RectTransform layer, Camera lens, Combatant player, Transform target,
            bool targetVisible, bool defeated)
        {
            bool alive = enemy != null && enemy.isActiveAndEnabled && enemy.IsAlive;
            bool locked = alive && target == enemy.transform;
            bool close = alive && (enemy.transform.position - player.transform.position).sqrMagnitude <= VisibleDistance * VisibleDistance;
            Vector2 point = default;
            bool visible = (locked || close) && TryProject(layer, lens, OverheadPosition(), out point) &&
                (locked ? targetVisible : player.HasLineOfSightTo(enemy));
            card.gameObject.SetActive(visible);
            if (!visible) return locked;

            card.anchoredPosition = point;
            bool telegraph = !defeated && IsTelegraphing;
            card.sizeDelta = new Vector2(150, telegraph ? 42 : 27);
            warning.SetActive(telegraph);
            highlight.SetActive(locked);
            health.Refresh(enemy);
            return locked;
        }

        private Vector3 OverheadPosition()
        {
            if (head != null) return head.position + Vector3.up * .32f;
            if (capsule == null) return enemy.transform.position + Vector3.up * 2f;
            Bounds bounds = capsule.bounds;
            return new Vector3(bounds.center.x, bounds.max.y + .12f, bounds.center.z);
        }
    }
}
