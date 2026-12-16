namespace KFramework.MonoGame
{
    /// <summary>
    /// Canvas2D 后端的"着色器程序"公共虚基类：Canvas2D 没有可编程管线，本类把
    /// <see cref="SpriteBatch"/> 交来的 view × 投影矩阵还原成 2×3 仿射交给 TS 侧 setTransform。
    /// </summary>
    internal abstract class Canvas2DShaderProgramBase : IShaderProgram, IDisposable
    {
        protected readonly Canvas2DBackend Backend;

        protected Canvas2DShaderProgramBase(Canvas2DBackend backend)
        {
            Backend = backend ?? throw new ArgumentNullException(nameof(backend));
        }

        /// <summary>
        /// 恒为 true：Canvas2D 的变换是模块级状态，画布改尺寸会清空它，必须每帧重新 Apply。
        /// </summary>
        public virtual bool IsAnimated => true;

        public virtual void Apply(Matrix4x4 projection, Material material, ShaderPropertyBlock? block, SamplerState sampler)
        {
            int w = Math.Max(1, Backend.ViewportWidth);
            int h = Math.Max(1, Backend.ViewportHeight);

            // P⁻¹：NDC → 像素（x = (x_ndc + 1)·w/2，y = (1 − y_ndc)·h/2）
            Matrix4x4 pinv = Matrix4x4.Identity;
            pinv.M11 = w * 0.5f;
            pinv.M22 = -h * 0.5f;
            pinv.M41 = w * 0.5f;
            pinv.M42 = h * 0.5f;

            // 行向量约定：A * B = 先应用 A 再应用 B，故 projection × P⁻¹ 恰好消掉投影、剩下 view。
            Matrix4x4 view = projection * pinv;

            // Canvas2D 的矩阵是 x' = a·x + c·y + e、y' = b·x + d·y + f（列向量写法），
            // 与我们行向量约定的对应关系即下面这六个分量。
            JSBind_Canvas2D.SetProjection(view.M11, view.M12, view.M21, view.M22, view.M41, view.M42);
        }

        /// <summary>
        /// 把纹理句柄交给 TS 侧：Canvas2D 没有采样器单元，但 <c>drawBatch</c> 仍要从
        /// <c>currentTexture</c> 查到对应的离屏 canvas，否则会直接跳过整批顶点。
        /// </summary>
        public virtual void ApplyMainTexture(Texture2D texture)
        {
            Backend.BindTexture(texture);
        }

        public virtual void Dispose() { }
    }
}
