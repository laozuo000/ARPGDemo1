using UnityEngine;

[RequireComponent(typeof(Animator))]
[DisallowMultipleComponent]
public sealed class CharacterAnimator : MonoBehaviour, ICharacterAnimation
{
    private enum Phase { Unset, Idle, Start, Loop, Stop, Dodge, Attack, Action }

    [SerializeField] private Animator animator;
    [Tooltip("走跑动画之间的混合时长，单位为秒。")]
    [SerializeField, Min(0f)] private float fadeSeconds = 0.08f;

    [Tooltip("角色的攻击根运动总开关。每一招可以在 AttackDefinition 里单独关闭。")]
    [SerializeField] private bool useAttackRootMotion = true;

    private static readonly int MoveX = Animator.StringToHash("MoveX");
    private static readonly int MoveY = Animator.StringToHash("MoveY");
    private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
    private static readonly int WalkStart = Animator.StringToHash("Base Layer.WalkStart");
    private static readonly int WalkLoop = Animator.StringToHash("Base Layer.WalkLoop");
    private static readonly int WalkStop = Animator.StringToHash("Base Layer.WalkStop");
    private static readonly int RunStart = Animator.StringToHash("Base Layer.RunStart");
    private static readonly int RunLoop = Animator.StringToHash("Base Layer.RunLoop");
    private static readonly int RunStop = Animator.StringToHash("Base Layer.RunStop");
    private static readonly int Dodge = Animator.StringToHash("Base Layer.Dodge");

    private AttackDefinition playingAttack;
    private CharacterMotor motor;
    private Phase phase;
    private bool runGait;
    private int stateHash;
    private int enteredFrame;

    private void Awake()
    {
        if (animator == null)
            animator = GetComponent<Animator>();
        if (animator == null || animator.gameObject != gameObject)
        {
            Debug.LogError("CharacterAnimator 必须与接收根运动的 Animator 挂在同一物体上。", this);
            enabled = false;
            return;
        }

        motor = GetComponentInParent<CharacterMotor>();
        // OnAnimatorMove 接管根运动。只设置一次，切换动作时切换此开关会重置 Animator。
        animator.applyRootMotion = true;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
    }

    private void OnEnable() => phase = Phase.Unset;

    private bool CanAnimate => isActiveAndEnabled && animator != null &&
        animator.isActiveAndEnabled && animator.runtimeAnimatorController != null;

    public void UpdateLocomotion(bool wantsMove, bool wantsRun, Vector2 localDirection, float deltaTime)
    {
        if (!CanAnimate || phase == Phase.Dodge || phase == Phase.Attack || phase == Phase.Action)
            return;

        if (!wantsMove)
        {
            if (phase == Phase.Start || phase == Phase.Loop)
            {
                FadeTo(Phase.Stop, runGait ? RunStop : WalkStop, fadeSeconds);
            }
            else if (phase == Phase.Unset)
            {
                FadeTo(Phase.Idle, Idle, fadeSeconds);
            }
            else if (phase == Phase.Stop && runGait)
            {
                if (AtEnd(deltaTime, out float stopFade))
                    FadeTo(Phase.Idle, Idle, stopFade);
            }
            else if (phase == Phase.Stop)
            {
                // WalkStop 的末帧和 Idle 的首帧对齐，等收脚结束再切。
                AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
                if (state.fullPathHash == WalkStop && state.normalizedTime >= 1f)
                    FadeTo(Phase.Idle, Idle, 0.02f);
            }
            return;
        }

        if (localDirection.sqrMagnitude > 0.0001f)
        {
            Vector2 direction = localDirection.normalized;
            if (phase == Phase.Idle || phase == Phase.Unset)
            {
                SetDirection(direction);
            }
            else
            {
                // 按住 W 再按 A 或 D 时，平滑切换到斜前走。
                const float directionDampTime = 0.10f;
                animator.SetFloat(MoveX, direction.x, directionDampTime, deltaTime);
                animator.SetFloat(MoveY, direction.y, directionDampTime, deltaTime);
            }
        }

        bool gaitChanged = wantsRun != runGait;
        runGait = wantsRun;

        if (phase == Phase.Unset || phase == Phase.Idle || phase == Phase.Stop)
            FadeTo(Phase.Start, runGait ? RunStart : WalkStart, fadeSeconds);
        else if (gaitChanged)
            FadeTo(Phase.Loop, runGait ? RunLoop : WalkLoop, fadeSeconds);
        else if (phase == Phase.Start && AtEnd(deltaTime, out float startFade))
            FadeTo(Phase.Loop, runGait ? RunLoop : WalkLoop, startFade);
    }

    // 根据当前方向实际混合出的片长衔接起步或停步，避免短片段重复播放第一步。
    private bool AtEnd(float deltaTime, out float fade)
    {
        fade = 0f;
        if (Time.frameCount == enteredFrame)
            return false;
        AnimatorStateInfo state = animator.IsInTransition(0)
            ? animator.GetNextAnimatorStateInfo(0)
            : animator.GetCurrentAnimatorStateInfo(0);
        if (state.fullPathHash != stateHash)
            return false;

        float secondsLeft = Mathf.Max(0f, 1f - state.normalizedTime) * state.length;
        fade = Mathf.Min(fadeSeconds, secondsLeft);
        return secondsLeft <= Mathf.Max(fadeSeconds, deltaTime);
    }

    public bool TryPlayDodge(Vector2 localDirection)
    {
        if (!CanAnimate || motor == null || phase == Phase.Dodge || phase == Phase.Attack || phase == Phase.Action || !animator.HasState(0, Dodge))
            return false;

        SetDirection(localDirection.sqrMagnitude > 0.0001f ? localDirection.normalized : Vector2.down);
        phase = Phase.Dodge;
        enteredFrame = Time.frameCount;
        // 从首帧直接进入，避免把上一个走跑片段的根位移混进闪避。
        animator.Play(Dodge, 0, 0f);
        return true;
    }

    public bool DodgeFinished => !TryGetDodgeProgress(out float progress) || progress >= 1f;

    public bool TryGetDodgeProgress(out float normalizedTime)
    {
        normalizedTime = 0f;
        if (phase != Phase.Dodge || !CanAnimate)
            return false;
        if (Time.frameCount == enteredFrame)
            return true;
        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
        normalizedTime = state.normalizedTime;
        return state.fullPathHash == Dodge;
    }

    public bool TryPlayAttack(AttackDefinition attack)
    {
        if (!CanAnimate || motor == null || phase == Phase.Dodge || phase == Phase.Action || attack == null)
            return false;

        string path = attack.AnimatorStatePath;
        if (string.IsNullOrWhiteSpace(path))
        {
            Debug.LogWarning($"Attack definition '{attack.name}' has no Animator state path.", attack);
            return false;
        }
        int hash = Animator.StringToHash(path);
        if (!animator.HasState(0, hash))
        {
            Debug.LogWarning($"Missing Animator state '{path}' for attack '{attack.name}'.", attack);
            return false;
        }

        playingAttack = attack;
        phase = Phase.Attack;
        stateHash = hash;
        enteredFrame = Time.frameCount;
        animator.Play(hash, 0, 0f);
        return true;
    }

    public bool TryGetAttackProgress(out float normalizedTime)
    {
        normalizedTime = 0f;
        if (!CanAnimate || phase != Phase.Attack)
            return false;
        if (enteredFrame == Time.frameCount)
            return true;

        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
        if (state.fullPathHash != stateHash)
            return false;

        normalizedTime = state.normalizedTime;
        return true;
    }

    public bool UsesRootMotion => phase == Phase.Dodge ||
        (phase == Phase.Attack && useAttackRootMotion && playingAttack != null && playingAttack.UseRootMotion);

    private void OnAnimatorMove()
    {
        if (motor == null || !UsesRootMotion)
            return;

        int expected = phase == Phase.Dodge ? Dodge : stateHash;
        if (animator.GetCurrentAnimatorStateInfo(0).fullPathHash == expected)
            motor.ApplyActionRootMotion(animator.deltaPosition, animator.deltaRotation);
    }

    public void PlayAction(string stateName, float fade = 0.1f)
    {
        if (!CanAnimate || phase == Phase.Dodge || phase == Phase.Attack || string.IsNullOrWhiteSpace(stateName))
            return;

        string path = stateName.StartsWith("Base Layer.", System.StringComparison.Ordinal)
            ? stateName : "Base Layer." + stateName;
        int hash = Animator.StringToHash(path);
        if (hash != Dodge && animator.HasState(0, hash))
            FadeTo(Phase.Action, hash, Mathf.Max(0f, fade));
    }

    public void ResumeLocomotion()
    {
        playingAttack = null;
        if (phase == Phase.Dodge || phase == Phase.Attack || phase == Phase.Action)
            phase = Phase.Unset;
    }

    public void ResetLocomotion()
    {
        playingAttack = null;
        phase = Phase.Unset;
        if (!CanAnimate)
            return;

        runGait = false;
        SetDirection(Vector2.zero);
        FadeTo(Phase.Idle, Idle, 0f);
    }

    private void FadeTo(Phase next, int hash, float duration)
    {
        phase = next;
        stateHash = hash;
        enteredFrame = Time.frameCount;
        animator.CrossFadeInFixedTime(hash, duration, 0, 0f);
    }

    private void SetDirection(Vector2 direction)
    {
        animator.SetFloat(MoveX, direction.x);
        animator.SetFloat(MoveY, direction.y);
    }
}
