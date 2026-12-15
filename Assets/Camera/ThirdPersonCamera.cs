using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>第三人称近战相机。Update 阶段确定观察方向，LateUpdate 在玩家移动后摆放镜头。</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public sealed class ThirdPersonCamera : MonoBehaviour
{
    [Header("自由视角 · 构图")]
    [Tooltip("玩家的移动根节点。")]
    [SerializeField] private Transform target;
    [Min(0f)] [SerializeField] private float targetHeight = 1.52f;
    [Min(0.1f)] [SerializeField] private float distance = 3.5f;
    [Tooltip("镜头向右的偏移，单位为米。0 表示居中。")]
    [SerializeField] private float shoulderOffset = 0.32f;
    [Range(-80f, 80f)] [SerializeField] private float startPitch = 10f;
    [Range(-80f, 0f)] [SerializeField] private float minPitch = -32f;
    [Range(0f, 80f)] [SerializeField] private float maxPitch = 65f;

    [Header("战斗锁定")]
    [Tooltip("可锁定敌人的根节点或模型。敌人需启用 EnemyController 和 Combatant。")]
    [SerializeField] private Transform[] lockTargets = Array.Empty<Transform>();
    [Min(0f)] [SerializeField] private float lockAimHeight = 1.25f;
    [Min(1f)] [SerializeField] private float lockRange = 16f;
    [Tooltip("锁定时每秒最多转过的角度。")]
    [Min(1f)] [SerializeField] private float lockTurnSpeed = 360f;
    [Tooltip("锁定时朝屏幕上的另一名敌人移动鼠标，累计到这个视角变化量（度）即切换。")]
    [Min(0.1f)] [SerializeField] private float switchGestureDegrees = 2.4f;

    [Header("镜头与场景碰撞")]
    [SerializeField] private LayerMask collisionMask = ~0;
    [Min(0.01f)] [SerializeField] private float collisionRadius = 0.22f;
    [Min(0f)] [SerializeField] private float collisionOffset = 0.05f;
    [Tooltip("障碍移开后，镜头每秒向外恢复多少米。")]
    [Min(0.1f)] [SerializeField] private float wallReturnSpeed = 12f;

    private const float LockBreakGrace = 0.35f;
    private const float GestureReleaseTime = 0.12f;
    private Camera lens;
    private Transform[] combatTargets;
    private Transform lockedTarget;
    private Combatant lockedCombatant;
    private RaycastHit[] hits = new RaycastHit[8];
    private Collider[] overlaps = new Collider[8];
    private float normalNearClip;
    private float yaw;
    private float pitch;
    private float boomLength;
    private float occludedTime;
    private Vector2 switchTravel;
    private float pointerIdleTime;
    private bool gestureConsumed;

    // 玩家用这个水平方向解释 WASD。抬头、低头都不会使玩家朝空中或地面移动。
    public Quaternion PlanarRotation => Quaternion.Euler(0f, yaw, 0f);
    public Transform LockedTarget => lockedTarget;
    public bool LockedTargetVisible => lockedTarget != null && occludedTime <= 0f;
    public Vector3 LockedAimPoint => lockedTarget != null ? AimPoint(lockedTarget) : Vector3.zero;
    private Vector3 Pivot => target.position + Vector3.up * targetHeight;

    private void Awake()
    {
        lens = GetComponent<Camera>();
    }

    private void OnEnable()
    {
        normalNearClip = lens.nearClipPlane;
        // Inspector 也允许指定模型子节点。锁定、HUD 和战斗都使用同一个角色根节点。
        for (int i = 0; i < lockTargets.Length; i++)
        {
            if (lockTargets[i] == null) continue;
            Combatant owner = lockTargets[i].GetComponentInParent<Combatant>();
            if (owner != null) lockTargets[i] = owner.transform;
        }
        ResetView();
    }

    public void ResetView()
    {
        yaw = target != null ? target.eulerAngles.y : transform.eulerAngles.y;
        pitch = Mathf.Clamp(startPitch, minPitch, maxPitch);
        ClearLock();
        boomLength = Mathf.Sqrt(distance * distance + shoulderOffset * shoulderOffset);
        if (target != null && lens != null)
            PlaceCamera(0f);
    }

    public void SetCombatTargets(IReadOnlyList<Combatant> enemies)
    {
        ClearLock();
        combatTargets = enemies == null ? null : new Transform[enemies.Count];
        if (enemies == null) return;
        for (int i = 0; i < enemies.Count; i++)
            combatTargets[i] = enemies[i] != null ? enemies[i].transform : null;
    }

    public void ClearLock() => SetLock(null);

    private void SetLock(Transform next)
    {
        if (lockedCombatant is not null)
            EventCenter.Instance.RemoveEventListener<Combatant>(E_EventType.CombatantDied, OnLockedEnemyDied, lockedCombatant);
        lockedTarget = next;
        lockedCombatant = next != null ? next.GetComponentInParent<Combatant>() : null;
        if (lockedCombatant != null)
            EventCenter.Instance.AddEventListener<Combatant>(E_EventType.CombatantDied, OnLockedEnemyDied, lockedCombatant);
        occludedTime = 0f;
        if (next == null)
        {
            switchTravel = Vector2.zero;
            pointerIdleTime = 0f;
            gestureConsumed = false;
        }
    }

    private void OnLockedEnemyDied(Combatant enemy)
    {
        if (enemy != lockedCombatant) return;
        SetLock(isActiveAndEnabled && target != null ? FindLockTarget() : null);
    }

    private void OnDisable()
    {
        ClearLock();
        if (lens != null && normalNearClip > 0f) lens.nearClipPlane = normalNearClip;
    }

    /// <summary>每帧读取输入后、计算玩家移动方向前调用。lookDeltaDegrees 已经是本帧的转角。</summary>
    public void UpdateOrbit(Vector2 lookDeltaDegrees, bool toggleLock, float deltaTime)
    {
        if (!isActiveAndEnabled) return;
        if (target == null)
        {
            if (lockedTarget is not null) ClearLock();
            return;
        }

        if (toggleLock)
            SetLock(lockedTarget is null ? FindLockTarget() : null);
        // 对象池回收、直接禁用或销毁不一定发出死亡事件。跟死亡时一样尝试接替一次。
        else if (lockedTarget is not null && !IsAvailable(lockedTarget))
            SetLock(FindLockTarget());

        if (lockedTarget != null && CanKeepLock(deltaTime))
        {
            if (!toggleLock)
                UpdateTargetSwitch(lookDeltaDegrees, deltaTime);
            TrackLockTarget(deltaTime);
            return;
        }

        // 解锁时从屏幕当前的朝向继续转动，鼠标停止时不再改变角度。
        if (lockedTarget is not null)
            ClearLock();
        yaw = Mathf.Repeat(yaw + lookDeltaDegrees.x, 360f);
        pitch = Mathf.Clamp(pitch - lookDeltaDegrees.y, minPitch, maxPitch);
    }

    private void LateUpdate()
    {
        if (target != null)
            PlaceCamera(Time.deltaTime);
    }

    private void PlaceCamera(float deltaTime)
    {
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 pivot = Pivot;
        Vector3 arm = rotation * new Vector3(shoulderOffset, 0f, -distance);
        Vector3 direction = arm.normalized;
        float fullLength = arm.magnitude;

        // 用能包住近裁剪面四角的球保护镜头，宽屏靠墙时也能照顾到画面边缘。
        float cornerScale = CameraRigMath.NearCornerScale(lens.fieldOfView, lens.aspect);
        float desiredRadius = Mathf.Max(collisionRadius, normalNearClip * cornerScale);
        float radius = SafeStartRadius(pivot, desiredRadius);
        // 贴墙时若探测球不得不缩小，近裁剪面的四角也必须落在缩小后的球内。
        float near = radius >= desiredRadius ? normalNearClip : Mathf.Clamp(radius / cornerScale, 0.01f, normalNearClip);
        if (!Mathf.Approximately(lens.nearClipPlane, near)) lens.nearClipPlane = near;
        // 支点本身陷入几何体时不能靠从内部发出的射线判断墙面，先收回镜头。
        float clearLength = radius > 0f ? NearestObstacle(pivot, direction, fullLength, radius) : 0f;

        // 碰壁立即缩短。只有从墙边退回正常距离时才限速，人物移动与自由转镜都直接跟随。
        boomLength = CameraRigMath.ResolveArm(boomLength, fullLength, clearLength, collisionOffset, wallReturnSpeed * deltaTime);
        transform.SetPositionAndRotation(pivot + direction * boomLength, rotation);
    }

    private void UpdateTargetSwitch(Vector2 delta, float deltaTime)
    {
        // 忽略微小抖动。一次连续划动只切一个目标，鼠标停下来后才接受下一次。
        float noiseFloor = switchGestureDegrees * deltaTime;
        if (delta.sqrMagnitude <= noiseFloor * noiseFloor)
        {
            pointerIdleTime += deltaTime;
            if (pointerIdleTime >= GestureReleaseTime)
            {
                switchTravel = Vector2.zero;
                gestureConsumed = false;
            }
            return;
        }

        pointerIdleTime = 0f;
        if (gestureConsumed) return;
        switchTravel += delta;
        if (switchTravel.sqrMagnitude < switchGestureDegrees * switchGestureDegrees) return;

        Transform next = FindLockTarget(switchTravel.normalized);
        switchTravel = Vector2.zero;
        // 错误方向没有候选时，允许玩家立刻反向划动，不必先停住鼠标。
        if (next != null)
        {
            SetLock(next);
            gestureConsumed = true;
        }
    }

    private Transform FindLockTarget(Vector2 direction = default)
    {
        bool switching = direction.sqrMagnitude > 0f;
        Vector2 origin = new Vector2(0.5f, 0.5f);
        if (switching)
        {
            Vector3 projected = lens.WorldToViewportPoint(LockedAimPoint);
            if (projected.z <= lens.nearClipPlane) return null;
            origin = projected;
        }
        Transform best = null;
        float bestScore = float.PositiveInfinity;
        foreach (Transform candidate in combatTargets ?? lockTargets)
        {
            if (candidate == lockedTarget || !IsAvailable(candidate) || !InRange(candidate, lockRange)) continue;
            Vector3 aim = AimPoint(candidate);
            Vector3 screen = lens.WorldToViewportPoint(aim);
            if (screen.z <= lens.nearClipPlane || screen.z > lens.farClipPlane) continue;

            float score = CameraRigMath.TargetScore(screen, lens.aspect, origin, direction,
                (aim - Pivot).sqrMagnitude / (lockRange * lockRange));
            // 先筛选方向和距离，只对有机会成为最优解的候选做视线检测。
            if (score >= bestScore || !HasSight(candidate)) continue;

            best = candidate;
            bestScore = score;
        }
        return best;
    }

    private Vector3 AimPoint(Transform actor) => actor.position + Vector3.up * lockAimHeight;

    private bool InRange(Transform candidate, float range) =>
        (candidate.position - target.position).sqrMagnitude <= range * range;

    private bool IsAvailable(Transform candidate)
    {
        if (candidate == null || !candidate.gameObject.activeInHierarchy || candidate.IsChildOf(target))
            return false;

        return candidate.TryGetComponent(out Combatant health) && health.isActiveAndEnabled && health.IsAlive &&
               health.TryGetComponent(out EnemyController enemy) && enemy.isActiveAndEnabled;
    }

    private bool CanKeepLock(float deltaTime)
    {
        // 留一点脱锁距离和遮挡时间，目标擦过柱子时不会立刻丢失。
        if (!InRange(lockedTarget, lockRange * 1.2f))
            return false;

        occludedTime = HasSight(lockedTarget) ? 0f : occludedTime + deltaTime;
        return occludedTime < LockBreakGrace;
    }

    private bool HasSight(Transform candidate)
    {
        // 玩家能看见目标，但越肩镜头可能被门柱遮住。两个起点都必须有视线。
        Vector3 aim = AimPoint(candidate);
        return HasClearLine(Pivot, aim) && HasClearLine(transform.position, aim);
    }

    private bool HasClearLine(Vector3 origin, Vector3 aim)
    {
        Vector3 toAim = aim - origin;
        float length = toAim.magnitude;
        return length < 0.001f || NearestObstacle(origin, toAim / length, length, 0f) >= length;
    }

    private void TrackLockTarget(float deltaTime)
    {
        Vector3 toAim = LockedAimPoint - Pivot;
        float horizontal = new Vector2(toAim.x, toAim.z).magnitude;
        float maxTurn = lockTurnSpeed * deltaTime;
        if (horizontal > 0.15f)
        {
            float wantedYaw = Mathf.Atan2(toAim.x, toAim.z) * Mathf.Rad2Deg;
            yaw = Mathf.MoveTowardsAngle(yaw, wantedYaw, maxTurn);
        }

        float elevation = Mathf.Atan2(toAim.y, horizontal + distance) * Mathf.Rad2Deg;
        float wantedPitch = Mathf.Clamp(startPitch - elevation, minPitch, maxPitch);
        pitch = Mathf.MoveTowards(pitch, wantedPitch, maxTurn);
    }

    // 贴墙时探测球可能已经与墙重叠，直接向外扫会漏检或把镜头卡在原点。
    // 正常情况只检查一次。发生重叠时再用二分缩小球半径，适用于箱体和网格。
    private float SafeStartRadius(Vector3 pivot, float requested)
    {
        if (collisionMask.value == 0 || !OverlapsScenery(pivot, requested)) return requested;

        float low = 0f, high = requested;
        for (int i = 0; i < 5; i++)
        {
            float mid = (low + high) * 0.5f;
            if (OverlapsScenery(pivot, mid)) high = mid;
            else low = mid;
        }
        return low;
    }

    private bool OverlapsScenery(Vector3 center, float radius)
    {
        int count;
        while ((count = Physics.OverlapSphereNonAlloc(center, radius, overlaps, collisionMask,
                   QueryTriggerInteraction.Ignore)) == overlaps.Length)
            Array.Resize(ref overlaps, overlaps.Length * 2);
        for (int i = 0; i < count; i++)
            if (IsScenery(overlaps[i])) return true;
        return false;
    }

    // 敌人的胶囊从玩家背后经过时，不应把相机猛推到玩家头上。
    private bool IsScenery(Collider obstacle) =>
        obstacle != null && obstacle is not CharacterController && !obstacle.transform.IsChildOf(target) &&
        obstacle.GetComponentInParent<Combatant>() == null;

    // 半径为零时检查视线，有半径时检查玩家到镜头的整段空间。
    private float NearestObstacle(Vector3 origin, Vector3 direction, float length, float radius)
    {
        if (collisionMask.value == 0)
            return length;

        int count;
        while (true)
        {
            count = radius > 0f
                ? Physics.SphereCastNonAlloc(origin, radius, direction, hits, length, collisionMask, QueryTriggerInteraction.Ignore)
                : Physics.RaycastNonAlloc(origin, direction, hits, length, collisionMask, QueryTriggerInteraction.Ignore);
            if (count < hits.Length)
                break;
            Array.Resize(ref hits, hits.Length * 2);
        }

        float nearest = length;
        for (int i = 0; i < count; i++)
        {
            if (!IsScenery(hits[i].collider)) continue;
            nearest = Mathf.Min(nearest, hits[i].distance);
        }
        return nearest;
    }
}
