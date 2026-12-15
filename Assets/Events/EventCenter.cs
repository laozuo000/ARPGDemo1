using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>主线程同步分发游戏事件。省略 source 时监听所有来源，传入实例可限定来源。</summary>
public sealed class EventCenter
{
    public static EventCenter Instance { get; } = new EventCenter();

    private readonly Dictionary<E_EventType, EventInfoBase> eventDic = new()
    {
        [E_EventType.WindupStarted] = new EventInfo(),
        [E_EventType.SwingStarted] = new EventInfo(),
        [E_EventType.HitReceived] = new EventInfo<Combatant>(), // 来源为受击者，参数为攻击者
        [E_EventType.CombatantDamaged] = new EventInfo<Combatant>(),
        [E_EventType.CombatantDied] = new EventInfo<Combatant>(),
        [E_EventType.DialogueCompleted] = new EventInfo<DialogueNpc>(),
        [E_EventType.UIVisibilityChanged] = new EventInfo<UIVisibilityChange>(),
        [E_EventType.InventoryChanged] = new EventInfo<ItemContainer>(),
        [E_EventType.InventoryMoveRequested] = new EventInfo<InventoryMoveRequest>(),
        [E_EventType.InventoryUseRequested] = new EventInfo<int>(),
        [E_EventType.InventorySplitRequested] = new EventInfo<int>(),
        [E_EventType.InventoryDiscardRequested] = new EventInfo<int>(),
        [E_EventType.InventorySortRequested] = new EventInfo(),
        [E_EventType.InventoryCloseRequested] = new EventInfo(),
        [E_EventType.ShopBuyRequested] = new EventInfo<int>(),
        [E_EventType.ShopCloseRequested] = new EventInfo()
    };

    private EventCenter() { }

    // 编辑器关闭域重载时，静态单例会跨 Play 会话保留。
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession() => Instance.Clear();

    public void AddEventListener(E_EventType eventName, UnityAction func, object source = null)
        => Get<EventInfo>(eventName).Add(source, func);

    public void AddEventListener<T>(E_EventType eventName, UnityAction<T> func, object source = null)
        => Get<EventInfo<T>>(eventName).Add(source, func);

    public void RemoveEventListener(E_EventType eventName, UnityAction func, object source = null)
        => Get<EventInfo>(eventName).Remove(source, func);

    public void RemoveEventListener<T>(E_EventType eventName, UnityAction<T> func, object source = null)
        => Get<EventInfo<T>>(eventName).Remove(source, func);

    /// <summary>发送无来源的全局通知，只有未指定来源的监听者会收到。</summary>
    public void EventTrigger(E_EventType eventName)
        => Get<EventInfo>(eventName).Invoke(null);

    public void EventTrigger<T>(E_EventType eventName, T info)
        => Get<EventInfo<T>>(eventName).Invoke(null, info);

    /// <summary>先通知指定来源的监听者，再通知全局监听者。</summary>
    public void EventTriggerFrom(object source, E_EventType eventName)
        => Get<EventInfo>(eventName).Invoke(source);

    public void EventTriggerFrom<T>(object source, E_EventType eventName, T info)
        => Get<EventInfo<T>>(eventName).Invoke(source, info);

    public void Clear(E_EventType eventName) => eventDic[eventName].Clear();

    public void Clear()
    {
        foreach (EventInfoBase entry in eventDic.Values)
            entry.Clear();
    }

    private TEvent Get<TEvent>(E_EventType eventName) where TEvent : EventInfoBase
    {
        if (!eventDic.TryGetValue(eventName, out EventInfoBase entry))
            throw new ArgumentOutOfRangeException(nameof(eventName), eventName, "事件尚未注册。");
        if (entry is TEvent typed) return typed;
        throw new InvalidOperationException($"事件 {eventName} 的类型为 {entry.GetType()}，调用时使用了 {typeof(TEvent)}。");
    }
}
