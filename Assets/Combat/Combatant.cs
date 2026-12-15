using System;
using UnityEngine;

public enum DamageProtection { None, HitStun, Dodge }
public enum StrikeResult { Miss, Hit, Protected, Dodged }

[DisallowMultipleComponent]
public sealed class Combatant : MonoBehaviour
{
    [SerializeField] private string displayName;
    [SerializeField, Min(1)] private int maxHealth = 100;
    [SerializeField, Min(0.1f)] private float chestHeight = 1.15f;
    [SerializeField] private LayerMask obstructionMask = ~0;

    private RaycastHit[] sightHits = new RaycastHit[8];

    public int MaxHealth => maxHealth;
    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
    public int CurrentHealth { get; private set; }
    public bool IsAlive => CurrentHealth > 0;
    internal void RestoreDefeated() => CurrentHealth = 0;
    public DamageProtection Protection { get; set; }
    public bool Invulnerable => Protection != DamageProtection.None;
    // 只有本来会命中的挥击才触发，参数为攻击者。
    public event Action<Combatant> DodgeSucceeded;

    private void Awake()
    {
        Restore();
        if (!TryGetComponent<CombatFeedback>(out _))
            gameObject.AddComponent<CombatFeedback>();
    }

    internal void BeginWindup() => EventCenter.Instance.EventTriggerFrom(this, E_EventType.WindupStarted);
    internal void BeginSwing() => EventCenter.Instance.EventTriggerFrom(this, E_EventType.SwingStarted);

    public void Restore()
    {
        CurrentHealth = maxHealth;
        Protection = DamageProtection.None;
    }

    public int TryHeal(int amount)
    {
        if (!IsAlive || amount <= 0) return 0;
        int recovered = Mathf.Min(amount, maxHealth - CurrentHealth);
        CurrentHealth += recovered;
        return recovered;
    }

    public bool TryStrike(Combatant target, int damage, float reach, float halfAngle)
        => ResolveStrike(target, damage, reach, halfAngle) == StrikeResult.Hit;

    // 仅 Miss 允许同一挥击继续尝试。接触后即使因保护没有扣血，这一击也已结算。
    public StrikeResult ResolveStrike(Combatant target, int damage, float reach, float halfAngle)
    {
        if (!IsAlive || target == null || target == this || !target.IsAlive ||
            !isActiveAndEnabled || !target.isActiveAndEnabled || damage <= 0 || reach <= 0f)
            return StrikeResult.Miss;

        Vector3 offset = target.transform.position - transform.position;
        if (Mathf.Abs(offset.y) > Mathf.Max(chestHeight, target.chestHeight)) return StrikeResult.Miss;
        offset.y = 0f;
        if (offset.sqrMagnitude > reach * reach) return StrikeResult.Miss;
        Vector3 facing = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (Vector3.Angle(facing, offset) > halfAngle || !HasLineOfSightTo(target)) return StrikeResult.Miss;

        if (target.Protection == DamageProtection.Dodge)
        {
            target.DodgeSucceeded?.Invoke(this);
            return StrikeResult.Dodged;
        }
        if (target.Invulnerable) return StrikeResult.Protected;

        target.CurrentHealth = Mathf.Max(0, target.CurrentHealth - damage);
        var events = EventCenter.Instance;
        events.EventTriggerFrom(target, E_EventType.HitReceived, this);
        events.EventTriggerFrom(target, E_EventType.CombatantDamaged, target);
        if (!target.IsAlive)
            events.EventTriggerFrom(target, E_EventType.CombatantDied, target);
        return StrikeResult.Hit;
    }

    public bool HasLineOfSightTo(Combatant target)
    {
        if (target == null) return false;
        Vector3 origin = transform.position + Vector3.up * chestHeight;
        Vector3 offset = target.transform.position + Vector3.up * target.chestHeight - origin;
        float distance = offset.magnitude;
        if (distance < 0.001f) return true;

        int count;
        while (true)
        {
            count = Physics.RaycastNonAlloc(origin, offset / distance, sightHits, distance,
                obstructionMask, QueryTriggerInteraction.Ignore);
            if (count < sightHits.Length) break;
            Array.Resize(ref sightHits, sightHits.Length * 2);
        }
        for (int i = 0; i < count; i++)
        {
            // 角色可以被同一剑扫中；遮挡检测只考虑场景障碍。
            if (sightHits[i].collider.GetComponentInParent<Combatant>() == null)
                return false;
        }
        return true;
    }
}
