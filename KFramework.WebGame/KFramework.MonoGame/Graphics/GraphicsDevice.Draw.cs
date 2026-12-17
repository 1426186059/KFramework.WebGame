using System.Numerics;

namespace KFramework.MonoGame
{
    /// <summary>GraphicsDevice 的绘制状态与绘制调用部分。</summary>
    public sealed partial class GraphicsDevice
    {
        public void Clear(Color color)
        {
            // 预乘工作流下，gl.clearColor 直接写 RGBA（不经过像素传输的 UNPACK_PREMULTIPLY_ALPHA），
            // 必须在此把 rgb 乘 alpha。否则「RGB 白 + alpha=0」的背景色（CommonColor.Transparent）
            // 清进 MirLabel.ControlTexture 后，上屏 AlphaBlend（源因子 One）会把 RGB=1 直接加上去，
            // 形成文字后面的白色矩形。不透明色 premultiply 后不变，兼容所有既有 Clear 调用。
            if (Game.Current?.EngineInitSetting.PremultiplyAlpha == true)
            {
                color = color.PremultiplyTint();
            }

            // 只累加清屏次数：整个统计快照在帧末（EndFrame）重置，照 MonoGame 在 Present 里重置。
            // 绝不能在这里 new GraphicsMetrics() —— 一帧内可能清多次屏（离屏 RT 逐块清 + 切回画布再清），
            // 那会把本帧已累积的 sprite / draw / primitive 计数全部抹掉，度量退化成"最后一次 Clear 之后"。
            _metrics._clearCount++;

            Backend.Clear(color);
        }

        internal void SetBlendState(BlendState state)
        {
            _blendState = state;
            // 去重由后端做：设备层只记录逻辑状态，避免和后端的已应用状态各存一份。
            Backend.SetBlendState(state);
        }

        /// <summary>
        /// 把当前 <see cref="RasterizerState"/> 下发给后端（照 MonoGame 的 RasterizerState.Apply）。
        /// <see cref="CullMode.Off"/> 关闭剔除；Front / Back 剔除对应朝向的面。
        /// 每次 <see cref="SpriteBatch.Begin"/> / <see cref="GpuInstanceBatch.Begin"/> / <see cref="UrpBatch.Begin"/>
        /// 都会重新设置，因此绘制前状态始终被强制回 2D 设定，不受外部遗留状态影响。
        /// </summary>
        private void ApplyRasterizerState()
        {
            Backend.ApplyRasterizerState(_rasterizerState);
        }

        /// <summary>
        /// 把当前 <see cref="DepthStencilState"/> 下发给后端（照 MonoGame 的 DepthStencilState.Apply）。
        /// 切换深度测试开关并下发写入掩码与比较函数；SpriteBatch 默认用
        /// <see cref="DepthStencilState.None"/>（关闭深度测试）。
        /// </summary>
        private void ApplyDepthStencilState()
        {
            Backend.ApplyDepthStencilState(_depthStencilState);
        }

        /// <summary>
        /// 记录当前期望的采样参数（不再直接下发：实际 texParameteri 在 <see cref="ApplyMaterial_MainTexture"/> 里
        /// 按「每张纹理记住自己已应用的采样器」惰性下发，避免每次换纹理重发 4 次 texParameteri）。
        /// </summary>
        internal void SetSamplerState(SamplerState state)
        {
            _samplerState = state;
        }

        /// <summary>
        /// 应用材质的主贴图（等价 Unity <c>material.mainTexture</c>）：实际 GPU 绑定下沉到当前 program 的
        /// <see cref="IShaderProgram.ApplyMainTexture"/>，本方法只维护设备侧的 TextureCollection 镜像与统计。
        /// </summary>
        internal void ApplyMaterial_MainTexture(Texture2D texture)
        {
            // 2D 精灵路径已由 Backend.Draw2D_Default 统一绑定主纹理；这里只服务 GpuInstance / URP / 3D 路径。
            Backend.BindTexture(texture);
            SamplerState effectiveSampler = texture.ImportSetting.ResolveSampler(_samplerState);
            if (!ReferenceEquals(texture._appliedSampler, effectiveSampler))
            {
                Backend.SetSamplerState(effectiveSampler);
                texture._appliedSampler = effectiveSampler;
            }

            Textures[0] = texture;
            _metrics._textureCount++;   // 照 MonoGame 的 TextureCollection：真正下发纹理绑定时计数
            SamplerStates[0] = texture.ImportSetting.Sampler ?? _samplerState;
        }

        /// <summary>
        /// 只下发渲染状态（混合 / 深度 / 剔除 / 采样），<b>不动着色器程序与 uniform</b>。
        /// <para>
        /// 供 <see cref="GpuInstanceBatch"/> / <see cref="UrpBatch"/> 在 <c>Begin</c> 里调用一次：
        /// 一个批只有一个材质，这些状态在整批内不变，所以不必每段（甚至每个物体）前重复下发
        /// —— 它们各自的着色器程序由自己的程序对象管理，不走上方的 2D 绘制入口。
        /// </para>
        /// </summary>
        internal void ApplyRenderStates(Material material)
        {
            SamplerState sampler = material.BatchParam.Sampler;

            SetBlendState(material.Blend);
            _depthStencilState = material.DepthStencil;
            ApplyDepthStencilState();
            _rasterizerState = material.Rasterizer;
            ApplyRasterizerState();
            _samplerState = sampler;
            Backend.SetSamplerState(sampler);
        }

        /// <summary>
        /// 精灵类绘制共用的默认投影矩阵（<see cref="SpriteBatch"/> / <see cref="GpuInstanceBatch"/> / <see cref="UrpBatch"/> 三家一致）；
        /// 各 Begin 也可传入自定义投影（如透视矩阵）覆盖本默认，使 2D 批绘制也能走透视渲染。
        /// <para>
        /// 离屏时是否改用 Y 向上投影，取决于后端的坐标系原点（详见 <see cref="IGraphicsBackend.NeedsOffscreenYFlip"/>）：
        /// <list type="bullet">
        ///   <item><description>WebGL —— FBO 原点在左下，"屏幕翻转"与"FBO 翻转"抵消后才对，故需要；</description></item>
        ///   <item><description>WebGPU —— 附件原点与屏幕一致（都在左上），再翻一次就会上下颠倒，故不需要。</description></item>
        /// </list>
        /// WebGL 这条等价于 MonoGame GL 后端在顶点着色器里对离屏渲染做的 <c>posFixup.y *= -1</c>。
        /// 注意：曾把 WebGL 的事实当成通用真理硬编码，导致 WebGPU 的离屏画面上下颠倒（症状：渲染目标里的文字是倒的）。
        /// </para>
        /// </summary>
        internal Matrix4x4 CreateSpriteProjection()
        {
            var viewport = Viewport;
            return RenderTargetCount > 0 && Backend.NeedsOffscreenYFlip
                ? Matrix4x4.CreateOrthographicOffCenter(0f, viewport.Width, 0f, viewport.Height, 0f, 1f)
                : Matrix4x4.CreateOrthographicScreen(viewport.Width, viewport.Height);
        }

        internal void Draw2D_Default(
            VertexPositionColorTexture[] vertices,
            int start,
            int end,
            Material material,
            Matrix4x4 transform,
            ShaderPropertyBlock? block,
            Texture2D texture)
        {
            int vRun = end - start;
            if (vRun <= 0) return;
            Backend.Draw2D_Default(material, texture, transform, vertices, start, end, block);
            _metrics._drawCount++;
            _metrics._primitiveCount += vRun / 2;
        }

        internal void Draw2D_GpuInstance(IShaderProgram program, in Matrix4x4 transform,
                               Span<GpuInstance> instances, int count, Texture2D texture)
        {
            ArgumentNullException.ThrowIfNull(program);
            if (count <= 0) return;

            ApplyMaterial_MainTexture(texture);

            Backend.Draw2D_GpuInstance(program, transform, instances, count, texture);

            _metrics._drawCount++;
            _metrics._primitiveCount += count * 2;
            _metrics._spriteCount += count;
        }



        internal int Draw2D_URP(IShaderProgram program, in Matrix4x4 transform,
                                    Span<UrpDrawData> draws, int count, Texture2D texture,
                                    in Vector4 materialColor, bool uploadMaterial)
        {
            ArgumentNullException.ThrowIfNull(program);
            if (count <= 0) return 0;

            ApplyMaterial_MainTexture(texture);

            int drawCalls = Backend.Draw2D_URP(program, transform, draws, count, texture, materialColor, uploadMaterial);

            _metrics._drawCount += drawCalls;
            _metrics._primitiveCount += drawCalls * 2;
            _metrics._spriteCount += drawCalls;
            return drawCalls;
        }

        public void Draw3D_Default(VertexPositionColorTexture[] vertices, ushort[] indices, Matrix4x4 mvp, Texture2D texture)
        {
            if (vertices == null || indices == null) return;

            // 启用深度测试（写入 + LessEqual）
            if (_depthStencilState != DepthStencilState.Default)
            {
                _depthStencilState = DepthStencilState.Default;
                ApplyDepthStencilState();
            }

            ApplyMaterial_MainTexture(texture);
            Backend.Draw3D_Default(vertices, indices, mvp, texture);

            _metrics._drawCount++;
            _metrics._primitiveCount += indices.Length / 3;
        }
    }
}
