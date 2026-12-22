using System;
using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient2.Game.Model.Events
{
    /// <summary>事件回调：事件经 <c>in</c> 传入，结构体事件零复制、零装箱。</summary>
    public delegate void EventHandler<T>(in T evt) where T : struct;

    /// <summary>
    /// 通用高性能事件管理器（单线程主循环使用）。
    /// <para>
    /// 设计要点：
    /// 1. 按事件类型静态泛型分道（<see cref="EventChannel{T}"/>），发布路径没有字典查找、反射或装箱；
    /// 2. 订阅/退订采用写时复制数组，发布时只遍历当前快照并传 <c>in</c>，无任何堆分配，
    ///    且允许回调内继续订阅/退订而不影响本次分发；
    /// 3. 事件推荐使用只读结构体（<c>readonly struct</c>）。
    /// </para>
    /// </summary>
    public static class EventManager
    {
        /// <summary>订阅事件；同一回调重复订阅会被忽略。</summary>
        public static void Subscribe<T>(EventHandler<T> handler) where T : struct
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            EventChannel<T>.Subscribe(handler);
        }

        /// <summary>退订事件；未订阅时安全忽略。</summary>
        public static void Unsubscribe<T>(EventHandler<T> handler) where T : struct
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

    /// <summary>单事件类型的监听表：写时复制快照 + 顺序分发。</summary>
    internal static class EventChannel<T> where T : struct
    {
        private static EventHandler<T>[] _handlers = Array.Empty<EventHandler<T>>();
        private static int _count;

        static EventChannel()
        {
            EventChannelRegistry.Register(Reset);
        }

        public static int Count => _count;

        public static void Subscribe(EventHandler<T> handler)
        {
            for (int i = 0; i < _count; i++)
                if (Equals(_handlers[i], handler)) return;

            int nextCount = _count + 1;
            EventHandler<T>[] next = new EventHandler<T>[nextCount];
            if (_count > 0) Array.Copy(_handlers, next, _count);
            next[_count] = handler;
            _handlers = next;
            _count = nextCount;
        }

        public static void Unsubscribe(EventHandler<T> handler)
        {
            int index = -1;
            for (int i = 0; i < _count; i++)
            {
                if (Equals(_handlers[i], handler)) { index = i; break; }
            }
            if (index < 0) return;

            int nextCount = _count - 1;
            if (nextCount == 0)
            {
                _handlers = Array.Empty<EventHandler<T>>();
                _count = 0;
                return;
            }

            EventHandler<T>[] next = new EventHandler<T>[nextCount];
            if (index > 0) Array.Copy(_handlers, 0, next, 0, index);
            if (index < nextCount) Array.Copy(_handlers, index + 1, next, index, nextCount - index);
            _handlers = next;
            _count = nextCount;
        }

        public static void Publish(in T evt)
        {
            EventHandler<T>[] handlers = _handlers;
            int count = _count;
            if (count == 0) return;
            for (int i = 0; i < count; i++)
            {
                handlers[i](in evt);
            }
        }

        public static void Reset()
        {
            _handlers = Array.Empty<EventHandler<T>>();
            _count = 0;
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
