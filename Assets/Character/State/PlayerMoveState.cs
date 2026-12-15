public sealed class PlayerMoveState : PlayerState
{
    public PlayerMoveState(PlayerController context) : base(context) { }
    public override void Enter()
    {
        Context.RequestLocomotion();
    }

    public override void Tick(float timeDelta)
    {
        if (!Context.HasMoveInput)
        {
            Context.States.ChangeState(Context.Idle);
            return;
        }

        Context.RequestLocomotion();
    }
}
