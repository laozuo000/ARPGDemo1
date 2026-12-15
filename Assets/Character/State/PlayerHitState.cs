public sealed class PlayerHitState : PlayerState
{
    private float remaining;

    public PlayerHitState(PlayerController context) : base(context) { }

    public override void Enter()
    {
        remaining = Context.HitStunSeconds;
        Context.Motor.BeginActionMotion();
        Context.SetProtection(DamageProtection.HitStun);
        Context.Animation.PlayAction("Hit", 0.045f);
    }

    public override void Tick(float deltaTime)
    {
        remaining -= deltaTime;
        if (remaining <= 0f)
            Context.States.ChangeState(Context.HasMoveInput ? Context.Move : Context.Idle);
    }

    public override void Exit()
    {
        Context.SetProtection(DamageProtection.None);
        Context.Motor.EndActionMotion();
        Context.Animation.ResumeLocomotion();
    }
}
