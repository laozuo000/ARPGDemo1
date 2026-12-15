public sealed class PlayerDeathState : PlayerState
{
    public PlayerDeathState(PlayerController context) : base(context) { }

    public override void Enter()
    {
        Context.Motor.BeginActionMotion();
        Context.Animation.PlayAction("Death", 0.06f);
    }

    public override void Tick(float deltaTime) { }

    public override void Exit()
    {
        Context.Motor.EndActionMotion();
        Context.Animation.ResumeLocomotion();
    }
}
