namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL2 着色器程序的公共虚基类：持有 GLSL program 与通用材质属性应用器，
    /// 提供 <see cref="IShaderProgram"/> 标记之外所有 WebGL 程序共用的操作。
    /// <para>
    /// 实例化 / URP 程序重写
    /// <see cref="Draw2D_GpuInstance"/> / <see cref="Draw2D_URP"/>；其余走基类默认实现。
    /// </para>
    /// </summary>
    public abstract partial class WebGLShaderProgramBase : IShaderProgram, IDisposable
    {
        internal readonly WebGl20Backend Backend;
        protected bool isDisposed;
        public readonly int _jsHandle_program;
        /// <summary>本程序唯一的 uniform 属性表：固定 uniform、材质、Block 合并于此，按 bDirty 决定是否下发。</summary>
        internal readonly ShaderProperties mUniformProperties;
        /// <summary>批次全局采样器（来自 BatchParam），Apply 时记住，供纹理绑定与回退使用。</summary>
        protected SamplerState MaterialSampler = SamplerState.Point;

        /// <summary>本程序专属的 uniform 应用器（uniform location 与纹理单元按 program 缓存）。</summary>
        internal readonly ShaderUniformApplier UniformApplier;

        /// <summary>本程序专属的 UBO 应用器（uniform block 绑定点与缓冲按 program 缓存）。</summary>
        internal readonly ShaderUniformBufferApplier UniformBufferApplier;

        /// <summary>片元着色器里 <c>UnityPerMaterial</c> 的 std140 布局（C# 反射源码得到；没有则走普通 uniform）。</summary>
        internal readonly ShaderUniformBlockLayout? MaterialBlockLayout;

        internal WebGLShaderProgramBase(string vertexSource, string fragmentSource, string label,
                                        ShaderUniformBlockLayout? materialBlockLayout = null)
        {
            Backend = ResolveWebGLBackend();
            _jsHandle_program = WebGL_ShaderFunc.CreateProgram(vertexSource, fragmentSource, label);
            mUniformProperties = new ShaderProperties();
            UniformApplier = new ShaderUniformApplier(_jsHandle_program);
            UniformBufferApplier = new ShaderUniformBufferApplier(_jsHandle_program, Backend.GetUniformBufferOffsetAlignment());
            // 布局从原始片元源码解析；没有 UnityPerMaterial 块时走普通 uniform。
            MaterialBlockLayout = materialBlockLayout ?? ShaderUniformBlockLayout.Parse(fragmentSource, "UnityPerMaterial");
        }

        /// <summary>从当前设备的后端取 WebGL2 后端；当前不是 WebGL 时直接报错（不去创建 GL 资源）。</summary>
        private static WebGl20Backend ResolveWebGLBackend()
        {
            IGraphicsBackend? backend = Game.Current?.GraphicsDevice?.Backend;
            if (backend is WebGl20Backend webgl)
            {
                return webgl;
            }
            throw new InvalidOperationException(
                $"当前渲染后端「{backend?.Name ?? "未初始化"}」不是 WebGL2，不能创建 WebGL 着色器程序。");
        }
        
        //使用这个Shader程序
        public void BindProgram()
        {
            JSBind_WEBGL20.UseProgram(_jsHandle_program);
            mUniformProperties.MarkAllDirty();
        }

        //设置批处理 通用 贴图采样器
        private void SetBatchSampler(Material material)
        {
            SamplerState sampler = material.BatchParam.Sampler;
            if (ReferenceEquals(MaterialSampler, sampler)) return;
            MaterialSampler = sampler;
            mUniformProperties.MarkAllDirty();
        }

        protected void ApplyMainTexture(Texture2D texture)
        {
            // 主图也写入同一张表；采样器去重留在 BindTexture 内部。
            mUniformProperties.SetTexture(ShaderProperties.DefaultMainTextureName, texture);
        }

        /// <summary>写主 MVP 矩阵（uProjection）：写入本程序唯一属性表，按 bDirty 决定是否调用 WebGL。</summary>
        protected void ApplyMainMVPMatrix(in Matrix4x4 value)
        {
            mUniformProperties.SetMatrix(ShaderProperties.DefaultMainMVPMatrixName, value);
        }

        /// <summary>绑定本程序，写投影矩阵 + Effect 默认属性 + Block 覆盖属性。</summary>
        public void ApplyShaderUniform(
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

        /// <summary>
        /// 与 <see cref="ApplyShaderUniform"/> 同参、供 UBO 路线使用的入口：下发逐帧矩阵与贴图等普通 uniform。
        /// <c>UnityPerMaterial</c> 的数值属性不走普通 uniform：<see cref="WebGL_ShaderProgram_2D_Urp"/>
        /// 重写本方法把材质默认值常驻进 UBO。
        /// </summary>
        public virtual void ApplyShaderUniformBuffer(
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

        /// <summary>通用 UBO 入口：把结构体按 std140 布局上传到指定 uniform block；值不变则不重传。</summary>
        public void ApplyShaderUniformBuffer<T>(string blockName, int bindingPoint, in T data) where T : struct
        {
            UniformBufferApplier.Apply(blockName, bindingPoint, in data);
        }

    }
}
