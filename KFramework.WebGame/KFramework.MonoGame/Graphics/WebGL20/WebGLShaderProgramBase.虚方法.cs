using System.Numerics;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL2 着色器程序的公共虚基类：持有 GLSL program 与通用材质属性应用器，
    /// 提供 <see cref="IShaderProgram"/> 标记之外所有 WebGL 程序共用的操作。
    /// <para>
    /// 默认程序 / 自定义程序只重写 <see cref="IsAnimated"/>；实例化 / URP 程序重写
    /// <see cref="Capacity"/> / <see cref="Draw2D_GpuInstance"/> / <see cref="Draw2D_URP"/>；其余走基类默认实现。
    /// </para>
    /// </summary>
    public abstract partial class WebGLShaderProgramBase
    {
        protected virtual void CreateVAOLayout()
        {
            // 默认Shader程序 不创建 VAO，走共享 2D VAO 顶点属性布局。
            // 但这个方法仍然保留给子类,可以创建自己的 VAO。
        }

        public virtual void Dispose()
        {
            if (isDisposed) return;
            isDisposed = true;
            JSBind_WEBGL20.DeleteProgram(_jsHandle_program);
        }

        public virtual void Draw2D_Default(VertexPositionColorTexture[] vertices, int start, int end)
        {
            throw new NotSupportedException("当前 WebGL 着色器程序不支持 2D 精灵批次绘制。");
        }

        /// <summary>GPU 实例化程序重写；其它程序不支持。uniform 统一由 <see cref="ApplyShaderUniform"/> 下发。</summary>
        public virtual void Draw2D_GpuInstance(Span<GpuInstance> instances, int count)
        {
            throw new NotSupportedException("当前 WebGL 着色器程序不支持 GPU 实例化绘制。");
        }

        /// <summary>URP 程序重写；其它程序不支持。uniform 统一由 <see cref="ApplyShaderUniform"/> 下发。</summary>
        public virtual void Draw2D_URP(Span<UrpDrawData> draws, int count,
                                       in Vector4 materialColor, bool uploadMaterial)
        {
            throw new NotSupportedException("当前 WebGL 着色器程序不支持 URP 批量绘制。");
        }

        /// <summary>3D 网格程序重写；其它程序不支持。</summary>
        public virtual void Draw3D_Default(VertexPositionColorTexture[] vertices, ushort[] indices,
                                              Matrix4x4 mvp, Texture2D texture)
        {
            throw new NotSupportedException("当前 WebGL 着色器程序不支持 3D 网格绘制。");
        }




        /// <summary>绑定本程序，写投影矩阵 + Effect 默认属性 + Block 覆盖属性。</summary>
        public virtual void ApplyShaderUniform(
            Texture2D mainTexture,
            in Matrix4x4 mvpMatrix,
            Material material,
            ShaderProperties mMaterialShaderProperties,
            ShaderProperties? overrideblock)
        {
            SetBatchSampler(material);
            mUniformProperties.MergeFrom(mMaterialShaderProperties);
            if (overrideblock != null)
            {
                mUniformProperties.MergeFrom(overrideblock);
            }
            ApplyMainTexture(mainTexture);
            ApplyMainMVPMatrix(mvpMatrix);
            UniformApplier.ApplyProperties(mUniformProperties, material);
        }

        public virtual bool IsAnimated => false;

        /// <summary>默认程序/自定义程序没有容量概念；实例化/URP 程序重写（可带 set）。</summary>
        public virtual int Capacity { get; protected set; }
    }
}
