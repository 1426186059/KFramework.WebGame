using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGPU 后端 —— 着色器程序、管线 / 采样器 / 绑定组缓存与 uniform 槽位。
    /// </summary>
    internal sealed partial class WebGpuBackend
    {
        /// <summary>
        /// WebGPU 后端的实例化尚未接入（需要另一套「带实例属性」的 WGSL 与管线，stepMode=instance 的第二根顶点缓冲），
        /// 故这里如实返回 false / null：<see cref="GpuInstanceBatch.IsSupported"/> 会为 false，绘制时给出明确提示而不是静默画错。
        /// </summary>
        public bool SupportsGpuInstancing()
        {
            return false;
        }

        public IShaderProgram? CreateGpuInstanceProgram(string? fragmentSource)
        {
            return null;
        }

        /// <summary>
        /// WebGPU 侧的 SRP-Batcher 式绘制尚未接入（需要另一套「带 dynamic offset 的 uniform buffer」的 WGSL 与管线绑定），
        /// 故如实返回 false / null：<see cref="UrpBatch.IsSupported"/> 会为 false，绘制时给出明确提示而不是静默画错。
        /// </summary>
        public bool SupportsUrpBatching()
        {
            return false;
        }

        public IShaderProgram? CreateUrpProgram(string? fragmentSource)
        {
            return null;
        }

        private readonly Dictionary<WebGPUPipelineKey, int> _pipelines = new();
        private readonly Dictionary<SamplerState, int> _samplers = new();
        private readonly Dictionary<(int Pipeline, int Texture, int Sampler, int MaskTexture, int MaskSampler, int Slot), int> _bindGroups = new();
        // shader module 句柄 → C# 侧 WGSL 反射结果（建管线时生成绑定组布局）。
        private readonly Dictionary<int, WebGPU_WgslReflection.Reflection> _shaderReflections = new();

        internal void RegisterShaderReflection(int _jsHandle_shaderModule, WebGPU_WgslReflection.Reflection reflection)
        {
            _shaderReflections[_jsHandle_shaderModule] = reflection;
        }

        internal void UnregisterShaderReflection(int _jsHandle_shaderModule)
        {
            _shaderReflections.Remove(_jsHandle_shaderModule);
        }

        // 默认 2D / 3D 程序在首次使用时创建：后端初始化时 GraphicsDevice 还没建好，
        // 程序构造要从 Game.Current.GraphicsDevice.Backend 取当前 WebGPU 后端。
        private WebGPU_ShaderProgram_2D_Default? _default2D;

        /// <summary>默认 2D 精灵程序：持有 WGSL 着色器模块，精灵批次回放也由它完成（照 WebGL 侧的分工）。</summary>
        internal WebGPU_ShaderProgram_2D_Default Default2D => _default2D ??= CreateDefault2D();

        private WebGPU_ShaderProgram_2D_Default CreateDefault2D()
        {
            var program = new WebGPU_ShaderProgram_2D_Default();
            _ownedPrograms.Add(program);
            _defaultEffect = new ShaderEffect(program);
            return program;
        }

        /// <summary>默认材质 Effect（包着默认 2D 程序；首次取用时随 <see cref="Default2D"/> 一并创建）。</summary>
        private ShaderEffect DefaultEffect
        {
            get { _ = Default2D; return _defaultEffect!; }
        }

        /// <summary>最近一次 ApplyProgram 下发的程序：SpriteBatch 回放精灵时用它选管线与绑定组（照 WebGL 当前 program 语义）。</summary>
        private WebGPUShaderProgramBase? _current2D;

        /// <summary>后端创建的全部 WGSL 程序（默认 / 3D / 自定义），随设备释放统一销毁各自模块。</summary>
        private readonly List<WebGPUShaderProgramBase> _ownedPrograms = new();

        // ================================================================
        // 共享 GPU 缓冲（几何常量 / 资源句柄 / uniform 槽位）
        // ================================================================

        internal const int VerticesPerSprite = 4;
        internal const int IndicesPerSprite = 6;

        /// <summary>uniform 槽位步长：WebGPU 的 minUniformBufferOffsetAlignment = 256。</summary>
        internal const int UniformSlotStride = 256;

        // 槽位只在"清屏开帧"时重置，故一帧内切换 PreserveContents 目标（走 load，不重置）会持续消耗槽位。
        // 传奇那种一帧内多次在画布与离屏之间来回切的用法需要足够余量，256 个（64KB）留足空间。
        private const int UniformSlotCount = 256;

        internal static readonly int VertexSizeInBytes = VertexPositionColorTexture.SizeInBytes; // 28

        /// <summary>单帧顶点容量（按精灵数）。uint16 索引上限决定了不能超过 16384 个精灵。</summary>
        internal static readonly int MaxSpritesPerFrame = GraphicsDevice.MaxBatchSize * 4;

        // 共享 GPU 缓冲由后端统一持有：顶点缓冲由默认 2D / 自定义 2D / 3D 共享（bump 分区，避免自定义程序增多时重复分配）；
        // 四边形索引缓冲由所有 2D 程序共享同一份静态索引；uniform 缓冲按槽位供所有程序的绑定组共享。
        // 3D 专属的网格索引缓冲由 WebGPU_ShaderProgram_3D 自己持有。
        internal int _jsHandle_vertexBuffer;
        internal int _jsHandle_indexBuffer;
        private int _jsHandle_uniformBuffer;

        // 帧内共享顶点缓冲的 bump 分配偏移（由 2D / 3D 程序共同推进）。
        private int _vertexBump;
        internal int VertexBump { get => _vertexBump; set => _vertexBump = value; }

        // —— 3D 网格绘制路径（与 2D 精灵批次隔离：独立 shader module + 索引缓冲 + 深度状态）——
        private WebGPU_ShaderProgram_3D? _mesh3D;

        /// <summary>3D 网格程序（自带独立 WGSL 与 shader module，首用时创建）。</summary>
        private WebGPU_ShaderProgram_3D Mesh3D => _mesh3D ??= CreateMesh3D();

        private WebGPU_ShaderProgram_3D CreateMesh3D()
        {
            var program = new WebGPU_ShaderProgram_3D();
            _ownedPrograms.Add(program);
            return program;
        }

        private int _nextUniformSlot;
        private int _uniformSlot;

        // 最近一次写入 uniform 的变换矩阵，用于复用槽位（见 AllocateTransform）。
        private Matrix4x4 _lastTransform;
        private bool _hasTransform;
        // 自定义 WGSL 走反射布局时的槽位记账：换布局或槽内写过材质覆盖后不复用旧槽。
        private ReflectedUniformLayout? _lastUniformLayout;
        private bool _uniformSlotHasOverrides;

        internal int UniformSlot => _uniformSlot;

        /// <summary>把程序登记进后端归属表，随设备统一释放（自定义 WGSL 程序构造时调用）。</summary>
        internal void OwnProgram(WebGPUShaderProgramBase program)
        {
            _ownedPrograms.Add(program);
        }

        private static WebGPUShaderProgramBase AsWebGPU(IShaderProgram program)
        {
            return program as WebGPUShaderProgramBase
                ?? throw new InvalidOperationException($"[webgpu] 期望 WebGPU 着色器程序，实际是 {program?.GetType().Name ?? "null"}。");
        }

        public void Draw2D_GpuInstance(Material material, Texture2D mainTexture, IShaderProgram program, in Matrix4x4 transform, Span<GpuInstance> instances, int count)
        {
            throw new NotSupportedException("WebGPU 后端尚未接入 GPU 实例化绘制。");
        }

        public int GetUrpDrawDataStride()
        {
            return UrpDrawData.SizeInBytes;
        }

        public void Draw2D_URP(Material material, Texture2D mainTexture, IShaderProgram program, in Matrix4x4 transform,
                               AlignmentBufferList<UrpDrawData> draws, ShaderProperties[] materialProperties, int count)
        {
            throw new NotSupportedException("WebGPU 后端尚未接入 URP 批量绘制。");
        }

        public void Draw2D_Default(
            Material material,
            Texture2D mainTexture,
            in Matrix4x4 transform,
            VertexPositionColorTexture[] vertices,
            int start,
            int end,
            ShaderPropertyBlock? block = null)
        {
            ArgumentNullException.ThrowIfNull(material);
            ShaderEffect effect = material.Effect ?? DefaultEffect;
            WebGPUShaderProgramBase gpuProgram = AsWebGPU(effect.Program);

            SetBlendState(material.Blend);
            ApplyDepthStencilState(material.DepthStencil);
            ApplyRasterizerState(material.Rasterizer);
            SetSamplerState(material.BatchParam.Sampler);

            CurrentMaterial = material;
            gpuProgram.Apply(transform, material, effect, block);
            _current2D = gpuProgram is WebGPU_ShaderProgram_2D_Default or WebGPU_ShaderProgram_2D_Custom ? gpuProgram : null;
            gpuProgram.ApplyMainTexture(mainTexture);
            (_current2D ?? Default2D).DrawUserIndexedPrimitives(vertices, start, end);
        }

        /// <summary>
        /// 硬件深度缓冲下的 3D 网格绘制：实现在独立的 <see cref="WebGPU_ShaderProgram_3D"/> 中（自带 WGSL 与 shader module），
        /// 这里只做接口转发，与 WebGL 侧的 <c>_mesh3D.Draw3D_Default</c> 分工一致。
        /// </summary>
        public void Draw3D_Default(
            Material material,
            Texture2D mainTexture,
            in Matrix4x4 mvp,
            VertexPositionColorTexture[] vertices,
            ushort[] indices)
        {
            Mesh3D.Draw3D_Default(vertices, indices, mvp, mainTexture);
        }

        // ================================================================
        // 共享 GPU 缓冲：创建 / 释放 / uniform 槽位重置
        // ================================================================

        /// <summary>创建共享 GPU 缓冲：2D 四边形索引缓冲、帧内共享顶点缓冲、uniform 槽位缓冲。</summary>
        internal void CreateSharedBuffers()
        {
            _jsHandle_indexBuffer = JSBind_WebGPU.CreateBuffer(
                MaxSpritesPerFrame * IndicesPerSprite * sizeof(ushort),
                JSBind_WebGPU.BUFFER_USAGE_INDEX | JSBind_WebGPU.BUFFER_USAGE_COPY_DST);
            JSBind_WebGPU.WriteBuffer(_jsHandle_indexBuffer, 0, BuildQuadIndices(MaxSpritesPerFrame));

            _jsHandle_vertexBuffer = JSBind_WebGPU.CreateBuffer(
                MaxSpritesPerFrame * VerticesPerSprite * VertexSizeInBytes,
                JSBind_WebGPU.BUFFER_USAGE_VERTEX | JSBind_WebGPU.BUFFER_USAGE_COPY_DST);

            _jsHandle_uniformBuffer = JSBind_WebGPU.CreateBuffer(
                UniformSlotCount * UniformSlotStride,
                JSBind_WebGPU.BUFFER_USAGE_UNIFORM | JSBind_WebGPU.BUFFER_USAGE_COPY_DST);
        }

        /// <summary>释放共享 GPU 缓冲（由设备 Dispose 调用）。</summary>
        internal void DisposeSharedBuffers()
        {
            if (_jsHandle_vertexBuffer != 0)
            {
                JSBind_WebGPU.DestroyBuffer(_jsHandle_vertexBuffer);
                _jsHandle_vertexBuffer = 0;
            }
            if (_jsHandle_indexBuffer != 0)
            {
                JSBind_WebGPU.DestroyBuffer(_jsHandle_indexBuffer);
                _jsHandle_indexBuffer = 0;
            }
            if (_jsHandle_uniformBuffer != 0)
            {
                JSBind_WebGPU.DestroyBuffer(_jsHandle_uniformBuffer);
                _jsHandle_uniformBuffer = 0;
            }
        }

        /// <summary>
        /// 清屏开帧时重置 uniform 槽位：先占 0 号槽写单位矩阵与中性材质属性，
        /// 避免未 Apply 就绘制时取到无效槽位。
        /// </summary>
        internal void ResetUniformSlots()
        {
            Matrix4x4 identity = Matrix4x4.Identity;
            _nextUniformSlot = 0;
            JSBind_WebGPU.WriteBuffer(_jsHandle_uniformBuffer, 0, identity.GetSpan());
            WriteMaterialDefaults(0);
            _uniformSlot = 0;
            _nextUniformSlot = 1;
            // 0 号槽刚写入单位矩阵，记录下来以便首个批次直接复用它。
            _lastTransform = identity;
            _hasTransform = true;
            _lastUniformLayout = null;
            _uniformSlotHasOverrides = false;
        }

        /// <summary>
        /// 静态四边形索引，与 <see cref="WebGl20Backend"/> 完全一致：
        /// 顶点顺序 TL,TR,BL,BR，两个三角形绕向相同 —— 三角1 = (0,1,2)，三角2 = (1,3,2)。
        /// </summary>
        private static byte[] BuildQuadIndices(int spriteCount)
        {
            byte[] data = new byte[spriteCount * IndicesPerSprite * sizeof(ushort)];
            Span<ushort> indices = MemoryMarshal.Cast<byte, ushort>(data.AsSpan());
            for (int i = 0; i < spriteCount; i++)
            {
                int v = i * VerticesPerSprite;
                int o = i * IndicesPerSprite;
                indices[o + 0] = (ushort)(v + 0);
                indices[o + 1] = (ushort)(v + 1);
                indices[o + 2] = (ushort)(v + 2);
                indices[o + 3] = (ushort)(v + 1);
                indices[o + 4] = (ushort)(v + 3);
                indices[o + 5] = (ushort)(v + 2);
            }
            return data;
        }

        // ================================================================
        // 资源：管线 / 采样器 / 绑定组（管线缓存键见 WebGpuBackend.Pipeline.cs）
        // ================================================================

        internal int GetOrCreatePipeline(int _jsHandle_shaderModule)
        {
            // 管线状态直接取后端当前快照（GraphicsDevice 已通过 SetBlendState / ApplyDepthStencilState / ApplyRasterizerState 下发）。
            // 模板是深度附件的组成部分：没有附件 / 附件格式不含模板时直接报错，不静默降级。
            if (_depthStencil.Stencil.Enabled && !_targetDepthStencilFormat.Contains("stencil", StringComparison.Ordinal))
                throw new InvalidOperationException(
                    "[webgpu] 模板测试需要带模板附件的渲染目标（DepthFormat.Depth24Stencil8），当前目标没有模板附件。");

            DepthState depth = _depthStencil.Depth;
            // PSO 缓存键 = 完整状态的内容键（照 DX12 的 PipelineStateManager：对管线描述做内容哈希）。
            // 不能用 Vulkan 那种"指针身份哈希"—— JS/TS 侧没有稳定的指针身份。
            // WebGPU 的管线必须与通道附件严格匹配，故颜色格式 / 采样数 / 是否有深度附件都得进键，
            // 否则切换到不同目标时会因管线与附件不匹配而报错。
            // 混合运算（BlendOp）、深度状态与剔除模式同样是烘焙进管线的，也必须进键。
            // 这些字段都是 GraphicsDevice.ApplyMaterial 从当前 Material 下发的状态快照。
            var key = new WebGPUPipelineKey(
                _jsHandle_shaderModule,
                _targetFormat,
                _targetSampleCount,
                 _jsHandle_depthTarget != 0, 
                 _targetDepthStencilFormat,
                 _depthStencil.Stencil, 
                 _blend, 
                 _rasterizer, 
                 depth);

            if (_pipelines.TryGetValue(key, out int _jsHandle_pipeline))
            {
                return _jsHandle_pipeline;
            }

            // Enabled=false（如 Opaque）：Blend 保持 null，源生成器会忽略该字段，TS 侧不设 blend = 直接覆盖。
            WebGpuBlendState? blendState = null;
            if (_blend.Enabled)
            {
                blendState = new WebGpuBlendState
                {
                    Color = new WebGpuBlendComponent
                    {
                        SrcFactor = BlendModeName(_blend.SourceColorBlendFactor),
                        DstFactor = BlendModeName(_blend.DestinationColorBlendFactor),
                        Operation = BlendOpName(_blend.ColorBlendOperation),
                    },
                    Alpha = new WebGpuBlendComponent
                    {
                        SrcFactor = BlendModeName(_blend.SourceAlphaBlendFactor),
                        DstFactor = BlendModeName(_blend.DestinationAlphaBlendFactor),
                        Operation = BlendOpName(_blend.AlphaBlendOperation),
                    },
                };
            }

            StencilState stencil = _depthStencil.Stencil;
            WebGpuStencilState? stencilFront = null;
            WebGpuStencilState? stencilBack = null;
            if (stencil.Enabled)
            {
                stencilFront = new WebGpuStencilState
                {
                    Compare = CompareFunctionName(stencil.CompareFunctionFront),
                    PassOp = StencilOpName(stencil.PassOperationFront),
                    FailOp = StencilOpName(stencil.FailOperationFront),
                    ZFailOp = StencilOpName(stencil.ZFailOperationFront),
                };
                stencilBack = new WebGpuStencilState
                {
                    Compare = CompareFunctionName(stencil.CompareFunctionBack),
                    PassOp = StencilOpName(stencil.PassOperationBack),
                    FailOp = StencilOpName(stencil.FailOperationBack),
                    ZFailOp = StencilOpName(stencil.ZFailOperationBack),
                };
            }

            if (!_shaderReflections.TryGetValue(_jsHandle_shaderModule, out WebGPU_WgslReflection.Reflection? reflection))
                throw new InvalidOperationException("[webgpu] 管线缺少着色器模块的 WGSL 反射结果（着色器程序是否已销毁）。");

            var descriptor = new WebGpuPipelineDescriptor
            {
                _jsHandle_vertexShader = _jsHandle_shaderModule,
                _jsHandle_fragmentShader = _jsHandle_shaderModule,
                BindGroupLayouts = reflection.BuildBindGroupLayoutDescriptors(),
                Vertex = new WebGpuVertexState
                {
                    EntryPoint = "vs_main",
                    Buffers = WebGPUVertexLayoutSet.PositionColorTexture,
                },
                Fragment = new WebGpuFragmentState { EntryPoint = "fs_main" },
                Primitive = new WebGpuPrimitiveState
                {
                    Topology = "triangle-list",
                    CullMode = CullModeName(_rasterizer.CullMode),
                    FrontFace = "ccw",
                },
                ColorFormat = _targetFormat,
                SampleCount = _targetSampleCount,
                Blend = blendState,
                // 深度测试关闭时用 always 比较 + 禁止写入，等价于 GL 的 disable(DEPTH_TEST)；
                // WebGPU 没有独立的深度开关，只能这样表达。
                DepthStencil = _jsHandle_depthTarget != 0
                    ? new WebGpuDepthStencilState
                    {
                        Format = _targetDepthStencilFormat,
                        DepthWriteEnabled = depth.DepthWrite,
                        DepthCompare = CompareFunctionName(depth.DepthCompare),
                        StencilFront = stencilFront,
                        StencilBack = stencilBack,
                        StencilReadMask = stencil.ReadMask,
                        StencilWriteMask = stencil.WriteMask,
                    }
                    : null,
            };

            // AOT 源生成序列化：禁止运行时反射，也禁止手工拼 JSON。
            string json = JsonTool.ToJson(descriptor, AppJsonContext.Default.WebGpuPipelineDescriptor);
            _jsHandle_pipeline = JSBind_WebGPU.CreatePipeline(json);
            if (_jsHandle_pipeline == 0) throw new InvalidOperationException("[webgpu] 创建渲染管线失败。");
            _pipelines[key] = _jsHandle_pipeline;
            return _jsHandle_pipeline;
        }

        internal int GetOrCreateSampler(SamplerState sampler)
        {
            if (sampler is null)
                throw new InvalidOperationException("[webgpu] 采样器状态未设置：材质或后端未下发 SamplerState。");

            // SamplerState 是只读状态对象，直接用实例身份作缓存键（静态单例 Point / Linear / LinearWrap
            // 复用同一个句柄），不再为每个查询拼接内容字符串。
            if (_samplers.TryGetValue(sampler, out int _jsHandle_sampler)) return _jsHandle_sampler;

            string address = AddressName(sampler.WrapMode);
            var descriptor = new WebGpuSamplerDescriptor
            {
                MagFilter = FilterName(sampler.MagFilter),
                MinFilter = FilterName(sampler.MinFilter),
                AddressU = address,
                AddressV = address,
                MipmapFilter = "nearest",
            };

            string json = JsonTool.ToJson(descriptor, AppJsonContext.Default.WebGpuSamplerDescriptor);
            _jsHandle_sampler = JSBind_WebGPU.CreateSampler(json);
            if (_jsHandle_sampler == 0) throw new InvalidOperationException("[webgpu] 创建采样器失败。");
            _samplers[sampler] = _jsHandle_sampler;
            return _jsHandle_sampler;
        }

        /// <summary>中立混合因子 → WebGPU 的 GPUBlendFactor 字符串。</summary>
        private static string BlendModeName(BlendMode mode)
        {
            return mode switch
            {
                BlendMode.Zero => "zero",
                BlendMode.One => "one",
                BlendMode.DstColor => "dst",
                BlendMode.SrcColor => "src",
                BlendMode.OneMinusDstColor => "one-minus-dst",
                BlendMode.SrcAlpha => "src-alpha",
                BlendMode.OneMinusSrcColor => "one-minus-src",
                BlendMode.DstAlpha => "dst-alpha",
                BlendMode.OneMinusDstAlpha => "one-minus-dst-alpha",
                BlendMode.SrcAlphaSaturate => "src-alpha-saturated",
                BlendMode.OneMinusSrcAlpha => "one-minus-src-alpha",
                _ => "one",
            };
        }

        /// <summary>中立混合运算 → WebGPU 的 GPUBlendOperation 字符串。</summary>
        private static string BlendOpName(BlendOp op)
        {
            return op switch
            {
                BlendOp.Sub => "subtract",
                BlendOp.RevSub => "reverse-subtract",
                BlendOp.Min => "min",
                BlendOp.Max => "max",
                _ => "add",
            };
        }

        /// <summary>材质剔除模式 → WebGPU 的 GPUCullMode 字符串（正面固定 CCW）。</summary>
        private static string CullModeName(CullMode mode)
        {
            return mode switch
            {
                CullMode.Front => "front",
                CullMode.Back => "back",
                _ => "none",
            };
        }

        /// <summary>中立比较函数 → WebGPU 的 GPUCompareFunction 字符串。</summary>
        private static string CompareFunctionName(CompareFunction func)
        {
            return func switch
            {
                CompareFunction.Never => "never",
                CompareFunction.Less => "less",
                CompareFunction.Equal => "equal",
                CompareFunction.LessEqual => "less-equal",
                CompareFunction.Greater => "greater",
                CompareFunction.NotEqual => "not-equal",
                CompareFunction.GreaterEqual => "greater-equal",
                _ => "always",     // Always 与 Disabled
            };
        }

        /// <summary>中立模板操作 → WebGPU 的 GPUStencilOperation 字符串。</summary>
        private static string StencilOpName(StencilOp op)
        {
            return op switch
            {
                StencilOp.Zero => "zero",
                StencilOp.Replace => "replace",
                StencilOp.IncrementSaturate => "increment-saturate",
                StencilOp.DecrementSaturate => "decrement-saturate",
                StencilOp.Invert => "invert",
                StencilOp.IncrementWrap => "increment-wrap",
                StencilOp.DecrementWrap => "decrement-wrap",
                _ => "keep",
            };
        }

        private static string FilterName(TextureFilter filter)
        {
            return filter == TextureFilter.Point ? "nearest" : "linear";
        }

        private static string AddressName(TextureAddressMode mode)
        {
            return mode switch
                {
                    TextureAddressMode.Wrap => "repeat",
                    TextureAddressMode.Mirror => "mirror-repeat",
                    _ => "clamp-to-edge",
                };
        }

        internal int GetOrCreateBindGroup(int _jsHandle_pipeline, int _jsHandle_texture, int _jsHandle_sampler,
                                          int _jsHandle_maskTexture, int _jsHandle_maskSampler, int uniformSlot,
                                          int uniformSize = FrameUniformSizeInBytes)
        {
            var key = (_jsHandle_pipeline, _jsHandle_texture, _jsHandle_sampler,
                       _jsHandle_maskTexture, _jsHandle_maskSampler, uniformSlot);
            if (_bindGroups.TryGetValue(key, out int _jsHandle_bindGroup)) return _jsHandle_bindGroup;

            // 绑定组条目由 TS 侧按管线描述里 C# 反射生成的布局条目自动解析资源，这里只传原始资源句柄。
            // 3D 程序或未引用 uMask 的自定义 WGSL 没有 3/4 号绑定，传 0 不会被解析。
            var descriptor = new WebGpuBindGroupDescriptor
            {
                _jsHandle_uniformBuffer = _jsHandle_uniformBuffer,
                UniformOffset = uniformSlot * UniformSlotStride,
                UniformSize = uniformSize,
                _jsHandle_mainTexture = _jsHandle_texture,
                _jsHandle_mainSampler = _jsHandle_sampler,
                _jsHandle_maskTexture = _jsHandle_maskTexture,
                _jsHandle_maskSampler = _jsHandle_maskSampler,
            };

            // AOT 源生成序列化：禁止运行时反射，也禁止手工拼 JSON。
            string json = JsonTool.ToJson(descriptor, AppJsonContext.Default.WebGpuBindGroupDescriptor);
            _jsHandle_bindGroup = JSBind_WebGPU.CreateBindGroup(_jsHandle_pipeline, 0, json);
            if (_jsHandle_bindGroup == 0) throw new InvalidOperationException("[webgpu] 创建绑定组失败。");
            _bindGroups[key] = _jsHandle_bindGroup;
            return _jsHandle_bindGroup;
        }

        /// <summary>
        /// 销毁并移除引用指定 GPU 资源的绑定组。绑定组现在跨帧复用，故资源销毁时必须主动失效，
        /// 否则会留下悬空句柄；这里销毁的是 JS 侧 GPUBindGroup，不只是清掉 C# 字典项。
        /// </summary>
        private void InvalidateBindGroups(Func<(int Pipeline, int Texture, int Sampler, int MaskTexture, int MaskSampler, int Slot), bool> predicate)
        {
            List<(int Pipeline, int Texture, int Sampler, int MaskTexture, int MaskSampler, int Slot)> stale = new();
            foreach (var pair in _bindGroups)
            {
                if (!predicate(pair.Key)) continue;
                JSBind_WebGPU.DestroyBindGroup(pair.Value);
                stale.Add(pair.Key);
            }
            foreach (var key in stale)
            {
                _bindGroups.Remove(key);
            }
        }

        /// <summary>
        /// 分配 uniform 槽位并写入矩阵（由精灵程序的 Apply 调用）。
        /// <para>
        /// 【矩阵相同则复用槽位】同一渲染目标、同一视口下，一帧内大量 <c>SpriteBatch.Begin/End</c>
        /// 用的其实是<b>同一个投影矩阵</b>。重 2D 游戏（每个图元一次 Begin/End）一帧能有几百个批次，
        /// 逐个占槽就等于往 uniform 缓冲里写几百份完全相同的数据，白白耗尽上限。
        /// 这里只在矩阵真的变化时才占新槽 —— 于是槽位消耗从"批次数"降为"投影变化次数"。
        /// </para>
        /// </summary>
        /// <summary>
        /// 分配（或复用）一个 uniform 槽位并写入矩阵与中性材质属性，返回槽号供建绑定组用。
        /// <paramref name="forceNewSlot"/>：带材质属性时必须独占新槽 —— 同帧内多次 writeBuffer 到同一区间，
        /// 后写的值会覆盖先写的，而所有 draw 都排在帧末 submit 时才执行（见 render_webgpu.ts 的 endFrame）。
        /// </summary>
        internal int AllocateTransform(in Matrix4x4 matrix, bool forceNewSlot = false)
        {
            _lastUniformLayout = null;
            if (!forceNewSlot && _hasTransform && SameTransform(matrix, _lastTransform)) return _uniformSlot;

            if (_nextUniformSlot >= UniformSlotCount)
                throw new InvalidOperationException(
                    $"[webgpu] 单帧 uniform 槽位耗尽（上限 {UniformSlotCount}）：SpriteBatch 的 Begin/End 次数过多，请合并批次。");

            _uniformSlot = _nextUniformSlot++;
            _lastTransform = matrix;
            _hasTransform = true;
            _uniformSlotHasOverrides = false;
            JSBind_WebGPU.WriteBuffer(_jsHandle_uniformBuffer, _uniformSlot * UniformSlotStride, Unsafe.AsRef(in matrix).GetSpan());
            WriteMaterialDefaults(_uniformSlot);
            return _uniformSlot;
        }

        /// <summary>
        /// 自定义 WGSL（反射布局）专用的槽位分配：按反射字段偏移写入投影矩阵与默认材质值，
        /// 写入长度取反射结构体总大小。默认 2D / 3D 仍走上面的手动 <see cref="AllocateTransform(in Matrix4x4, bool)"/>。
        /// </summary>
        internal int AllocateTransform(in Matrix4x4 matrix, ReflectedUniformLayout layout, bool forceNewSlot = false)
        {
            if (!forceNewSlot
                && _hasTransform
                && SameTransform(matrix, _lastTransform)
                && ReferenceEquals(_lastUniformLayout, layout)
                && !_uniformSlotHasOverrides)
            {
                return _uniformSlot;
            }

            if (_nextUniformSlot >= UniformSlotCount)
                throw new InvalidOperationException(
                    $"[webgpu] 单帧 uniform 槽位耗尽（上限 {UniformSlotCount}）：SpriteBatch 的 Begin/End 次数过多，请合并批次。");
            if (layout.Size <= 0 || layout.Size > UniformSlotStride)
                throw new InvalidOperationException(
                    $"[webgpu] 反射 uniform 大小 {layout.Size} 超出单槽容量 {UniformSlotStride}。");

            _uniformSlot = _nextUniformSlot++;
            _lastTransform = matrix;
            _hasTransform = true;
            _lastUniformLayout = layout;
            _uniformSlotHasOverrides = false;

            Span<byte> bytes = layout.Size <= 1024
                ? stackalloc byte[layout.Size]
                : new byte[layout.Size];
            layout.WriteDefaults(bytes, matrix);
            JSBind_WebGPU.WriteBuffer(_jsHandle_uniformBuffer, _uniformSlot * UniformSlotStride, bytes);
            return _uniformSlot;
        }

        /// <summary>标记当前 uniform 槽已写入材质属性覆盖值，下次布局复用判断会重新分配槽。</summary>
        internal void MarkUniformSlotOverrides()
        {
            _uniformSlotHasOverrides = true;
        }

        /// <summary>逐元素判等（Matrix4x4 未定义 == 运算符，且 Equals 走装箱，不适合每帧数百次的比较）。</summary>
        private static bool SameTransform(in Matrix4x4 a, in Matrix4x4 b)
        {
            return a.M11 == b.M11 && a.M12 == b.M12 && a.M13 == b.M13 && a.M14 == b.M14
                && a.M21 == b.M21 && a.M22 == b.M22 && a.M23 == b.M23 && a.M24 == b.M24
                && a.M31 == b.M31 && a.M32 == b.M32 && a.M33 == b.M33 && a.M34 == b.M34
                && a.M41 == b.M41 && a.M42 == b.M42 && a.M43 == b.M43 && a.M44 == b.M44;
        }
    }
}
