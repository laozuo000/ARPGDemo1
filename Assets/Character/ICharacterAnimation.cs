using UnityEngine;

public interface ICharacterAnimation
{
    void UpdateLocomotion(bool wantsMove, bool wantsRun, Vector2 localDirection, float deltaTime);
    bool TryPlayDodge(Vector2 localDirection);
    bool DodgeFinished { get; }
    bool UsesRootMotion { get; }
    bool TryGetDodgeProgress(out float normalizedTime);
    bool TryPlayAttack(AttackDefinition attack);
    bool TryGetAttackProgress(out float normalizedTime);

    void PlayAction(string stateName, float fade = 0.1f);
    void ResumeLocomotion();
    void ResetLocomotion();
}

public sealed class NullCharacterAnimation : ICharacterAnimation
{
    public static readonly NullCharacterAnimation Instance = new NullCharacterAnimation();
    private NullCharacterAnimation() { }

    public void UpdateLocomotion(bool wantsMove, bool wantsRun, Vector2 localDirection, float deltaTime) { }
    public bool TryPlayDodge(Vector2 localDirection) => false;
    public bool DodgeFinished => true;
    public bool UsesRootMotion => false;
    public bool TryGetDodgeProgress(out float normalizedTime)
    {
        normalizedTime = 0f;
        return false;
    }
    public bool TryPlayAttack(AttackDefinition attack) => false;

    public bool TryGetAttackProgress(out float normalizedTime)
    {
        normalizedTime = 0f;
        return false;
    }

    public void PlayAction(string stateName, float fade = 0.1f) { }
    public void ResumeLocomotion() { }
    public void ResetLocomotion() { }
}
