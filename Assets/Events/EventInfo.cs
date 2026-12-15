using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine.Events;

/// <summary>让字典可以同时保存无参和不同参数类型的事件。</summary>
internal abstract class EventInfoBase
{
    // 来源是具体实例。即使两个对象的值相同，或 Unity 已销毁了原生对象，仍按原引用退订。
    private sealed class SourceComparer : IEqualityComparer<object>
    {
        bool IEqualityComparer<object>.Equals(object x, object y) => ReferenceEquals(x, y);
        public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
    }

    protected static readonly IEqualityComparer<object> SourceIdentity = new SourceComparer();
    protected static readonly object AllSources = new();

    public abstract void Clear();
}

/// <summary>同名事件按来源分组。例如，每个角色只监听自己的受击通知。</summary>
internal abstract class EventListeners<TAction> : EventInfoBase where TAction : Delegate
{
    private readonly Dictionary<object, TAction> listeners = new(SourceIdentity);

    public void Add(object source, TAction listener)
    {
        if (listener == null) throw new ArgumentNullException(nameof(listener));
        object key = source ?? AllSources;
        listeners.TryGetValue(key, out TAction current);
        if (current != null && Array.IndexOf(current.GetInvocationList(), listener) >= 0) return;
        listeners[key] = (TAction)Delegate.Combine(current, listener);
    }

    public void Remove(object source, TAction listener)
    {
        object key = source ?? AllSources;
        if (!listeners.TryGetValue(key, out TAction current)) return;
        var remaining = (TAction)Delegate.Remove(current, listener);
        if (remaining == null) listeners.Remove(key);
        else listeners[key] = remaining;
    }

    // 先取出两组委托，再执行回调。回调里切换锁定目标或取消订阅只影响下一次通知。
    protected void GetListeners(object source, out TAction local, out TAction global)
    {
        local = null;
        if (source != null) listeners.TryGetValue(source, out local);
        listeners.TryGetValue(AllSources, out global);
    }

    public override void Clear() => listeners.Clear();
}

internal sealed class EventInfo : EventListeners<UnityAction>
{
    public void Invoke(object source)
    {
        GetListeners(source, out var local, out var global);
        local?.Invoke();
        global?.Invoke();
    }
}

internal sealed class EventInfo<T> : EventListeners<UnityAction<T>>
{
    public void Invoke(object source, T info)
    {
        GetListeners(source, out var local, out var global);
        local?.Invoke(info);
        global?.Invoke(info);
    }
}
