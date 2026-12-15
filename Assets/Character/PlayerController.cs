using System;
using System.Collections.Generic;
using UnityEngine;

// 动作位移在 LateUpdate 中先更新玩家，再由第三人称相机跟随。
[DefaultExecutionOrder(-50)]
public sealed class PlayerController : MonoBehaviour
{
    [SerializeField] private ThirdPersonCamera viewCamera;
    [SerializeField, Min(0f)] private float walkSpeed = 4f;
    [SerializeField, Min(0f)] private float runSpeed = 7f;
    [Tooltip("开启后，移动时角色面向镜头的水平朝向，可以侧移和后退。")]
    [SerializeField] private bool strafeWhileMoving = true;

    [Header("攻击入口")]
    [Tooltip("普通攻击的起手招式。留空使用默认的 Attack1。")]
    [SerializeField] private AttackDefinition normalAttack;
    [Tooltip("奔跑攻击的起手招式。留空使用默认的 RunAttack。")]
    [SerializeField] private AttackDefinition runningAttack;

    [Header("受击与闪避")]
    [SerializeField, Min(0.05f)] private float hitStunSeconds = 0.32f;
    [Tooltip("闪避动画中免受伤害的起止进度。")]
    [SerializeField] private Vector2 dodgeInvulnerability = new Vector2(0f, 0.55f);
    [Tooltip("攻击时提前按下闪避，可等待收招的最长游戏时间（秒）。")]
    [SerializeField, Range(0f, 0.4f)] private float dodgeBufferSeconds = 0.15f;

    public PlayerInputReader InputReader { get; private set; }
    public CharacterMotor Motor { get; private set; }
    public ICharacterAnimation Animation { get; private set; }
    public StateMachine States { get; private set; }
    public PlayerIdleState Idle { get; private set; }
    public PlayerMoveState Move { get; private set; }
    private PlayerDodgeState dodge;
    private PlayerAttackState attack;
    private PlayerHitState hit;
    private PlayerDeathState death;
    private Combatant self;
    private IReadOnlyList<Combatant> opponents = Array.Empty<Combatant>();
    private bool battleFinished;

    public float WalkSpeed => walkSpeed;
    public float RunSpeed => runSpeed;
    public bool CanAcceptCombatInput => !battleFinished && (self == null || self.IsAlive)
        && (InputReader == null || !InputReader.UiOwnsInput);
    public bool CanStartDialogue => CanAcceptCombatInput && States != null
        && (States.CurrentState == Idle || States.CurrentState == Move);
    public bool HasMoveInput => CanAcceptCombatInput && InputReader.MoveInput.sqrMagnitude > 0.0001f;
    public float HitStunSeconds => hitStunSeconds;
    public string StateLabel => States?.CurrentState switch
    {
        PlayerIdleState => "待机",
        PlayerMoveState => InputReader.SprintHeld ? "奔跑" : "行走",
        PlayerAttackState => "攻击",
        PlayerDodgeState => "翻滚",
        PlayerHitState => "受击",
        PlayerDeathState => "倒地",
        _ => "准备"
    };
    public AttackDefinition ActiveAttack => attack?.CurrentAttack;
    public bool HasBufferedCombo => attack != null && attack.HasBufferedCombo;
    public bool HasBufferedDodge => attack != null && attack.HasBufferedDodge;
    public bool IsDodging => dodge != null && States.CurrentState == dodge;
    public bool IsDodgeInvulnerable => self != null && self.Protection == DamageProtection.Dodge;
    public Vector2 DodgeWindow => dodgeInvulnerability;
    public bool CanCancelIntoDodge => CanAcceptCombatInput && ActiveAttack != null
        && ActionProgress >= ActiveAttack.DodgeCancelStart;
    public float ActionProgress
    {
        get
        {
            if (ActiveAttack != null && Animation.TryGetAttackProgress(out float swing))
                return Mathf.Clamp01(swing);
            if (IsDodging && Animation.TryGetDodgeProgress(out float roll))
                return Mathf.Clamp01(roll);
            return 0f;
        }
    }

    private void Awake()
    {
        InputReader = GetComponent<PlayerInputReader>();
        Motor = GetComponent<CharacterMotor>();

        CharacterAnimator characterAnimator = GetComponentInChildren<CharacterAnimator>();

        if (characterAnimator != null)
        {
            Animation = characterAnimator;
        }
        else
        {
            Animation = NullCharacterAnimation.Instance;
        }

        if (InputReader == null || Motor == null || viewCamera == null)
        {
            Debug.LogError("PlayerController requires a PlayerInputReader, a CharacterMotor, and an assigned view camera.", this);
            enabled = false;
            return;
        }

        if (normalAttack == null)
            normalAttack = Resources.Load<AttackDefinition>("PlayerAttacks/Attack1");
        if (runningAttack == null)
            runningAttack = Resources.Load<AttackDefinition>("PlayerAttacks/RunAttack");

        if (normalAttack == null || runningAttack == null)
            Debug.LogError("无法加载起手攻击。请在 Player Controller 指定缺失的 Normal Attack 或 Running Attack，或检查 Resources/PlayerAttacks 下的默认资源。", this);

        States = new StateMachine();
        Idle = new PlayerIdleState(this);
        Move = new PlayerMoveState(this);
        dodge = new PlayerDodgeState(this);
        attack = new PlayerAttackState(this);
        hit = new PlayerHitState(this);
        death = new PlayerDeathState(this);
    }

    private void Start()
    {
        if (States.CurrentState == null)
            States.Initialize(Idle);
    }

    private void Update()
    {
        if (InputReader.UiOwnsInput)
        {
            attack.ClearBufferedInput();
            // 松开移动意图后，起步和循环动画沿用原有的收步过渡。
            if (InputReader.DialogueOwnsInput)
                Animation.UpdateLocomotion(false, false, Vector2.zero, Time.unscaledDeltaTime);
            return;
        }
        float deltaTime = Time.deltaTime;
        if (CanAcceptCombatInput)
        {
            InputReader.Poll();
            if (InputReader.UiOwnsInput)
            {
                attack.ClearBufferedInput();
                return;
            }
            viewCamera.UpdateOrbit(InputReader.LookDeltaDegrees, InputReader.LockOnPressed, deltaTime);
            HandleActionInput();
        }
        else
        {
            viewCamera.UpdateOrbit(Vector2.zero, false, deltaTime);
        }

        States.Tick(deltaTime);
        if (States.CurrentState == Idle && viewCamera.LockedTarget != null && CanAcceptCombatInput)
            Motor.RequestMove(Vector3.zero, 0f, DirectionToLockedTarget());
        Motor.Tick(deltaTime);

        if (States.CurrentState == Idle || States.CurrentState == Move)
            Animation.UpdateLocomotion(Motor.HasMoveIntent, InputReader.SprintHeld,
                GetLocalDirection(Motor.TravelDirection), deltaTime);
    }

    private void HandleActionInput()
    {
        if (States.CurrentState == attack)
        {
            if (InputReader.DodgePressed)
                attack.QueueDodge(GetWorldMoveDirection(InputReader.MoveInput), dodgeBufferSeconds);
            else if (InputReader.AttackPressed)
                attack.QueueNext();
            return;
        }

        if (States.CurrentState != Idle && States.CurrentState != Move)
            return;

        if (InputReader.DodgePressed)
        {
            BeginDodge(GetWorldMoveDirection(InputReader.MoveInput));
            return;
        }

        if (!InputReader.AttackPressed)
            return;

        bool isRunning = States.CurrentState == Move && HasMoveInput && InputReader.SprintHeld
            && Motor.CurrentSpeed > walkSpeed;
        AttackDefinition opener = isRunning ? runningAttack : normalAttack;
        if (!attack.TryStart(opener))
            return;

        // 跑攻沿实际冲刺方向前冲，侧移跑起手时也只在这一帧转向。
        if (isRunning && viewCamera.LockedTarget == null)
            transform.rotation = Quaternion.LookRotation(GetWorldMoveDirection(InputReader.MoveInput), Vector3.up);
        States.ChangeState(attack);
    }

    internal void BeginDodge(Vector3 worldDirection)
    {
        dodge.Start(worldDirection.sqrMagnitude > 0.0001f ? GetLocalDirection(worldDirection) : Vector2.down);
    }

    private void LateUpdate()
    {
        if (InputReader.UiOwnsInput) return;
        Motor.FinishActionFrame(Time.deltaTime);
        if (States.CurrentState == attack)
            attack.AfterMotion();
    }

    private void OnEnable()
    {
        if (self == null)
            return;
        UnsubscribeFromCombatant();
        SubscribeToCombatant();
        if (!self.IsAlive)
            OnDied(self);
    }

    private void OnDisable()
    {
        UnsubscribeFromCombatant();
        if (States != null && (States.CurrentState == dodge || States.CurrentState == attack || States.CurrentState == hit))
            States.ChangeState(Idle);
    }

    public void ConfigureBattle(Combatant character, IReadOnlyList<Combatant> enemies)
    {
        UnsubscribeFromCombatant();
        self = character;
        opponents = enemies ?? Array.Empty<Combatant>();
        if (isActiveAndEnabled)
            SubscribeToCombatant();
    }

    private void SubscribeToCombatant()
    {
        if (self == null)
            return;
        EventCenter.Instance.AddEventListener<Combatant>(E_EventType.CombatantDamaged, OnDamaged, self);
        EventCenter.Instance.AddEventListener<Combatant>(E_EventType.CombatantDied, OnDied, self);
    }

    private void UnsubscribeFromCombatant()
    {
        if (self is null)
            return;
        EventCenter.Instance.RemoveEventListener<Combatant>(E_EventType.CombatantDamaged, OnDamaged, self);
        EventCenter.Instance.RemoveEventListener<Combatant>(E_EventType.CombatantDied, OnDied, self);
    }

    private void OnDamaged(Combatant damaged)
    {
        if (self.IsAlive && States != null)
            States.ChangeState(hit);
    }

    private void OnDied(Combatant defeated)
    {
        FinishBattle();
        if (States != null)
            States.ChangeState(death);
    }

    public void FinishBattle() => battleFinished = true;

    public void BeginDialoguePose(Transform partner)
    {
        if (partner == null || !CanStartDialogue) return;
        viewCamera.ClearLock();
        Motor.ResetMotion();
        States.ChangeState(Idle);
        Vector3 facing = Vector3.ProjectOnPlane(partner.position - transform.position, Vector3.up);
        if (facing.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(facing, Vector3.up);
    }

    public void ResetForBattle()
    {
        battleFinished = false;
        if (States == null)
            return;

        States.Initialize(Idle);
        SetProtection(DamageProtection.None);
        Motor.ResetMotion();
        Animation.ResetLocomotion();
        InputReader.RestoreGameplayCursor();
    }

    internal void StrikeTargets(AttackDefinition move, HashSet<Combatant> hitThisSwing)
    {
        if (!CanAcceptCombatInput || self == null)
            return;

        for (int i = 0; i < opponents.Count; i++)
        {
            Combatant target = opponents[i];
            if (target == null || !target.isActiveAndEnabled || !target.IsAlive || hitThisSwing.Contains(target))
                continue;
            if (self.ResolveStrike(target, move.Damage, move.Reach, move.HalfAngle) != StrikeResult.Miss)
                hitThisSwing.Add(target);
        }
    }

    internal void SetProtection(DamageProtection value)
    {
        if (self != null)
            self.Protection = value;
    }

    public void UpdateDodgeImmunity(float progress)
    {
        bool withinWindow = progress >= dodgeInvulnerability.x && progress <= dodgeInvulnerability.y;
        SetProtection(withinWindow ? DamageProtection.Dodge : DamageProtection.None);
    }

    private void OnValidate()
    {
        dodgeInvulnerability.x = Mathf.Clamp01(dodgeInvulnerability.x);
        dodgeInvulnerability.y = Mathf.Clamp(dodgeInvulnerability.y, dodgeInvulnerability.x, 1f);
    }

    public void FaceLockedTarget()
    {
        Vector3 direction = DirectionToLockedTarget();
        if (direction.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
    }

    private Vector3 DirectionToLockedTarget()
    {
        Transform target = viewCamera.LockedTarget;
        return target == null ? Vector3.zero : Vector3.ProjectOnPlane(target.position - transform.position, Vector3.up);
    }

    private Vector2 GetLocalDirection(Vector3 worldDirection)
    {
        Vector3 local = transform.InverseTransformDirection(worldDirection);
        return new Vector2(local.x, local.z);
    }

    public void RequestLocomotion()
    {
        Vector2 input = InputReader.MoveInput;
        Vector3 direction = GetWorldMoveDirection(input);
        float speed = (InputReader.SprintHeld ? runSpeed : walkSpeed) * Mathf.Clamp01(input.magnitude);
        Vector3 facing = DirectionToLockedTarget();
        if (facing.sqrMagnitude < 0.0001f)
            facing = strafeWhileMoving ? viewCamera.PlanarRotation * Vector3.forward : direction;
        Motor.RequestMove(direction, speed, facing);
    }

    public Vector3 GetWorldMoveDirection(Vector2 move)
    {
        if (move.sqrMagnitude < 0.0001f)
            return Vector3.zero;

        Vector3 direction = viewCamera.PlanarRotation * new Vector3(move.x, 0f, move.y);
        return direction.normalized;
    }
}
