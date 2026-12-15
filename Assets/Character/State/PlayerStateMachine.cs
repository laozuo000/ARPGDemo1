public class PlayerStateMachine : StateMachine
{

    public IState IdleState { get; }

    public void ChangeState(PlayerStateMachine next)
    {
        if (next == null)
            return;
    }
}