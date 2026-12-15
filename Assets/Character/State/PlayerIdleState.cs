public sealed class PlayerIdleState : PlayerState
{
    public PlayerIdleState(PlayerController context) : base(context) { }

    public override void Tick(float deltaTime)
    {
        if (Context.HasMoveInput)
            Context.States.ChangeState(Context.Move);
    }
}
