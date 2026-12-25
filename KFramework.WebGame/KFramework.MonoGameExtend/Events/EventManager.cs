using System;
using System.Collections.Generic;

namespace KFramework.MonoGameExtend
{
    public delegate void EventManagerHandler<T>(in T evt) where T : struct;

    public static class EventManager
    {
        /// <summary>订阅事件；同一回调重复订阅会被忽略。</summary>
        public static void Subscribe<T>(EventManagerHandler<T> handler) where T : struct
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            EventChannel<T>.Subscribe(handler);
        }

        /// <summary>退订事件；未订阅时安全忽略。</summary>
        public static void Unsubscribe<T>(EventManagerHandler<T> handler) where T : struct
        {
            if (handler == null) return;
            EventChannel<T>.Unsubscribe(handler);
        }

        /// <summary>发布事件（同步分发；无监听者时直接返回）。</summary>
        public static void Publish<T>(in T evt) where T : struct
        {
            EventChannel<T>.Publish(in evt);
        }

        public static int SubscriberCount<T>() where T : struct => EventChannel<T>.Count;

        public static bool HasSubscribers<T>() where T : struct => EventChannel<T>.Count > 0;

        /// <summary>清空某类事件的全部监听。</summary>
        public static void Reset<T>() where T : struct => EventChannel<T>.Reset();

        /// <summary>清空所有已出现事件类型的监听（场景销毁 / 测试隔离时使用）。</summary>
        public static void ResetAll() => EventChannelRegistry.ResetAll();
    }

    /// <summary>单事件类型的监听表：List 存储（容量内订阅/退订不分配）；发布倒序遍历，回调中退订自身也不会跳过未处理项。</summary>
    internal static class EventChannel<T> where T : struct
    {
        private static readonly List<EventManagerHandler<T>> Handlers = new List<EventManagerHandler<T>>();

        static EventChannel()
        {
            EventChannelRegistry.Register(Reset);
        }

        public static int Count => Handlers.Count;

        public static void Subscribe(EventManagerHandler<T> handler)
        {
            for (int i = 0; i < Handlers.Count; i++)
            {
                if (Equals(Handlers[i], handler)) return;
            }
            Handlers.Add(handler);
        }

        public static void Unsubscribe(EventManagerHandler<T> handler)
        {
            for (int i = 0; i < Handlers.Count; i++)
            {
                if (Equals(Handlers[i], handler))
                {
                    Handlers.RemoveAt(i);
                    return;
                }
            }
        }

        public static void Publish(in T evt)
        {
            // 倒序：处理器在回调里退订自己（RemoveAt 当前下标）时，前面未处理的元素下标不变。
            for (int i = Handlers.Count - 1; i >= 0; i--)
            {
                Handlers[i](in evt);
            }
        }

        public static void Reset()
        {
            Handlers.Clear();
        }
    }

    /// <summary>记录已初始化的泛型事件通道，便于统一重置。</summary>
    internal static class EventChannelRegistry
    {
        private static readonly List<Action> Resets = new List<Action>();

        public static void Register(Action reset)
        {
            if (reset != null) Resets.Add(reset);
        }

        public static void ResetAll()
        {
            for (int i = 0; i < Resets.Count; i++) Resets[i]();
        }
    }
}
