using System;
using System.Collections.Generic;

namespace KFramework.MonoGameExtend
{
    public class KUIRoot : SingleTonMonoBehaviour<KUIRoot>
    {
        private readonly Dictionary<int, KCanvas> mLayerCanvasDic = new Dictionary<int, KCanvas>();

        public KUIRoot()
        {
            KCanvasLayer[] layerArray = Enum.GetValues<KCanvasLayer>();
            for(int i = 0; i < layerArray.Length; i++)
            {
                var mCanvas = new KCanvas();
                mCanvas.Parent = this;
                mLayerCanvasDic.Add((int)layerArray[i], mCanvas);
            }
            SortCanvas();
        }

        public KCanvas GetCanvas(KCanvasLayer nLayer)
        {
            return GetCanvas((int)nLayer);
        }

        public KCanvas GetCanvas(int nLayer)
        {
            KCanvas mCanvas = null;
            if (!mLayerCanvasDic.TryGetValue(nLayer, out mCanvas))
            {
                mCanvas = new KCanvas();
                mCanvas.Parent = this;
                mLayerCanvasDic.Add(nLayer, mCanvas);
                SortCanvas();
            }

            return mCanvas;
        }

        /// <summary>按层值升序重排各层 Canvas 的兄弟顺序：层值越小越先绘制（越靠下），越大越后绘制（越靠上）。</summary>
        private void SortCanvas()
        {
            List<int> mLayerList = new List<int>(mLayerCanvasDic.Keys);
            mLayerList.Sort();

            for (int i = 0; i < mLayerList.Count; i++)
            {
                mLayerCanvasDic[mLayerList[i]].SetSiblingIndex(i);
            }
        }
    }
}
