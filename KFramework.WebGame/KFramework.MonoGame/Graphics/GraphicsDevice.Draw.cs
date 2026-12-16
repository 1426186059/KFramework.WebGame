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

            // 【必须与后端的新通道同步失效材质去重缓存】
            // 开新通道（Backend.Clear → BeginPass）时后端会重置 uniform 槽位编号，并把 0 号槽
            // 回填成单位矩阵、让"当前槽"重新指向它。而上方 ApplyMaterial 是按「材质内容 + 变换」
            // 去重的：缓存里留着上一帧的值，就会判定"配置和上次一样"而直接跳过 effect.Apply ——
            // 本批次的 draw 于是仍旧绑在 0 号槽上，也就是【用单位矩阵代替正交投影】。
            // 精灵坐标被当成 NDC 原样送出，几乎全部落在 [-1,1] 之外被裁掉：
            // 离屏 RT 变成一块纯背景色的死矩形，画布上也只残留下零星内容。
            // 这里同步清掉去重标记，保证每个新通道都真正下发一次状态与变换矩阵。
            //
            // 【这不是 MonoGame 的做法，MonoGame 里没有也不需要这一步】
            // MonoGame 的 SpriteBatch 在提交前（End → Setup()，仅 Immediate 模式在 Begin）【全量下发】
            // 混合 / 深度 / 剔除 / 采样与 _spritePass，且原生 GL / DX 调用便宜，所以不存在
            // "缓存以为没变、实际状态已经变了"的裂缝，它的 Clear 里自然没有东西要失效。
            // 本引擎为省 Web/WASM 的跨 JS 调用引入了 ApplyMaterial 去重，又让后端用"槽位"管理 uniform，
            // 两者叠加才产生这条裂缝 —— 这句是本引擎特有的必要配套。
            // 将来若砍掉去重缓存（回到每批全量下发），这句与 ApplyMaterial 里那组 _appliedXxx 可一起删除。
            InvalidateMaterialCache();

            Backend.Clear(color);
        }
        /// <summary>
        /// 让下一次 <see cref="ApplyMaterial"/> 必定完整下发（只失效去重标记，不改真状态）。
        /// 用于"后端侧的状态已被重置、而本类的去重缓存还以为没变"的场合（见 <see cref="Clear"/>）。
        /// </summary>
        private void InvalidateMaterialCache()
        {
            _appliedBlend = null!;
            _appliedSampler = null!;
            _appliedDepth = null!;
            _appliedRasterizer = null!;
            _appliedEffect = null!;
            _appliedEffectPropertiesVersion = -1;
            _appliedTransform = Matrix4x4.Identity;
            _appliedMaterial = null!;
            _appliedPropertyBlock = null;
            _appliedBlockVersion = -1;
        }

        internal void SetBlendState(BlendState state)
        {
            if (ReferenceEquals(_blendState, state)) return;
            _blendState = state;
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
            if (_appliedEffect is not null)
            {
                // 2D 精灵路径：实际 GPU 绑定由当前 program 统一处理（逐贴图采样器优先）。
                Backend.ApplyMainTexture(_appliedEffect, texture);
            }
            else
            {
                // 3D / 实例化 / URP 路径绕过了 ApplyMaterial（_appliedEffect 为空），直接走后端绑定。
                Backend.BindTexture(texture);
                SamplerState effectiveSampler = texture.ImportSetting.ResolveSampler(_samplerState);
                if (!ReferenceEquals(texture._appliedSampler, effectiveSampler))
                {
                    Backend.SetSamplerState(effectiveSampler);
                    texture._appliedSampler = effectiveSampler;
                }
            }

            Textures[0] = texture;
            _metrics._textureCount++;   // 照 MonoGame 的 TextureCollection：真正下发纹理绑定时计数
            SamplerStates[0] = texture.ImportSetting.Sampler ?? _samplerState;
        }

        /// <summary>
        /// 按「材质内容 + 变换」下发渲染状态。与上次完全一致则整体跳过（省去 blend / depth / rasterizer /
        /// 着色器切换与矩阵上传这一串跨 JS 调用）。材质正是 Unity 的 Material：打包效果 + 采样/混合/深度/剔除状态。
        /// <para>
        /// <b>调用时机</b>：一个批（Begin/End）只有一个材质，所以 <see cref="SpriteBatch"/> 在
        /// <b>提交前（<c>FlushBatch</c>）</b>调它一次即可，批内每段不再重复调用 —— 不在 <c>Begin</c> 里调：
        /// 空批就不必白设状态，且批中途若发生 <c>Clear</c>（会让本类的去重缓存失效、后端重置 uniform 槽位），
        /// 提交那一刻仍能把状态拉回确定值。
        /// 只有「带属性块」的段才需要再调一次（块值必须逐段生效，块结束后还要再用
        /// <paramref name="properties"/> = null 调一次把材质默认值发回去）。
        /// <see cref="GpuInstanceBatch"/> / <see cref="UrpBatch"/> 走的是 <see cref="ApplyRenderStates"/>，
        /// 它们各自的着色器程序不由本方法管理。
        /// </para>
        /// </summary>
        internal void ApplyMaterial(
            Material material, 
            Matrix4x4 transform, 
            ShaderPropertyBlock? properties,
            SamplerState sampler)
        {
            // SpriteBatch.Begin 已把空效果落到设备默认效果，这里直接取。
            ShaderEffect effect = material.Effect!;
            IShaderProgram program = effect.Program;

            // 动画效果每帧都要重灌 uTime / 自定义参数，不做材质去重短路。
            bool animated = effect.IsAnimated;
            // 效果自带属性（PropertiesVersion 变了）、每次绘制的属性覆盖块（换实例或改值）都必须重发，
            // 故把它们一起并进去重键。
            bool sameProperties = ReferenceEquals(_appliedMaterial, material)
                                  && _appliedEffectPropertiesVersion == effect.PropertiesVersion
                                  && ReferenceEquals(_appliedPropertyBlock, properties)
                                  && _appliedBlockVersion == (properties?.PropertiesVersion ?? -1);
            if (!animated
                && sameProperties
                && ReferenceEquals(_appliedBlend, material.Blend)
                && ReferenceEquals(_appliedSampler, sampler)
                && ReferenceEquals(_appliedDepth, material.DepthStencil)
                && ReferenceEquals(_appliedRasterizer, material.Rasterizer)
                && ReferenceEquals(_appliedEffect, program)
                && _appliedTransform.Equals(transform))
            {
                return;
            }

            // 着色器程序真的换了才算一次切换（照 MonoGame 用 dirty 标志：只在真正下发时计数）。
            // 本引擎顶点 / 片元是同一个 program 对象（WebGL 单一 program、WebGPU 单一 pipeline），故两个计数一起加。
            if (!ReferenceEquals(_appliedEffect, program))
            {
                _metrics._vertexShaderCount++;
                _metrics._pixelShaderCount++;
            }

            _appliedBlend = material.Blend;
            _appliedSampler = sampler;
            _appliedDepth = material.DepthStencil;
            _appliedRasterizer = material.Rasterizer;
            _appliedEffect = program;
            _appliedEffectPropertiesVersion = effect.PropertiesVersion;
            _appliedTransform = transform;
            _appliedMaterial = material;
            _appliedPropertyBlock = properties;
            _appliedBlockVersion = properties?.PropertiesVersion ?? -1;

            ApplyRenderStates(material, sampler);
            Backend.ApplyProgram(program, transform, material, properties, sampler);
        }

        /// <summary>
        /// 只下发渲染状态（混合 / 深度 / 剔除 / 采样），<b>不动着色器程序与 uniform</b>。
        /// <para>
        /// 供 <see cref="GpuInstanceBatch"/> / <see cref="UrpBatch"/> 在 <c>Begin</c> 里调用一次：
        /// 一个批只有一个材质，这些状态在整批内不变，所以不必每段（甚至每个物体）前重复下发
        /// —— 它们各自的着色器程序由自己的程序对象管理，不走 <see cref="ApplyMaterial"/>。
        /// </para>
        /// </summary>
        internal void ApplyRenderStates(Material material, SamplerState sampler)
        {
            SetBlendState(material.Blend);      // 内部按引用去重：状态没变就不发跨 JS 调用
            _depthStencilState = material.DepthStencil;
            ApplyDepthStencilState();
            _rasterizerState = material.Rasterizer;
            ApplyRasterizerState();
            _samplerState = sampler;
            Backend.SetSamplerState(sampler);

            // 记下"设备上此刻的渲染状态来自哪个材质"：这几项本就是 ApplyMaterial 去重键的一部分，
            // 与实际下发值保持一致，后续 ApplyMaterial 才不会误判成"状态没变"而跳过。
            _appliedBlend = material.Blend;
            _appliedSampler = sampler;
            _appliedDepth = material.DepthStencil;
            _appliedRasterizer = material.Rasterizer;

            // 但这条路的"程序 / uniform / 投影"不由本方法下发（实例化 / URP 的程序各自管理自己的程序与 VAO），
            // 所以材质身份作废：下一次 ApplyMaterial 必须完整下发（含 UseProgram），
            // 否则会延续上一个程序绘制 —— 与 DrawGpuInstances / DrawUrpSegment 末尾那处作废同一个道理。
            _appliedMaterial = null!;
        }

        /// <summary>
        /// 把若干顶点上传并发起一次索引绘制（照 MonoGame 的 DrawUserIndexedPrimitives）。
        /// 顶点缓冲 / 索引缓冲的绑定与上传由后端负责。
        /// 每调用一次累加一次 DrawCount；PrimitiveCount 同步累加（每个四边形 = 2 三角形）。
        /// SpriteCount 由 <see cref="SpriteBatch"/> 提交时整批累加一次，这里不再加。
        /// </summary>
        internal void Draw2D_Default(VertexPositionColorTexture[] vertices, int start, int end)
        {
            int vRun = end - start;
            if (vRun <= 0) return;
            Backend.Draw2D_Default(vertices, start, end);
            _metrics._drawCount++;
            _metrics._primitiveCount += vRun / 2;
        }

        /// <summary>
        /// 硬件深度缓冲下的 3D 网格绘制：上传顶点（position + 逐顶点 color + uv）与索引，
        /// 按 <paramref name="mvp"/> 投影并启用深度测试，由 GPU 做遮挡（不再用画家算法做排序）。
        /// <para>
        /// 调用前无需设置深度状态：本方法会把 <see cref="DepthStencilState"/> 设为
        /// <see cref="DepthStencilState.Default"/>（启用深度写入 + LessEqual）。
        /// 绘制后请由调用方把 <see cref="DepthStencilState"/> 复位为 <see cref="DepthStencilState.None"/>
        /// （2D 精灵默认关闭深度）。
        /// </para>
        /// <para>与 2D 精灵批次完全隔离：绘制绕过了 ApplyMaterial 的去重缓存，故会一并作废缓存。</para>
        /// </summary>
        public void DrawPrimitives3D(VertexPositionColorTexture[] vertices, ushort[] indices, Matrix4x4 mvp, Texture2D texture)
        {
            if (vertices == null || indices == null) return;

            // 启用深度测试（写入 + LessEqual）
            if (_depthStencilState != DepthStencilState.Default)
            {
                _depthStencilState = DepthStencilState.Default;
                ApplyDepthStencilState();
            }

            ApplyMaterial_MainTexture(texture);
            Backend.DrawPrimitives3D(vertices, indices, mvp, texture);

            _metrics._drawCount++;
            _metrics._primitiveCount += indices.Length / 3;

            // 3D 路径绕过了 ApplyMaterial 的「材质级去重」缓存，必须作废，否则紧接着的 SpriteBatch
            // 会因为"材质/变换都没变"被短路而不重新 UseProgram，导致后续 2D 内容错用 3D 程序绘制。
            _appliedEffect = null!;
            _appliedEffectPropertiesVersion = -1;
            _appliedMaterial = null!;
        }

        /// <summary>
        /// 实例化绘制（GPU 实例化路径）：绑定本段纹理 → 后端发起一次实例化绘制 → 计入渲染统计。
        /// 渲染状态（混合 / 深度 / 剔除 / 采样）已在 <see cref="GpuInstanceBatch.Begin"/> 里下发过一次
        /// （见 <see cref="ApplyRenderStates"/>），这里只处理批内唯一会变的东西 —— 纹理。
        /// <para>
        /// 与 <see cref="DrawUserIndexedPrimitives"/> 的区别：这里一份数据（<see cref="GpuInstance"/>）对应一个实例，
        /// 每个实例都算 1 个精灵、2 个三角形、而整批只算 1 次 DrawCall。
        /// </para>
        /// </summary>
        internal void DrawGpuInstances(IShaderProgram program, in Matrix4x4 transform,
                                       Span<GpuInstance> instances, int count, Texture2D texture)
        {
            ArgumentNullException.ThrowIfNull(program);
            if (count <= 0) return;

            ApplyMaterial_MainTexture(texture);

            Backend.DrawGpuInstances(program, transform, instances, count, texture);

            // 实例化程序会自己 UseProgram / 绑定自己的 VAO，绕过了 ApplyMaterial 维护的「材质级去重」缓存。
            // 这里必须把缓存作废，否则紧接着的 SpriteBatch 批次会因为"材质/变换都没变"被去重短路，
            // 从而不重新 UseProgram —— 于是后续精灵继续用着实例化程序绘制，表现是"实例化之后的文字/精灵全都不显示"。
            _appliedEffect = null!;
            _appliedEffectPropertiesVersion = -1;
            _appliedMaterial = null!;

            _metrics._drawCount++;
            _metrics._primitiveCount += count * 2;
            _metrics._spriteCount += count;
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

        /// <summary>
        /// SRP-Batcher 式的一段绘制（见 <see cref="UrpBatch"/>）：绑定本段纹理 →
        /// 后端"整段上传逐物体常量 + 逐个 drawElements（每次只重绑一次 UBO 范围）" → 计入渲染统计。
        /// 渲染状态已在 <see cref="UrpBatch.Begin"/> 里下发过一次（见 <see cref="ApplyRenderStates"/>）。
        /// <para>
        /// 统计口径与其它路径一致：每个物体算 1 个精灵、2 个三角形，而 <b>DrawCall 就是物体数</b>
        /// —— SRP Batcher 本来就不减少 DrawCall，它省的是每次 draw 前的状态与数据上传。
        /// </para>
        /// </summary>
        internal int DrawUrpSegment(IShaderProgram program, in Matrix4x4 transform,
                                    Span<UrpDrawData> draws, int count, Texture2D texture,
                                    in Vector4 materialColor, bool uploadMaterial)
        {
            ArgumentNullException.ThrowIfNull(program);
            if (count <= 0) return 0;

            ApplyMaterial_MainTexture(texture);

            int drawCalls = Backend.DrawUrpSegment(program, transform, draws, count, texture, materialColor, uploadMaterial);

            // 与实例化路径同理：URP 程序自己 UseProgram / 绑自己的 VAO / 改 UBO 绑定，
            // 绕过了 ApplyMaterial 的「材质级去重」缓存 —— 必须作废，否则紧接着的 SpriteBatch 批次
            // 会因为"材质/变换都没变"被短路，不重新 UseProgram，画面会整个错掉。
            _appliedEffect = null!;
            _appliedEffectPropertiesVersion = -1;
            _appliedMaterial = null!;

            _metrics._drawCount += drawCalls;
            _metrics._primitiveCount += drawCalls * 2;
            _metrics._spriteCount += drawCalls;
            return drawCalls;
        }
    }
}
