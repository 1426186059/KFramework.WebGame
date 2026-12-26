using KFramework.MonoGame;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace KFramework.MonoGameExtend
{
    public class KSceneBase:IDisposable
    {
        public readonly LinkedListNode<KSceneBase> SceneEntry;
        public readonly KTransform SceneNodeRoot = new KTransform(); 

        public KSceneBase()
        {
            SceneEntry = new LinkedListNode<KSceneBase>(this);
        }

        public virtual async Task LoadContentAsync()
        {
            await Task.CompletedTask;
        }
        
        public virtual void Update()
        {
            KTransformHelper.Do_Update_AllChildList(SceneNodeRoot);
        }
        
        public virtual void Draw()
        {
            KTransformHelper.Do_Draw_AllChildList(SceneNodeRoot);
        }

        public virtual void Dispose()
        {
            
        }
    }
}
