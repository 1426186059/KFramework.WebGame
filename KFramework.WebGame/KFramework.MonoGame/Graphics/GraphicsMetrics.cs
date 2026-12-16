// KFramework.MonoGame - 照 MonoGame 的 Microsoft.Xna.Framework.Graphics.GraphicsMetrics
namespace KFramework.MonoGame
{
    /// <summary>
    /// 渲染统计快照，照 MonoGame 的 Microsoft.Xna.Framework.Graphics.GraphicsMetrics。
    /// 通过 <see cref="GraphicsDevice.Metrics"/> 读取，用于运行时调试与性能分析。
    /// 每帧由 GraphicsDevice.EndFrame 重置一次（照 MonoGame 在 Present 里重置），跨所有 SpriteBatch 批次累计。
    /// </summary>
    public struct GraphicsMetrics
    {
        internal long _clearCount;
        internal long _drawCount;
        internal long _pixelShaderCount;
        internal long _primitiveCount;
        internal long _spriteCount;
        internal long _targetCount;
        internal long _textureCount;
        internal long _vertexShaderCount;
        internal long _gcCount;
        internal long _gcAllocated;

        /// <summary>本帧发生的 GC 回收次数（Gen0 + Gen1 + Gen2 之和）。</summary>
        public long GCCount => _gcCount;

        /// <summary>本帧新增分配字节数（GC.GetTotalAllocatedBytes 的帧间差值），即 GC 压力大小。</summary>
        public long GCAllocated => _gcAllocated;

        /// <summary>Clear 被调用的次数。</summary>
        public long ClearCount => _clearCount;

        /// <summary>Draw 被调用的次数（真正的 draw call 数）。</summary>
        public long DrawCount => _drawCount;

        /// <summary>像素着色器在 GPU 上被切换的次数。</summary>
        public long PixelShaderCount => _pixelShaderCount;

        /// <summary>顶点着色器在 GPU 上被切换的次数。</summary>
        public long VertexShaderCount => _vertexShaderCount;

        /// <summary>渲染的图元数。</summary>
        public long PrimitiveCount => _primitiveCount;

        /// <summary>经 SpriteBatch 渲染的精灵/文字字符数。</summary>
        public long SpriteCount => _spriteCount;

        /// <summary>渲染目标在 GPU 上被切换的次数。</summary>
        public long TargetCount => _targetCount;

        /// <summary>纹理在 GPU 上被切换的次数。</summary>
        public long TextureCount => _textureCount;


        /// <summary>
        /// 全部计数的多行汇总，供调试浮层直接显示（MonoGame 原版没有此方法，这里为便于展示而加）。
        /// 行之间用 <c>'\n'</c>：SpriteFont / KFont / BitmapFont 的 DrawString 都原生支持换行。
        /// </summary>
        /// <summary>把字节数格式化成 B / KB / MB，便于浮层直接显示。</summary>
        private static string FormatBytes(long bytes)
        {
            if (bytes >= 1024L * 1024L)
            {
                return $"{bytes / (1024.0 * 1024.0):F2} MB";
            }

            if (bytes >= 1024L)
            {
                return $"{bytes / 1024.0:F1} KB";
            }

            return $"{bytes} B";
        }

        public override string ToString()
        {
            return $"Clear: {_clearCount}   Draw: {_drawCount}   Prim: {_primitiveCount}   Sprite: {_spriteCount}\n"
                 + $"Texture: {_textureCount}   RenderTarget: {_targetCount}   VS: {_vertexShaderCount}   PS: {_pixelShaderCount}\n"
                 + $"GC: {_gcCount}   Alloc: {FormatBytes(_gcAllocated)}";
        }
    }
}
