public abstract class State<TContext> : IState
{
    protected readonly TContext Context;

    protected State(TContext context)
    {
        Context = context;
    }

    public virtual void Enter() { }

    public abstract void Tick(float deltaTime);

    public virtual void Exit() { }

}