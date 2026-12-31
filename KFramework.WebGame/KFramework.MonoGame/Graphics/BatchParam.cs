namespace KFramework.MonoGame
{
    /// <summary>
    /// URP 的两种底层实现：顶层 <see cref="UrpBatch"/> API 完全一致，仅提交策略不同。
    /// </summary>
    public enum UrpMode
    {
        /// <summary>Unity SRP Batcher 式：材质常量常驻，逐物体 UBO 动态偏移 + 每物体一次 drawElements（不合并几何）。</summary>
        Unity = 0,

        /// <summary>Cocos Creator 式（默认）：合并 VB + a_dyn_batch_id 索引 UBO 定长数组，一次 draw 覆盖多个物体。</summary>
        Cocos = 1,
    }

    /// <summary>
    /// 批处理的通用参数：把各 Batch 开批时需要的排序 / 变换 / 投影 / 采样状态打包成一份可复用的快照。
    /// </summary>
    public sealed class BatchParam
    {
        /// <summary>URP 提交策略（只对 <see cref="UrpBatch"/> 生效）。</summary>
        public UrpMode UrpMode = UrpMode.Cocos;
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
            UrpMode = UrpMode.Cocos;
        }

        /// <summary>把另一份批参数复制到本实例（值复制，不共享实例）。</summary>
        public void CopyFrom(BatchParam source)
        {
            ArgumentNullException.ThrowIfNull(source);
            sortMode = source.sortMode;
            WorldToCameraMatrix = source.WorldToCameraMatrix;
            CameraToClipSpaceMatrix = source.CameraToClipSpaceMatrix;
            Sampler = source.Sampler;
            UrpMode = source.UrpMode;
        }

    }
}
