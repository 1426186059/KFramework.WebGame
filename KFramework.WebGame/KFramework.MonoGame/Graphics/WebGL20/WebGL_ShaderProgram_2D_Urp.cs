using System.Runtime.CompilerServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL 2D 的 SRP-Batcher 式程序（照 Unity 的 URP / SRP Batcher）：
    /// <b>DrawCall 不减少</b>，但"换物体"的 CPU 开销被压到只剩一次 <c>bindBufferRange</c>。
    /// <para>
    /// 忠实还原 Unity 的两条硬性机制：
    /// <list type="number">
    ///   <item><description><c>UnityPerMaterial</c> 是<b>材质常驻</b>缓冲：同一材质的属性只打包上传一次（值不变零上传），
    ///   整段只绑定一次，绘制循环里<b>不按物体重绑</b>。</description></item>
    ///   <item><description><c>UnityPerDraw</c> 按运行时 <c>UNIFORM_BUFFER_OFFSET_ALIGNMENT</c> 分槽、整段一次上传；
    ///   每个物体只换这一段动态偏移 + <c>drawElements</c>，不切程序、不设 uniform。</description></item>
    /// </list>
    /// <c>UnityPerMaterial</c> 按 Unity 语义是<b>每个 URP 材质各持一份的常驻常量缓冲</b>：
    /// 本程序按材质（<see cref="ShaderProperties"/> 引用，即 <see cref="Material.Effect"/>）分配持久槽位（槽 0 起），
    /// 场景里所有用同一片元源码的 URP 材质长期保留在 UBO 里，跨批、跨帧复用，值不变零上传、零重绑。
    /// 逐笔 <see cref="ShaderPropertyBlock"/> 对应 Unity 的 <c>MaterialPropertyBlock</c>：
    /// Unity 中它会让该物体<b>踢出 SRP Batcher</b>。这里同样处理——覆盖块不占常驻材质 UBO 的槽位，
    /// 而是走<b>独立的第二块临时缓冲</b>（同一块 <c>UnityPerMaterial</c> 绑定点可换绑多块缓冲）：
    /// 绘制到带覆盖的物体时若块与上次不同就把内容上传到临时缓冲一次，然后把绑定点 1 换绑到临时缓冲；
    /// 用完即覆盖丢弃。这样常驻材质 UBO 与 <c>UnityPerDraw</c> 都保持常驻、不因覆盖块扩容。
    /// </para>
    /// <para>
    /// 三条路的对照：
    /// <list type="table">
    ///   <item><term><see cref="SpriteBatch"/>（CPU 合批）</term><description>几何在 CPU 侧展开、按纹理分批；
    ///   逐物体差异随顶点数据走，但每帧要把整批顶点重新上传。</description></item>
    ///   <item><term><see cref="GpuInstanceBatch"/>（GPU 实例化）</term><description>单位四边形 + 逐实例属性（divisor=1），
    ///   一次 <c>drawElementsInstanced</c> 画完整批：DrawCall 最少，但逐实例数据只能走顶点通道（受属性槽与格式限制）。</description></item>
    ///   <item><term>本类（SRP Batcher 式）</term><description>逐物体常量走 <c>UnityPerDraw</c> 动态偏移，材质常量常驻
    ///   <c>UnityPerMaterial</c>；不受顶点属性格式限制，但 DrawCall 仍是每物体一次，且不支持无代价的逐笔材质覆盖。</description></item>
    /// </list>
    /// </para>
    /// <para>
    /// <b>两个容易踩的硬约束</b>（都交给 <see cref="ShaderUniformBufferApplier"/> 处理）：
    /// <list type="number">
    ///   <item><description>GLSL ES 3.00 的 uniform block 没有 <c>layout(binding = N)</c>，绑定点必须用
    ///   <c>glUniformBlockBinding</c> 显式指定。</description></item>
    ///   <item><description><c>bindBufferRange</c> 的偏移必须是 <c>UNIFORM_BUFFER_OFFSET_ALIGNMENT</c> 的整数倍
    ///   （实现相关，运行时查询；常见 256）。逐物体常量由 <see cref="AlignmentBufferList{UrpDrawData}"/> 按动态步长分配指针槽位，
    ///   绘制时整段一次 <c>bufferSubData</c>，每条记录只换一次 <c>bindBufferRange</c> 偏移。</description></item>
    /// </list>
    /// </para>
    /// </summary>
    internal sealed class WebGL_ShaderProgram_2D_Urp : WebGLShaderProgramBase
    {
        /// <summary>逐物体常量块的绑定点（顶点着色器里的 <c>UnityPerDraw</c>）。</summary>
        private const int PerDrawBindingPoint = 0;

        /// <summary>逐材质常量块的绑定点（片元着色器里的 <c>UnityPerMaterial</c>）。</summary>
        private const int PerMaterialBindingPoint = 1;

        private const string PerDrawBlockName = "UnityPerDraw";
        private const string PerMaterialBlockName = "UnityPerMaterial";

        private const string VertexSource = 
@"#version 300 es
layout(location = 0) in vec2 aQuadPos;      // 单位四边形 (0,0)-(1,1)，逐顶点
layout(location = 1) in vec2 aQuadUv;

// 逐物体常量缓冲（照 Unity 的 UnityPerDraw）：整段一次性上传；
// 绘制时每个物体只用 bindBufferRange 换一段偏移 —— 不上传、不设 uniform、不切程序。
layout(std140) uniform UnityPerDraw
{
    mat4 unity_ObjectToWorld;   // 照 Unity：对象→世界矩阵
    vec4 uUvRect;               // 逐物体 UV 矩形（xy 起点 / zw 尺寸）
    vec4 uTint;                 // 逐物体颜色
};

// 逐帧数据：一段只设一次（URP 里它在 UnityPerFrame 缓冲里）
uniform mat4 uProjection;

// ---- 顶点 → 片元的 varying 接口 ----
// 【契约】必须与 WebGL_ShaderProgram_2D_Default / _Custom / _Instanced 声明完全一致，
// 否则同一份片元源码换条路就编不过（典型报错：FRAGMENT varying vInstanceID does not match any VERTEX varying）。
out vec2 vTexCoord;
out vec4 vColor;
// UNITY_VERTEX_INPUT_INSTANCE_ID 的等价物：本路径是逐个 drawElements，gl_InstanceID 恒为 0。
flat out int vInstanceID;

void main()
{
    gl_Position = uProjection * (unity_ObjectToWorld * vec4(aQuadPos, 0.0, 1.0));
    vTexCoord = uUvRect.xy + aQuadUv * uUvRect.zw;
    vColor = uTint;
    vInstanceID = gl_InstanceID;
}";

        /// <summary>默认片元着色器：纹理 × 逐物体颜色 × 材质常量。</summary>
        private const string DefaultFragmentSource = 
@"#version 300 es
precision highp float;
in vec2 vTexCoord;
in vec4 vColor;

// 逐材质常量缓冲（照 Unity 的 UnityPerMaterial）：材质不变 → 一段只上传一次。
layout(std140) uniform UnityPerMaterial
{
    vec4 uColorScale;
};

uniform sampler2D _MainTex;
out vec4 fragColor;

void main()
{
    fragColor = texture(_MainTex, vTexCoord) * vColor * uColorScale;
}";

        // UBO 不属于 VAO 状态，由基类的 ShaderUniformBufferApplier 按块名持有；单位四边形 VAO 由 WebGL_SharedVAOSet 全局共享。
        private readonly WebGL_VAO_2D_URP _vao;

        /// <summary>每条逐物体常量记录的实际占位（与 <see cref="AlignmentBufferList{UrpDrawData}.Stride"/> 一致）。</summary>
        private readonly int _stride;

        /// <summary>每条材质属性槽的实际占位（按 <c>UnityPerMaterial</c> 反射大小与运行时对齐值计算）。</summary>
        private readonly int _materialStride;

        /// <summary>当前批次材质的默认属性（<see cref="Material.Effect"/>），用来判定逐笔块是否踢出 SRP Batcher。</summary>
        private ShaderProperties? _materialDefaults;

        /// <summary>材质默认属性（<see cref="_materialDefaults"/>）对应的常驻材质槽号；用于 materialProperties 为 null 时整段共用。</summary>
        private int _defaultMaterialSlot = -1;

        /// <summary>场景里所有 URP 材质（按属性对象引用）→ 常驻材质槽号（0..M-1，跨批跨帧保留）。</summary>
        private readonly Dictionary<ShaderProperties, int> _materialSlots = new(ReferenceEqualityComparer.Instance);

        /// <summary>常驻材质槽号 → 材质属性对象（槽号即列表下标），扩容后重传用。</summary>
        private readonly List<ShaderProperties> _materialSlotProperties = new();

        /// <summary>逐笔覆盖块专用的临时缓冲（第二块 UBO，绑到 UnityPerMaterial 同一个绑定点，用完即覆盖）。</summary>
        private readonly int _materialScratchHandle;

        /// <summary>本次绘制内合并属性对象引用 → 槽号缓存：常驻材质槽号表示复用该材质槽，-1 表示走临时缓冲。</summary>
        private readonly Dictionary<ShaderProperties, int> _mergedSlots = new(64, ReferenceEqualityComparer.Instance);

        /// <summary>逐物体对应的材质槽号，复用数组；-1 = 走临时缓冲。</summary>
        private int[] _objectSlots = new int[256];

        internal WebGL_ShaderProgram_2D_Urp(string? fragmentSource)
            : base(VertexSource,
                   string.IsNullOrWhiteSpace(fragmentSource) ? DefaultFragmentSource : fragmentSource!,
                   "URP 着色器")
        {
            if (Unsafe.SizeOf<UrpDrawData>() != UrpDrawData.SizeInBytes)
            {
                throw new InvalidOperationException(
                    $"UrpDrawData 实际大小 {Unsafe.SizeOf<UrpDrawData>()} 与声明的 {UrpDrawData.SizeInBytes} 不一致，std140 布局会错位。");
            }
            _vao = WebGL_SharedVAOSet.Get2DURP();
            _stride = Backend.GetUrpDrawDataStride();
            int alignment = Backend.GetUniformBufferOffsetAlignment();
            // 材质块不存在时 _materialStride = 0：着色器没有 UnityPerMaterial，绘制循环就只绑 UnityPerDraw。
            _materialStride = MaterialBlockLayout != null
                ? WebGL_ShaderFunc.AlignUp(MaterialBlockLayout.SizeInBytes, alignment)
                : 0;

            // 常量缓冲有单块上限（MAX_UNIFORM_BLOCK_SIZE，常见 64KB）：逐物体记录和材质槽都按上限分页，
            // 装满就新建下一页独立缓冲（绑同一个绑定点），而不是限制一次能画多少个物体。
            int perDrawSlotsPerPage = UniformBufferApplier.GetPage_MaxSlotCount(_stride);
            UniformBufferApplier.ConfigureBlock(PerDrawBlockName, PerDrawBindingPoint, perDrawSlotsPerPage * _stride);

            int materialSlotsPerPage = 0;
            if (MaterialBlockLayout != null)
            {
                materialSlotsPerPage = UniformBufferApplier.GetPage_MaxSlotCount(_materialStride);
                UniformBufferApplier.ConfigureBlock(
                    PerMaterialBlockName, PerMaterialBindingPoint, materialSlotsPerPage * _materialStride);
                // 逐笔 MaterialPropertyBlock 用独立的第二块缓冲，不占常驻材质 UBO 的槽位。
                _materialScratchHandle = UniformBufferApplier.EnsureScratchBuffer(PerMaterialBlockName, _materialStride);
            }

            PrintTool.Log($"[WebGL_ShaderProgram_2D_Urp] block: perDraw={PerDrawBlockName}@{PerDrawBindingPoint} " +
                          $"perMaterial={(MaterialBlockLayout != null ? $"{MaterialBlockLayout.BlockName}({MaterialBlockLayout.SizeInBytes}B)" : "无")} | " +
                          $"MAX_UNIFORM_BLOCK_SIZE={Backend.MaxUniformBlockSize}B offsetAlignment={alignment} → " +
                          $"perDraw 每条占位 {_stride} 字节（有效 {UrpDrawData.SizeInBytes} 字节，每页 {perDrawSlotsPerPage} 条，装满自动新增缓冲）" +
                          $" / perMaterial 每材质常驻槽 {_materialStride} 字节（每页 {materialSlotsPerPage} 槽，装满自动新增缓冲）+ 逐笔块独立临时缓冲");
        }

        /// <summary>
        /// 材质级入口：普通 uniform 交给基类，<c>UnityPerMaterial</c> 写入该材质自己的常驻槽
        /// （场景里每个 URP 材质一槽、跨批跨帧保留，值不变零上传）。
        /// 绘制循环不再逐物体重绑或重传材质常量。
        /// </summary>
        public override void ApplyShaderUniformBuffer(
            Texture2D mainTexture,
            in Matrix4x4 mvpMatrix,
            Material material,
            ShaderProperties mMaterialShaderProperties)
        {
            ApplyShaderUniform(mainTexture, mvpMatrix, material, mMaterialShaderProperties);
            _materialDefaults = mMaterialShaderProperties;
            if (MaterialBlockLayout != null)
            {
                int slot = GetOrAllocateMaterialSlot(mMaterialShaderProperties);
                _defaultMaterialSlot = slot;
                UniformBufferApplier.UploadPropertiesToSlot(
                    mMaterialShaderProperties, MaterialBlockLayout, slot, _materialStride);
            }
        }

        /// <summary>取或分配材质常驻槽（槽 0 起，按 <see cref="ShaderProperties"/> 引用一材质一槽，长期保留）。</summary>
        private int GetOrAllocateMaterialSlot(ShaderProperties properties)
        {
            if (_materialSlots.TryGetValue(properties, out int slot))
            {
                return slot;
            }
            slot = _materialSlotProperties.Count;
            _materialSlots.Add(properties, slot);
            _materialSlotProperties.Add(properties);
            return slot;
        }

        public override void Draw2D_URP(
            AlignmentBufferList<UrpDrawData> draws,
            int count,
            ShaderProperties[]? materialProperties = null)
        {
            if (count <= 0) return;

            WebGL_SharedVAOSet.Bind(_vao);

            UploadPerDraw(draws, count);
            if (MaterialBlockLayout != null)
            {
                if (materialProperties != null)
                {
                    PrepareMaterialSlots(materialProperties, count);
                }
                else
                {
                    // 没有逐物体属性数组：所有物体都指定用材质默认常驻槽。
                    int slot = _defaultMaterialSlot >= 0
                        ? _defaultMaterialSlot
                        : (_materialDefaults != null ? GetOrAllocateMaterialSlot(_materialDefaults) : 0);
                    AssignMaterialSlots(slot, count);
                }
            }

            int boundMaterialSlot = -1;
            bool scratchBound = false;
            ShaderProperties? uploadedOverride = null;
            for (int i = 0; i < count; i++)
            {
                // 【核心】换物体 = 只换 UnityPerDraw 的一段动态偏移：不上传数据、不设 uniform、不切程序。
                // 该物体的记录若不在第 0 页缓冲里（常驻缓冲装满后已新建下一页缓冲），这里自动换绑到对应页。
                UniformBufferApplier.GetSlotBuffer(
                    PerDrawBlockName, i, _stride, out int perDrawHandle, out int perDrawOffset);
                JSBind_WEBGL20.BindBufferRange(
                    JSBind_WEBGL20.UNIFORM_BUFFER,
                    PerDrawBindingPoint,
                    perDrawHandle,
                    perDrawOffset,
                    _stride);

                if (MaterialBlockLayout != null)
                {
                    int slot = _objectSlots[i];
                    if (slot < 0)
                    {
                        // 逐笔 MaterialPropertyBlock（踢出 SRP Batcher）：走独立临时缓冲，换块才上传一次；
                        // 绑定区间的仍是 UnityPerMaterial 绑定点，同一绑定点换绑到第二块缓冲。
                        ShaderProperties block = materialProperties![i];
                        if (!ReferenceEquals(block, uploadedOverride))
                        {
                            UniformBufferApplier.UploadPropertiesToScratchBuffer(block, MaterialBlockLayout, _materialStride);
                            uploadedOverride = block;
                        }
                        if (!scratchBound)
                        {
                            JSBind_WEBGL20.BindBufferRange(
                                JSBind_WEBGL20.UNIFORM_BUFFER,
                                PerMaterialBindingPoint,
                                _materialScratchHandle,
                                0,
                                _materialStride);
                            scratchBound = true;
                            boundMaterialSlot = -1;
                        }
                    }
                    else if (slot != boundMaterialSlot)
                    {
                        // 切回常驻材质缓冲的某个材质槽（槽号即该材质在场景材质表里的下标；超过单块上限自动分页）。
                        UniformBufferApplier.GetSlotBuffer(
                            PerMaterialBlockName, slot, _materialStride, out int materialHandle, out int materialOffset);
                        JSBind_WEBGL20.BindBufferRange(
                            JSBind_WEBGL20.UNIFORM_BUFFER,
                            PerMaterialBindingPoint,
                            materialHandle,
                            materialOffset,
                            _materialStride);
                        boundMaterialSlot = slot;
                        scratchBound = false;
                    }
                }

                _vao.DrawQuad();
            }
        }

        /// <summary>给本段每个物体统一指定材质槽号（无逐物体属性数组时全用材质默认槽）。</summary>
        private void AssignMaterialSlots(int slot, int count)
        {
            if (_objectSlots.Length < count)
            {
                Array.Resize(ref _objectSlots, Math.Max(count, _objectSlots.Length * 2));
            }
            for (int i = 0; i < count; i++)
            {
                _objectSlots[i] = slot;
            }
        }

        /// <summary>
        /// 预扫描本段物体：给每个物体定材质槽并处理 UBO 扩容。
        /// <para>
        /// 槽位布局：0..M-1 是场景里所有 URP 材质的常驻槽（一材质一槽，跨批跨帧保留）；
        /// 带逐笔 <see cref="ShaderPropertyBlock"/> 且改写了 <c>UnityPerMaterial</c> 的物体标记为 -1，
        /// 绘制时走独立的临时缓冲，不占常驻材质 UBO 的槽位。
        /// </para>
        /// </summary>
        private void PrepareMaterialSlots(ShaderProperties[] materialProperties, int count)
        {
            if (_objectSlots.Length < count)
            {
                Array.Resize(ref _objectSlots, Math.Max(count, _objectSlots.Length * 2));
            }

            ShaderProperties? defaults = _materialDefaults;
            _mergedSlots.Clear();

            int defaultSlot = defaults != null ? GetOrAllocateMaterialSlot(defaults) : -1;
            for (int i = 0; i < count; i++)
            {
                ShaderProperties merged = materialProperties[i];

                // 材质默认属性（无逐笔块，或块没有改数值）：直接用该材质自己的常驻槽。
                if (_materialSlots.TryGetValue(merged, out int materialSlot))
                {
                    _objectSlots[i] = materialSlot;
                    continue;
                }
                if (_mergedSlots.TryGetValue(merged, out int cachedSlot))
                {
                    _objectSlots[i] = cachedSlot;
                    continue;
                }
                if (defaults == null || !HasMaterialOverride(merged))
                {
                    int fallback = defaultSlot >= 0 ? defaultSlot : 0;
                    _mergedSlots.Add(merged, fallback);
                    _objectSlots[i] = fallback;
                    continue;
                }

                // 逐笔覆盖：标记走独立临时缓冲（-1 哨兵）。
                _mergedSlots.Add(merged, -1);
                _objectSlots[i] = -1;
            }
        }

        /// <summary>
        /// 上传整段逐物体常量：<see cref="AlignmentBufferList{UrpDrawData}"/> 已按动态步长排好每条指针槽位；
        /// 超出单块常量缓冲上限时按页分别上传到多块缓冲（装满就新增缓冲，不限制物体数）。
        /// </summary>
        private void UploadPerDraw(AlignmentBufferList<UrpDrawData> draws, int count)
        {
            UniformBufferApplier.UploadSpanToSlotPages(
                PerDrawBlockName, PerDrawBindingPoint, draws.AsSpan(count), _stride);
        }

        /// <summary>逐笔块是否改写了 <c>UnityPerMaterial</c> 里的数值属性（对应 Unity 的 MaterialPropertyBlock 踢出批判定）。</summary>
        private bool HasMaterialOverride(ShaderProperties merged)
        {
            ShaderProperties? defaults = _materialDefaults;
            ShaderUniformBlockLayout? layout = MaterialBlockLayout;
            if (defaults == null || layout == null)
            {
                return false;
            }
            // 没有逐笔块时 UrpBatch 直接传材质 Effect 的共享引用（省掉重拷），这里同一引用直接判定"无覆盖"。
            if (ReferenceEquals(merged, defaults))
            {
                return false;
            }

            foreach (string key in merged.Properties.Keys)
            {
                if (!layout.HasMember(key)) continue;
                ref ShaderProperty value = ref merged.GetPropertyRef(key);
                if (value.Type == ShaderPropertyType.Texture) continue;
                if (!defaults.TryGetProperty(key, out ShaderProperty defaultValue)
                    || !value.ValueEquals(in defaultValue))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
