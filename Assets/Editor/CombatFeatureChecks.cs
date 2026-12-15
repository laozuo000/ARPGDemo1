using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>在独立的临时场景中检查近战规则，不加载关卡或读写玩家存档。</summary>
public static class CombatFeatureChecks
{
    [MenuItem("ARPG/检查攻击窗口与翻滚")]
    public static void Run()
    {
        Require(!EditorApplication.isPlayingOrWillChangePlaymode, "请先退出运行模式");
        AttackDefinition first = Load("Attack1"), second = Load("Attack2");
        AttackDefinition third = Load("Attack3"), run = Load("RunAttack");
        Require(first.NextAttack == second && second.NextAttack == third &&
                third.NextAttack == null && run.NextAttack == null, "普通三连击或跑攻的连接错误");

        Scene previous = EditorSceneManager.GetActiveScene();
        Scene test = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            if (EditorSceneManager.GetActiveScene() != test) EditorSceneManager.SetActiveScene(test);
            Require(test.isLoaded && EditorSceneManager.GetActiveScene() == test, "无法建立战斗临时场景");
            CheckStrike(first);
        }
        finally
        {
            if (previous.IsValid() && previous.isLoaded) EditorSceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(test, true);
        }
        Debug.Log("战斗检查通过。覆盖四招配置、低帧率跨窗、遮挡、翻滚规避、受击保护与死亡。");
    }

    private static AttackDefinition Load(string id)
    {
        var move = AssetDatabase.LoadAssetAtPath<AttackDefinition>("Assets/Resources/PlayerAttacks/" + id + ".asset");
        Require(move != null, "缺少招式 " + id);
        Require(move.HitStart < move.HitEnd && move.HitEnd <= move.DodgeCancelStart &&
                move.DodgeCancelStart < 1f, id + " 的命中与取消顺序不正确");
        Require(!move.CrossesHitWindow(-1f, move.HitStart - 0.001f) &&
                move.CrossesHitWindow(0f, 1f) && !move.CrossesHitWindow(move.HitEnd, 1f),
                id + " 的跨帧命中判定错误");
        Require(move.CanBufferNext(move.ComboTransition) == (move.NextAttack != null) &&
                !move.CanBufferNext(1f), id + " 的连段窗口错误");
        return move;
    }

    private static void CheckStrike(AttackDefinition move)
    {
        var source = new GameObject("Attacker").AddComponent<Combatant>();
        var target = new GameObject("Defender").AddComponent<Combatant>();
        source.Restore();
        target.Restore();
        Vector3 origin = new Vector3(0f, 1024f, 0f);
        source.transform.position = origin;
        target.transform.position = origin + Vector3.back;
        StrikeResult Strike() => source.ResolveStrike(target, move.Damage, move.Reach, move.HalfAngle);

        int evades = 0;
        target.DodgeSucceeded += attacker => { if (attacker == source) evades++; };
        target.Protection = DamageProtection.Dodge;
        Require(Strike() == StrikeResult.Miss, "背后目标被命中");
        target.transform.position = origin + Vector3.forward * (move.Reach + 1f);
        Require(Strike() == StrikeResult.Miss, "距离外目标被命中");
        target.transform.position = origin + Vector3.forward * 1.5f;
        var wall = new GameObject("Wall").AddComponent<BoxCollider>();
        wall.transform.position = origin + new Vector3(0f, 1f, 0.75f);
        Physics.SyncTransforms();
        Require(Strike() == StrikeResult.Miss && evades == 0, "穿墙命中或错误触发闪避反馈");
        wall.enabled = false;
        Require(Strike() == StrikeResult.Dodged && evades == 1, "未识别有效规避");
        target.Protection = DamageProtection.HitStun;
        Require(Strike() == StrikeResult.Protected && evades == 1 &&
                target.CurrentHealth == target.MaxHealth, "受击保护误算作翻滚或发生扣血");
        target.Protection = DamageProtection.None;
        Require(Strike() == StrikeResult.Hit && target.CurrentHealth == target.MaxHealth - move.Damage,
                "保护结束后扣血错误");
        Require(source.TryStrike(target, target.MaxHealth, move.Reach, move.HalfAngle) &&
                !target.IsAlive && Strike() == StrikeResult.Miss, "死亡后仍在结算");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
