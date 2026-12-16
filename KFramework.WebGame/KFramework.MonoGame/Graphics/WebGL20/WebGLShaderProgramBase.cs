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
    public abstract partial class WebGLShaderProgramBase : IShaderProgram, IDisposable
    {
        protected bool isDisposed;
        protected readonly int _jsHandle_program;
        internal readonly WebGl20Backend.ShaderUniformApplier Properties;

        /// <summary>批次全局采样器（来自 BatchParam），Apply 时记住，供 ApplyMainTexture 回退。</summary>
        protected SamplerState MaterialSampler = SamplerState.Point;

        protected WebGLShaderProgramBase(string vertexSource, string fragmentSource, string label)
        {
            _jsHandle_program = WebGL_ShaderFunc.CreateProgram(vertexSource, fragmentSource, label);
            Properties = new WebGl20Backend.ShaderUniformApplier(_jsHandle_program);
        }

        public virtual bool IsAnimated => false;

        /// <summary>绑定本程序，写投影矩阵 + Effect 默认属性 + Block 覆盖属性。</summary>
        public virtual void Apply(Matrix4x4 projection, Material material, ShaderPropertyBlock? block, SamplerState sampler)
        {
            MaterialSampler = sampler;
            JSBind_WEBGL20.UseProgram(_jsHandle_program);
            Properties.SetMatrix("uProjection", projection);
            Properties.ApplyProperties(material.Effect!, sampler);
            if (block is not null)
            {
                Properties.ApplyProperties(block, sampler);
            }
        }

        /// <summary>应用主贴图（_MainTex），走通用属性应用器。</summary>
        public virtual void ApplyMainTexture(Texture2D texture)
        {
            Properties.ApplyMainTexture(texture, MaterialSampler);
        }

        /// <summary>默认程序/自定义程序没有容量概念；实例化/URP 程序重写（可带 set）。</summary>
        public virtual int Capacity { get; protected set; }


        internal virtual void Draw2D_Default(VertexPositionColorTexture[] vertices, int start, int end)
        {
            throw new NotSupportedException("当前 WebGL 着色器程序不支持 2D 精灵批次绘制。");
        }

        /// <summary>GPU 实例化程序重写；其它程序不支持。</summary>
        public virtual void Draw2D_GpuInstance(in Matrix4x4 transform, Span<GpuInstance> instances, int count, Texture2D texture)
        {
            throw new NotSupportedException("当前 WebGL 着色器程序不支持 GPU 实例化绘制。");
        }

        /// <summary>URP 程序重写；其它程序不支持。</summary>
        public virtual int Draw2D_URP(in Matrix4x4 projection, Span<UrpDrawData> draws, int count,
                                       Texture2D texture, in Vector4 materialColor, bool uploadMaterial)
        {
            throw new NotSupportedException("当前 WebGL 着色器程序不支持 URP 批量绘制。");
        }

        /// <summary>3D 网格程序重写；其它程序不支持。</summary>
        internal virtual void Draw3D_Default(VertexPositionColorTexture[] vertices, ushort[] indices,
                                              Matrix4x4 mvp, Texture2D texture)
        {
            throw new NotSupportedException("当前 WebGL 着色器程序不支持 3D 网格绘制。");
        }
    }
}
