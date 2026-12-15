using UnityEngine;

[DisallowMultipleComponent]
public sealed class EnemyController : MonoBehaviour
{
    [Header("发现与追击")]
    [SerializeField, Min(1f)] private float sightRange = 8f;
    [SerializeField, Min(0.1f)] private float chaseSpeed = 2.8f;
    [SerializeField, Min(1f)] private float turnSpeed = 330f;

    [Header("巡逻")]
    [SerializeField, Min(0f)] private float wanderRadius = 2.5f;
    [SerializeField, Min(0.1f)] private float wanderSpeed = 1.2f;

    [Header("近战")]
    [SerializeField, Min(0.2f)] private float attackDistance = 1.85f;
    [SerializeField, Min(0.2f)] private float strikeReach = 2.4f;
    [SerializeField, Range(5f, 90f)] private float strikeHalfAngle = 58f;
    [SerializeField, Min(1)] private int damage = 22;
    [SerializeField, Min(0.2f)] private float windupSeconds = 0.58f;
    [SerializeField] private RuntimeAnimatorController animationController;

    // 同一剑的第 4~5 帧是举剑姿势，第 9~15 帧扫过身前。蓄力结束后从举剑处继续播放。
    private const float SwingOffset = 0.075f;
    private const float StrikeOpens = 0.15f;
    private const float StrikeCloses = 0.25f;
    private const float RecoveryStarts = 0.40f;
    private const float RecoveryDuration = 1.03f;
    private const float SwingClipLength = 1.5833334f;

    private static readonly int IdleAnimation = Animator.StringToHash("Base Layer.Idle");
    private static readonly int ChaseAnimation = Animator.StringToHash("Base Layer.Chase");
    private static readonly int WindupAnimation = Animator.StringToHash("Base Layer.Windup");
    private static readonly int AttackAnimation = Animator.StringToHash("Base Layer.Attack");
    private static readonly int HitAnimation = Animator.StringToHash("Base Layer.Hit");
    private static readonly int DeathAnimation = Animator.StringToHash("Base Layer.Death");

    private readonly StateMachine machine = new StateMachine();
    private Combatant self;
    private Combatant player;
    private Animator animator;
    private CharacterController capsule;
    private Vector3 homePosition;
    private Vector3 planarVelocity;
    private float verticalVelocity;
    private float staggerProtectedUntil;
    private IdleState idle;
    private WanderState wander;
    private ChaseState chase;
    private WindupState windup;
    private StrikeState strike;
    private RecoveryState recovery;
    private HitState hit;
    private DeadState dead;

    public string StateLabel => (machine.CurrentState as EnemyState)?.Label ?? "待机";
    public bool IsTelegraphing => windup != null && machine.CurrentState == windup;

    public void Initialize(Combatant owner, Combatant opponent)
    {
        if (owner == null || opponent == null || owner == opponent)
            return;
        if (self == owner && player == opponent)
            return;

        Unsubscribe();
        self = owner;
        player = opponent;
        homePosition = transform.position;
        capsule = GetComponent<CharacterController>();
        if (capsule == null)
        {
            capsule = gameObject.AddComponent<CharacterController>();
            capsule.height = 1.8f;
            capsule.center = new Vector3(0f, 0.9f, 0f);
            capsule.radius = 0.35f;
            capsule.stepOffset = 0.25f;
        }

        animator = GetComponentInChildren<Animator>();
        if (animationController == null)
            animationController = Resources.Load<RuntimeAnimatorController>("EnemyCombat");
        if (animator != null && animationController != null)
        {
            animator.runtimeAnimatorController = animationController;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
        else
        {
            Debug.LogError("敌人需要带 Avatar 的 Animator 和 EnemyCombat 动画控制器。", this);
        }

        idle = new IdleState(this);
        wander = new WanderState(this);
        chase = new ChaseState(this);
        windup = new WindupState(this);
        strike = new StrikeState(this);
        recovery = new RecoveryState(this);
        hit = new HitState(this);
        dead = new DeadState(this);
        if (isActiveAndEnabled)
            Subscribe();
        ResetForBattle();
    }

    public void ResetForBattle()
    {
        if (self == null)
            return;
        planarVelocity = Vector3.zero;
        verticalVelocity = 0f;
        staggerProtectedUntil = 0f;
        if (self.IsAlive)
            capsule.enabled = true;
        machine.Initialize(self.IsAlive ? (IState)idle : dead);
    }

    private void OnEnable() => Subscribe();
    private void OnDisable() => Unsubscribe();

    private void Subscribe()
    {
        if (self == null)
            return;
        EventCenter.Instance.AddEventListener<Combatant>(E_EventType.CombatantDamaged, OnDamaged, self);
        EventCenter.Instance.AddEventListener<Combatant>(E_EventType.CombatantDied, OnDied, self);
    }

    private void Unsubscribe()
    {
        if (self is null)
            return;
        EventCenter.Instance.RemoveEventListener<Combatant>(E_EventType.CombatantDamaged, OnDamaged, self);
        EventCenter.Instance.RemoveEventListener<Combatant>(E_EventType.CombatantDied, OnDied, self);
    }

    private void OnDamaged(Combatant _)
    {
        if (!self.IsAlive || machine.CurrentState == strike || Time.time < staggerProtectedUntil)
            return;
        staggerProtectedUntil = Time.time + 1.65f;
        machine.ChangeState(hit);
    }

    private void OnDied(Combatant _) => machine.ChangeState(dead);

    private void Update()
    {
        if (self == null || !capsule.enabled || Time.deltaTime <= 0f)
            return;
        // 模态 UI 刚打开时，本帧的 deltaTime 可能仍大于零。
        if (player != null && player.IsAlive && UIManager.Current != null && UIManager.Current.BlocksGameplay)
            return;
        float dt = Time.deltaTime;
        planarVelocity = Vector3.zero;
        if (!self.IsAlive)
            machine.ChangeState(dead);
        else if (player == null || !player.IsAlive)
            machine.ChangeState(idle);

        machine.Tick(dt);
        verticalVelocity = capsule.isGrounded && verticalVelocity < 0f
            ? -2f : verticalVelocity - 20f * dt;
        CollisionFlags collisions = capsule.Move((planarVelocity + Vector3.up * verticalVelocity) * dt);
        // Keep gravity until the body lands, then let characters and the camera pass through it.
        if (machine.CurrentState == dead && (collisions & CollisionFlags.Below) != 0)
            capsule.enabled = false;
        else if (machine.CurrentState == wander && (collisions & CollisionFlags.Sides) != 0)
            machine.ChangeState(idle);
    }

    private Vector3 ToPlayer => Vector3.ProjectOnPlane(player.transform.position - transform.position, Vector3.up);

    private bool CanSeePlayer(float range)
    {
        return player != null && player.IsAlive && ToPlayer.sqrMagnitude <= range * range &&
               self.HasLineOfSightTo(player);
    }

    private bool HasWalkableGround(Vector3 heading, float step)
    {
        Bounds bounds = capsule.bounds;
        float clearance = Mathf.Max(0.1f, capsule.stepOffset + capsule.skinWidth);
        Vector3 origin = new Vector3(bounds.center.x, bounds.min.y + clearance, bounds.center.z) +
                         heading * (bounds.extents.x + step);
        return Physics.Raycast(origin, Vector3.down, out RaycastHit hit, clearance * 2f,
                   Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
               Vector3.Angle(hit.normal, Vector3.up) <= capsule.slopeLimit;
    }

    private void Face(Vector3 direction, float degrees)
    {
        if (direction.sqrMagnitude < 0.0001f)
            return;
        var rotation = Quaternion.LookRotation(direction);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, rotation, degrees);
    }

    private void Animate(int state, float blend = 0.1f, float speed = 1f)
    {
        if (animator == null || animator.runtimeAnimatorController == null)
            return;
        animator.speed = speed;
        animator.CrossFadeInFixedTime(state, blend, 0, 0f);
    }

    private abstract class EnemyState : State<EnemyController>
    {
        public string Label { get; }
        protected float Elapsed { get; private set; }
        protected EnemyState(EnemyController enemy, string label) : base(enemy) { Label = label; }

        public sealed override void Enter()
        {
            Elapsed = 0f;
            Begin();
        }

        public sealed override void Tick(float dt)
        {
            Elapsed += dt;
            Step(dt);
        }

        protected virtual void Begin() { }
        protected virtual void Step(float dt) { }
    }

    private sealed class IdleState : EnemyState
    {
        private float pause;
        public IdleState(EnemyController enemy) : base(enemy, "待机") { }
        protected override void Begin()
        {
            pause = Random.Range(0.35f, 1.2f);
            Context.Animate(IdleAnimation);
        }
        protected override void Step(float dt)
        {
            if (Context.player == null || !Context.player.IsAlive) return;
            if (Context.CanSeePlayer(Context.sightRange))
                Context.machine.ChangeState(Context.chase);
            else if (Elapsed >= pause && Context.wanderRadius > 0f)
                Context.machine.ChangeState(Context.wander);
        }
    }

    private sealed class WanderState : EnemyState
    {
        private Vector3 destination;
        public WanderState(EnemyController enemy) : base(enemy, "巡逻") { }

        protected override void Begin()
        {
            Vector2 offset = Random.insideUnitCircle * Context.wanderRadius;
            destination = Context.homePosition + new Vector3(offset.x, 0f, offset.y);
            Context.Animate(ChaseAnimation, 0.15f, Context.wanderSpeed / Context.chaseSpeed);
        }

        protected override void Step(float dt)
        {
            if (Context.CanSeePlayer(Context.sightRange))
            {
                Context.machine.ChangeState(Context.chase);
                return;
            }

            Vector3 direction = Vector3.ProjectOnPlane(destination - Context.transform.position, Vector3.up);
            float distance = direction.magnitude;
            if (distance <= 0.12f || !Context.HasWalkableGround(direction.normalized, Mathf.Min(distance, Context.wanderSpeed * dt)))
            {
                Context.machine.ChangeState(Context.idle);
                return;
            }
            Context.Face(direction, Context.turnSpeed * dt);
            if (Vector3.Angle(Context.transform.forward, direction) > 35f) return;
            float speed = Mathf.Min(Context.wanderSpeed, distance / Mathf.Max(dt, 0.001f));
            Context.planarVelocity = direction.normalized * speed;
        }
    }

    private sealed class ChaseState : EnemyState
    {
        public ChaseState(EnemyController enemy) : base(enemy, "追击") { }
        protected override void Begin() => Context.Animate(ChaseAnimation);
        protected override void Step(float dt)
        {
            Vector3 direction = Context.ToPlayer;
            float distance = direction.magnitude;
            if (!Context.CanSeePlayer(Context.sightRange * 1.4f))
            {
                Context.machine.ChangeState(Context.idle);
                return;
            }
            Context.Face(direction, Context.turnSpeed * dt);
            if (distance <= Context.attackDistance)
            {
                if (Vector3.Angle(Context.transform.forward, direction) <= 25f)
                    Context.machine.ChangeState(Context.windup);
                return;
            }
            float speed = Mathf.Min(Context.chaseSpeed, (distance - Context.attackDistance + 0.03f) / Mathf.Max(dt, 0.001f));
            Context.planarVelocity = direction.normalized * speed;
        }
    }

    private sealed class WindupState : EnemyState
    {
        public WindupState(EnemyController enemy) : base(enemy, "蓄力") { }
        protected override void Begin()
        {
            Context.self.BeginWindup();
            Context.Animate(WindupAnimation, 0.02f, SwingOffset / Context.windupSeconds);
        }
        protected override void Step(float dt)
        {
            if (Elapsed < Context.windupSeconds * 0.55f)
                Context.Face(Context.ToPlayer, Context.turnSpeed * 0.4f * dt);
            if (Elapsed >= Context.windupSeconds)
                Context.machine.ChangeState(Context.strike);
        }
    }

    private sealed class StrikeState : EnemyState
    {
        private bool resolved;
        public StrikeState(EnemyController enemy) : base(enemy, "挥击") { }
        protected override void Begin()
        {
            resolved = false;
            Context.self.BeginSwing();
            if (Context.animator == null || Context.animator.runtimeAnimatorController == null)
                return;
            Context.animator.speed = 1f;
            Context.animator.Play(AttackAnimation, 0, SwingOffset / SwingClipLength);
        }

        protected override void Step(float dt)
        {
            float clipTime = SwingOffset + Elapsed;
            if (!resolved && clipTime >= StrikeOpens && clipTime - dt < StrikeCloses)
            {
                StrikeResult result = Context.self.ResolveStrike(Context.player, Context.damage,
                    Context.strikeReach, Context.strikeHalfAngle);
                resolved = result != StrikeResult.Miss;
            }
            if (clipTime >= RecoveryStarts)
                Context.machine.ChangeState(Context.recovery);
        }
    }

    private sealed class RecoveryState : EnemyState
    {
        public RecoveryState(EnemyController enemy) : base(enemy, "收招") { }
        // 同一段动画继续播完挥剑后的回收动作。
        protected override void Step(float dt)
        {
            if (Elapsed >= RecoveryDuration)
                Context.machine.ChangeState(Context.chase);
        }
    }

    private sealed class HitState : EnemyState
    {
        public HitState(EnemyController enemy) : base(enemy, "受击") { }
        protected override void Begin() => Context.Animate(HitAnimation, 0.045f);
        protected override void Step(float dt)
        {
            if (Elapsed >= 0.41f)
                Context.machine.ChangeState(Context.chase);
        }
    }

    private sealed class DeadState : EnemyState
    {
        public DeadState(EnemyController enemy) : base(enemy, "倒地") { }
        protected override void Begin() => Context.Animate(DeathAnimation, 0.08f);
    }
}
