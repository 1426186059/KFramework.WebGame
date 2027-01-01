namespace KFramework.MonoGame
{
    /// <summary>
    /// 批处理的通用参数：把各 Batch 开批时需要的排序 / 变换 / 投影 / 采样状态打包成一份可复用的快照。
    /// </summary>
    public sealed class BatchParam
    {
        public SpriteSortMode sortMode = SpriteSortMode.Deferred;

        //世界到相机空间矩阵，null = 单位矩阵。</summary>
        public Matrix4x4? WorldToCameraMatrix;

        //相机到裁剪平面空间矩阵, 自定义投影矩阵（如透视），null = 使用设备默认正交屏幕投影。</summary>
        public Matrix4x4? CameraToClipSpaceMatrix;

        //通用纹理采样状态（对应 Unity Texture2D 的 FilterMode / WrapMode / SamplerState）。
        //如果Texture2D纹理本身有 采样状态，会代替本字段。
        public SamplerState Sampler = SamplerState.Point;

        public static readonly BatchParam Default = new BatchParam();

        public BatchParam()
        {
            Reset();
        }
            

        /// <summary>恢复默认批参数（Reset 材质时复用同一个实例，不重新分配）。</summary>
        public void Reset()
        {
            sortMode = SpriteSortMode.Deferred;
            WorldToCameraMatrix = null;
            CameraToClipSpaceMatrix = null;
            Sampler = SamplerState.Point;
        }

        /// <summary>把另一份批参数复制到本实例（值复制，不共享实例）。</summary>
        public void CopyFrom(BatchParam source)
        {
            ArgumentNullException.ThrowIfNull(source);
            sortMode = source.sortMode;
            WorldToCameraMatrix = source.WorldToCameraMatrix;
            CameraToClipSpaceMatrix = source.CameraToClipSpaceMatrix;
            Sampler = source.Sampler;
        }

    }
}
