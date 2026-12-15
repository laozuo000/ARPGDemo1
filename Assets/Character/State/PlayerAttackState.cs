using System.Collections.Generic;
using UnityEngine;

public sealed class PlayerAttackState : PlayerState
{
    private readonly HashSet<Combatant> hitThisSwing = new HashSet<Combatant>();
    private readonly Combatant fighter;
    private AttackDefinition currentAttack;
    private bool nextQueued;
    private bool swingStarted;
    private float lastCheckedProgress;
    private double dodgeExpiresAt = double.NegativeInfinity;
    private Vector3 dodgeDirection;

    public AttackDefinition CurrentAttack => currentAttack;
    public bool HasBufferedCombo => nextQueued;
    public bool HasBufferedDodge => Time.timeAsDouble <= dodgeExpiresAt;

    public PlayerAttackState(PlayerController context) : base(context)
    {
        fighter = context.GetComponent<Combatant>();
    }

    public bool TryStart(AttackDefinition attack)
    {
        if (attack == null || !Context.Animation.TryPlayAttack(attack))
            return false;

        currentAttack = attack;
        ClearBufferedInput();
        swingStarted = false;
        hitThisSwing.Clear();
        lastCheckedProgress = -1f;
        Context.FaceLockedTarget();
        return true;
    }

    public override void Enter()
    {
        Context.Motor.BeginActionMotion();
    }

    public void QueueNext()
    {
        if (nextQueued || currentAttack == null)
            return;

        if (Context.Animation.TryGetAttackProgress(out float progress) && currentAttack.CanBufferNext(progress))
            nextQueued = true;
    }

    public void QueueDodge(Vector3 worldDirection, float lifetime)
    {
        // 相机可能在等待收招时转动，保留按下时的世界方向。
        dodgeDirection = worldDirection;
        dodgeExpiresAt = Time.timeAsDouble + lifetime;
    }

    public void ClearBufferedInput()
    {
        nextQueued = false;
        dodgeExpiresAt = double.NegativeInfinity;
    }

    public override void Tick(float deltaTime)
    {
        if (currentAttack == null || !Context.Animation.TryGetAttackProgress(out float progress))
        {
            ReturnToLocomotion();
            return;
        }

        // Update 里可能在低帧率下直接越过接招点，切换片段前结算上一剑。
        CheckHit(progress);
        if (HasBufferedDodge && Context.CanAcceptCombatInput && progress >= currentAttack.DodgeCancelStart)
        {
            Context.BeginDodge(dodgeDirection);
            return;
        }

        if (nextQueued && Context.CanAcceptCombatInput && progress >= currentAttack.ComboTransition)
        {
            nextQueued = false;
            if (TryStart(currentAttack.NextAttack))
                return;
        }

        if (progress >= 1f)
            ReturnToLocomotion();
    }

    public void AfterMotion()
    {
        if (Context.Animation.TryGetAttackProgress(out float progress))
            CheckHit(progress);
    }

    private void CheckHit(float progress)
    {
        if (currentAttack == null || progress <= lastCheckedProgress)
            return;

        if (currentAttack.CrossesHitWindow(lastCheckedProgress, progress))
        {
            if (!swingStarted)
            {
                swingStarted = true;
                fighter?.BeginSwing();
            }
            Context.StrikeTargets(currentAttack, hitThisSwing);
        }

        lastCheckedProgress = progress;
    }

    private void ReturnToLocomotion()
    {
        Context.States.ChangeState(Context.HasMoveInput ? Context.Move : Context.Idle);
    }

    public override void Exit()
    {
        currentAttack = null;
        ClearBufferedInput();
        Context.Motor.EndActionMotion();
        Context.Animation.ResumeLocomotion();
    }
}
