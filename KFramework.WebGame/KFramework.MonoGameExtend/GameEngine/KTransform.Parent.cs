using System.Collections.Generic;

namespace KFramework.MonoGameExtend
{
    public partial class KTransform
    {
        // ---- 父子/兄弟节点关系（LinkedList 维护绘制顺序）----
        private readonly LinkedListNode<KTransform> mEntry;
        private readonly LinkedList<KTransform> _cacheChildList = new LinkedList<KTransform>();
        private KTransform _cacheParent;

        public T GetParent<T>() where T : KTransform
        {
            return Parent as T;
        }

        public LinkedList<KTransform> ChildList
        {
            get { return _cacheChildList; }
        }

        public KTransform Parent
        {
            get { return _cacheParent; }
            set
            {
                if (_cacheParent != value)
                {
                    KTransform oldParent = _cacheParent;
                    _cacheParent = value;

                    if (oldParent != null)
                    {
                        oldParent._cacheChildList.Remove(this.mEntry);
                    }

                    if (_cacheParent != null)
                    {
                        _cacheParent._cacheChildList.AddLast(this.mEntry);
                    }

                    SetDirty();
                    this.OnParentChanged();
                }
            }
        }

        /// <summary>子节点数量（对标 Unity Transform.childCount）。</summary>
        public int ChildCount => _cacheChildList.Count;

        /// <summary>按绘制/更新顺序（ChildList 顺序，越靠前越早绘制）取第 index 个子节点；越界返回 null。</summary>
        public KTransform GetChild(int index)
        {
            if (index < 0) return null;
            var node = _cacheChildList.First;
            while (node != null)
            {
                if (index == 0) return node.Value;
                node = node.Next;
                index--;
            }
            return null;
        }

        /// <summary>获取当前节点在父节点 ChildList 中的索引（对标 Unity Transform.GetSiblingIndex）；无父节点返回 0。</summary>
        public int GetSiblingIndex()
        {
            if (_cacheParent == null) return 0;
            int index = 0;
            var node = _cacheParent._cacheChildList.First;
            while (node != null && !ReferenceEquals(node, this.mEntry))
            {
                node = node.Next;
                index++;
            }
            return node != null ? index : -1;
        }

        /// <summary>
        /// 设置当前节点在父节点中的兄弟顺序（对标 Unity Transform.SetSiblingIndex）。
        /// ChildList 顺序即绘制/更新顺序：index 越小越先绘制（越靠下），越大越后绘制（越靠上）；越界会被夹到 [0, ChildCount-1]。
        /// </summary>
        public void SetSiblingIndex(int index)
        {
            if (_cacheParent == null) return;
            LinkedList<KTransform> list = _cacheParent._cacheChildList;
            if (!ReferenceEquals(this.mEntry.List, list)) return;
            int count = list.Count;
            if (count <= 1) return;
            if (index < 0) index = 0;
            if (index >= count) index = count - 1;

            list.Remove(this.mEntry);
            if (index >= list.Count)
            {
                list.AddLast(this.mEntry);
            }
            else
            {
                var target = list.First;
                for (int i = 0; i < index && target != null; i++) target = target.Next;
                if (target != null) list.AddBefore(target, this.mEntry);
                else list.AddLast(this.mEntry);
            }
        }

        /// <summary>移到同级最底层（最先绘制/更新），对标 Unity Transform.SetAsFirstSibling。</summary>
        public void SetAsFirstSibling()
        {
            if (_cacheParent == null) return;
            LinkedList<KTransform> list = _cacheParent._cacheChildList;
            if (!ReferenceEquals(this.mEntry.List, list)) return;
            list.Remove(this.mEntry);
            list.AddFirst(this.mEntry);
        }

        /// <summary>移到同级最顶层（最后绘制/更新），对标 Unity Transform.SetAsLastSibling。</summary>
        public void SetAsLastSibling()
        {
            if (_cacheParent == null) return;
            LinkedList<KTransform> list = _cacheParent._cacheChildList;
            if (!ReferenceEquals(this.mEntry.List, list)) return;
            list.Remove(this.mEntry);
            list.AddLast(this.mEntry);
        }
    }
}
