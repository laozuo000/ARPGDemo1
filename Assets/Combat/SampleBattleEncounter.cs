using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum BattleOutcome { InProgress, Victory, Defeat }

[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerController), typeof(Combatant))]
public sealed class SampleBattleEncounter : MonoBehaviour
{
    [SerializeField] private ThirdPersonCamera cameraRig;
    [SerializeField] private BattleHUD hud;

    public Combatant Player { get; private set; }
    public IReadOnlyList<Combatant> Enemies => enemies;
    public BattleOutcome Outcome { get; private set; }
    public bool IsFinished => Outcome != BattleOutcome.InProgress;

    private readonly List<Combatant> enemies = new List<Combatant>();
    private PlayerController playerController;
    private Pose playerSpawn;
    private Pose[] enemySpawns;
    private OutpostQuest quest;

    private void Start()
    {
        Player = GetComponent<Combatant>();
        quest = GetComponent<OutpostQuest>();
        playerController = GetComponent<PlayerController>();
        CollectEnemies();
        if (cameraRig == null || hud == null || enemies.Count == 0)
        {
            Debug.LogError("战斗场景需要相机、HUD 和至少一名已启用的敌人。敌人的根物体需要 EnemyController 和 Combatant。", this);
            enabled = false;
            return;
        }

        playerSpawn = new Pose(transform.position, transform.rotation);
        enemySpawns = new Pose[enemies.Count];
        for (int i = 0; i < enemies.Count; i++)
        {
            Combatant enemy = enemies[i];
            enemySpawns[i] = new Pose(enemy.transform.position, enemy.transform.rotation);
            enemy.GetComponent<EnemyController>().Initialize(enemy, Player);
            EventCenter.Instance.AddEventListener<Combatant>(E_EventType.CombatantDied, OnEnemyDied, enemy);
        }

        EventCenter.Instance.AddEventListener<Combatant>(E_EventType.CombatantDied, OnPlayerDied, Player);
        playerController.ConfigureBattle(Player, enemies);
        cameraRig.SetCombatTargets(enemies);
        hud.Initialize(this, cameraRig);
        gameObject.AddComponent<CombatInspectorHUD>().Bind(playerController, cameraRig, Player);
    }

    private void CollectEnemies()
    {
        enemies.Clear();
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            foreach (EnemyController ai in root.GetComponentsInChildren<EnemyController>())
            {
                if (ai.isActiveAndEnabled && ai.TryGetComponent(out Combatant fighter) &&
                    fighter != Player && fighter.isActiveAndEnabled && fighter.IsAlive)
                    enemies.Add(fighter);
            }
        }
    }

    private void OnEnemyDied(Combatant defeated)
    {
        if (IsFinished) return;
        foreach (Combatant enemy in enemies)
            if (enemy != null && enemy.IsAlive) return;

        // 任务关卡清场后仍可自由操作，通关由北门任务决定。
        Outcome = BattleOutcome.Victory;
    }

    private void OnPlayerDied(Combatant defeated)
    {
        if (Outcome == BattleOutcome.Defeat) return;
        Outcome = BattleOutcome.Defeat;
        playerController.FinishBattle();
        cameraRig.ClearLock();
    }

    private void Update()
    {
        bool acceptsRetry = !playerController.InputReader.UiOwnsInput ||
            (UIManager.Current != null && UIManager.Current.IsOpen(UIScreen.Defeat));
        if (CanRetryBattle && acceptsRetry && Keyboard.current?.rKey.wasPressedThisFrame == true)
            RestartBattle();
    }

    public void RestartBattle()
    {
        if (!CanRetryBattle) return;
        var ui = UIManager.Current;
        if (ui != null && ui.Scenes.IsBusy) return;
        // 正常关卡由存档还原任务、背包和已击败的守卫，角色在入口满血复活。
        // 若存档不可写，保留内存中的进度，避免重新加载导致玩家丢失状态。
        if (quest != null && ui != null)
        {
            // R 可能早于 HUD 的 LateUpdate 到达，需要先绑定对应的输入与存档持有者。
            if (!ui.TryOpen(UIScreen.Defeat, playerController.InputReader)) return;
            if (!ui.HasUnsavedChanges && ui.Scenes.HasSave)
            {
                ui.Scenes.Retry();
                return;
            }
        }
        if (ui != null) ui.Close(UIScreen.Defeat);
        Outcome = BattleOutcome.InProgress;
        PlaceAtSpawn(Player, playerSpawn);
        Player.Restore();
        playerController.ResetForBattle();
        for (int i = 0; i < enemies.Count; i++)
        {
            Combatant enemy = enemies[i];
            if (enemy == null || (quest != null && !enemy.IsAlive)) continue;
            PlaceAtSpawn(enemy, enemySpawns[i]);
            enemy.Restore();
            enemy.GetComponent<EnemyController>().ResetForBattle();
        }
        cameraRig.ResetView();
    }

    private bool CanRetryBattle => Outcome == BattleOutcome.Defeat || (quest == null && IsFinished);

    internal void RestoreDefeatedEnemy(Combatant enemy)
    {
        enemy.RestoreDefeated();
        enemy.gameObject.SetActive(false);
        OnEnemyDied(enemy);
    }

    private static void PlaceAtSpawn(Combatant actor, Pose spawn)
    {
        CharacterController capsule = actor.GetComponent<CharacterController>();
        if (capsule != null) capsule.enabled = false;
        actor.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
        if (capsule != null) capsule.enabled = true;
    }

    private void OnDestroy()
    {
        if (Player is not null)
            EventCenter.Instance.RemoveEventListener<Combatant>(E_EventType.CombatantDied, OnPlayerDied, Player);
        foreach (Combatant enemy in enemies)
            if (enemy is not null)
                EventCenter.Instance.RemoveEventListener<Combatant>(E_EventType.CombatantDied, OnEnemyDied, enemy);
    }
}
