using KFramework.MonoGame;
using System.Collections;
using System.Collections.Generic;

namespace KFramework.MonoGameExtend
{
    /// <summary>
    /// 组件基类（对标 Unity MonoBehaviour）。
    /// 提供协程启动/停止接口，底层使用引擎的 <see cref="CoroutineManager"/>（每帧推进一格，不冻结主线程）。
    /// </summary>
    public class MonoBehaviour : KTransform
    {
        private readonly List<CoroutineEntry> _coroutines = new List<CoroutineEntry>();

        private readonly struct CoroutineEntry
        {
            public readonly Coroutine Handle;
            public readonly IEnumerator Routine;

            public CoroutineEntry(Coroutine Handle, IEnumerator Routine)
            {
                this.Handle = Handle;
                this.Routine = Routine;
            }
        }

        /// <summary>启动协程（对标 Unity <c>MonoBehaviour.StartCoroutine</c>），返回协程句柄。</summary>
        public Coroutine StartCoroutine(IEnumerator routine)
        {
            if (routine == null) return null;
            PruneFinished();
            Coroutine handle = CoroutineManager.Instance.StartCoroutine(routine);
            _coroutines.Add(new CoroutineEntry(handle, routine));
            return handle;
        }

        /// <summary>停止指定协程句柄（只作用于本组件启动的协程，对标 Unity StopCoroutine(Coroutine)）。</summary>
        public void StopCoroutine(Coroutine routine)
        {
            if (routine == null) return;
            PruneFinished();
            for (int i = 0; i < _coroutines.Count; i++)
            {
                if (!ReferenceEquals(_coroutines[i].Handle, routine)) continue;
                _coroutines.RemoveAt(i);
                CoroutineManager.Instance.StopCoroutine(routine);
                return;
            }
        }

        /// <summary>按迭代器实例停止本组件启动的协程（对标 Unity StopCoroutine(IEnumerator)）。</summary>
        public void StopCoroutine(IEnumerator routine)
        {
            if (routine == null) return;
            PruneFinished();
            for (int i = _coroutines.Count - 1; i >= 0; i--)
            {
                if (!ReferenceEquals(_coroutines[i].Routine, routine)) continue;
                Coroutine handle = _coroutines[i].Handle;
                _coroutines.RemoveAt(i);
                CoroutineManager.Instance.StopCoroutine(handle);
            }
        }

        /// <summary>停止本组件启动的全部协程（对标 Unity StopAllCoroutines）。</summary>
        public void StopAllCoroutines()
        {
            for (int i = 0; i < _coroutines.Count; i++)
                CoroutineManager.Instance.StopCoroutine(_coroutines[i].Handle);
            _coroutines.Clear();
        }

        private void PruneFinished()
        {
            for (int i = _coroutines.Count - 1; i >= 0; i--)
            {
                if (_coroutines[i].Handle == null || _coroutines[i].Handle.IsDone)
                    _coroutines.RemoveAt(i);
            }
        }

        public override void Dispose()
        {
            StopAllCoroutines();
            base.Dispose();
        }
    }
}
