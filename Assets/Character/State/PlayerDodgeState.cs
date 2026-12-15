using UnityEngine;

public sealed class PlayerDodgeState : PlayerState
{
    private Vector2 direction;

    public PlayerDodgeState(PlayerController context) : base(context) { }

    public void Start(Vector2 localDirection)
    {
        direction = localDirection;
        Context.States.ChangeState(this);
    }

    public override void Enter()
    {
        // 先由攻击状态的 Exit 交还动画与位移控制权，再启动闪避。
        // 如果动画缺失，下一次 Tick 走正常退出路径，不授予无敌。
        if (!Context.Animation.TryPlayDodge(direction))
            return;

        Context.Motor.BeginActionMotion();
        Context.UpdateDodgeImmunity(0f);
    }

    public override void Tick(float deltaTime)
    {
        if (!Context.Animation.TryGetDodgeProgress(out float progress) || progress >= 1f)
        {
            Context.States.ChangeState(Context.HasMoveInput ? Context.Move : Context.Idle);
            return;
        }

        Context.UpdateDodgeImmunity(progress);
    }

    public override void Exit()
    {
        Context.Motor.EndActionMotion();
        Context.SetProtection(DamageProtection.None);
        Context.Animation.ResumeLocomotion();
    }
}
