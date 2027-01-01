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
    /// Unity 中它会让该物体<b>踢出 SRP Batcher</b>。这里同样处理——所有带逐笔覆盖的物体共用<b>同一个临时覆盖槽</b>
    /// （排在全部常驻材质槽之后），绘制到该物体时若覆盖块与上次不同就把内容上传到该槽一次再绘制；
    /// 没有逐笔覆盖时每个物体依旧只有一次 <c>bindBufferRange</c>。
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

        /// <summary>逐物体缓冲的初始容量（不够会自动增长，故只是个起步值）。</summary>
        private const int InitialCapacity = 256;

        /// <summary>材质 UBO 初始槽数：常驻材质槽 0..M-1（一材质一槽），再追加 1 个所有逐笔块共用的临时覆盖槽（槽 M），按需翻倍扩容。</summary>
        private const int InitialMaterialSlots = 4;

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

        /// <summary>场景里所有 URP 材质（按属性对象引用）→ 常驻材质槽号（0..M-1，跨批跨帧保留）。</summary>
        private readonly Dictionary<ShaderProperties, int> _materialSlots = new(ReferenceEqualityComparer.Instance);

        /// <summary>常驻材质槽号 → 材质属性对象（槽号即列表下标），扩容后重传用。</summary>
        private readonly List<ShaderProperties> _materialSlotProperties = new();

        /// <summary>材质 UBO 容量（总槽数 = 常驻材质槽 + 本次绘制临时覆盖槽）；不够时翻倍扩容。</summary>
        private int _materialSlotCapacity = InitialMaterialSlots;

        /// <summary>本次绘制内合并属性对象引用 → 槽号缓存：常驻材质槽号表示复用该材质槽，-1 表示使用共用覆盖槽。</summary>
        private readonly Dictionary<ShaderProperties, int> _mergedSlots = new(64, ReferenceEqualityComparer.Instance);

        /// <summary>逐物体对应的材质槽号，复用数组；-1 = 使用共用临时覆盖槽。</summary>
        private int[] _objectSlots = new int[256];

        /// <summary>本次绘制用到的常驻材质槽号（UBO 扩容会让旧内容作废，需要重传这些槽）。</summary>
        private readonly List<int> _usedMaterialSlots = new();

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

            // 逐物体 / 逐材质常量 UBO：绑定点由 GLSL ES 3.00 的 glUniformBlockBinding 显式指定，对齐由应用器按运行时值处理。
            UniformBufferApplier.ConfigureBlock(PerDrawBlockName, PerDrawBindingPoint, InitialCapacity * _stride);
            if (MaterialBlockLayout != null)
            {
                UniformBufferApplier.ConfigureBlock(
                    PerMaterialBlockName, PerMaterialBindingPoint, _materialStride * _materialSlotCapacity);
            }

            PrintTool.Log($"[WebGL_ShaderProgram_2D_Urp] block: perDraw={PerDrawBlockName}@{PerDrawBindingPoint} " +
                          $"perMaterial={(MaterialBlockLayout != null ? $"{MaterialBlockLayout.BlockName}({MaterialBlockLayout.SizeInBytes}B)" : "无")} | " +
                          $"offsetAlignment={alignment} → perDraw 每条占位 {_stride} 字节（有效 {UrpDrawData.SizeInBytes} 字节）" +
                          $" / perMaterial 每材质常驻槽 {_materialStride} 字节（初始 {InitialMaterialSlots} 槽，按材质数翻倍扩容）+ 逐笔覆盖槽按需分配 | capacity={InitialCapacity}");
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
                EnsureMaterialCapacity(slot + 1);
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

        /// <summary>把材质 UBO 容量扩到至少 <paramref name="neededSlots"/> 个槽（翻倍扩容）。扩容会重建 UBO、旧内容作废，由槽位镜像驱动自动重传。</summary>
        private void EnsureMaterialCapacity(int neededSlots)
        {
            if (neededSlots <= _materialSlotCapacity)
            {
                return;
            }
            int newCapacity = _materialSlotCapacity;
            while (newCapacity < neededSlots)
            {
                newCapacity *= 2;
            }
            UniformBufferApplier.ConfigureBlock(PerMaterialBlockName, PerMaterialBindingPoint, newCapacity * _materialStride);
            _materialSlotCapacity = newCapacity;
        }

        public override void Draw2D_URP(
            AlignmentBufferList<UrpDrawData> draws,
            ShaderProperties[] materialProperties,
            int count)
        {
            if (count <= 0) return;

            // 逐帧矩阵 / 贴图与 UnityPerMaterial 常驻槽已由 ApplyShaderUniformBuffer 下发；
            // 这里只整段上传 UnityPerDraw（逐物体变换 / UV / 颜色）。
            UploadPerDraw(draws, count);

            WebGL_SharedVAOSet.Bind(_vao);

            int perDrawHandle = UniformBufferApplier.GetBufferHandle(PerDrawBlockName);
            int perMaterialHandle = MaterialBlockLayout != null
                ? UniformBufferApplier.GetBufferHandle(PerMaterialBlockName)
                : 0;

            // 预扫描：给每个物体定材质槽（各材质自己的常驻槽，或共用临时覆盖槽），必要时扩容。
            if (MaterialBlockLayout != null)
            {
                PrepareMaterialSlots(materialProperties, count);
            }

            int overrideSlot = MaterialBlockLayout != null ? _materialSlotProperties.Count : -1;
            int boundMaterialSlot = -1;
            ShaderProperties? uploadedOverride = null;
            for (int i = 0; i < count; i++)
            {
                // 【核心】换物体 = 只换 UnityPerDraw 的一段动态偏移：不上传数据、不设 uniform、不切程序。
                JSBind_WEBGL20.BindBufferRange(
                    JSBind_WEBGL20.UNIFORM_BUFFER,
                    PerDrawBindingPoint,
                    perDrawHandle,
                    i * draws.Stride,
                    draws.Stride);

                if (MaterialBlockLayout != null)
                {
                    int slot = _objectSlots[i];
                    if (slot < 0)
                    {
                        // 逐笔 MaterialPropertyBlock（踢出 SRP Batcher）：所有块共用槽 M、同一块缓冲区，
                        // 换块（与上次上传的不是同一个合并对象）就把新块内容上传到该槽一次。
                        ShaderProperties block = materialProperties[i];
                        if (!ReferenceEquals(block, uploadedOverride))
                        {
                            UniformBufferApplier.UploadPropertiesToSlot(
                                block, MaterialBlockLayout, overrideSlot, _materialStride);
                            uploadedOverride = block;
                        }
                        slot = overrideSlot;
                    }
                    if (slot != boundMaterialSlot)
                    {
                        // 切到该物体所属的材质槽：常驻材质槽（0..M-1）或共用覆盖槽 M。
                        JSBind_WEBGL20.BindBufferRange(
                            JSBind_WEBGL20.UNIFORM_BUFFER,
                            PerMaterialBindingPoint,
                            perMaterialHandle,
                            slot * _materialStride,
                            _materialStride);
                        boundMaterialSlot = slot;
                    }
                }

                _vao.DrawQuad();
            }
        }

        /// <summary>
        /// 预扫描本段物体：给每个物体定材质槽并处理 UBO 扩容。
        /// <para>
        /// 槽位布局：0..M-1 是场景里所有 URP 材质的常驻槽（一材质一槽，跨批跨帧保留）；
        /// 槽 M 是本次绘制内所有逐笔覆盖块共用的临时覆盖槽（带逐笔 <see cref="ShaderPropertyBlock"/>
        /// 且改写了 <c>UnityPerMaterial</c> 的物体，绘制到它时才把块内容上传到这个共用槽）。
        /// </para>
        /// </summary>
        private void PrepareMaterialSlots(ShaderProperties[] materialProperties, int count)
        {
            if (_objectSlots.Length < count)
            {
                Array.Resize(ref _objectSlots, Math.Max(count, _objectSlots.Length * 2));
            }

            ShaderUniformBlockLayout layout = MaterialBlockLayout!;
            ShaderProperties? defaults = _materialDefaults;
            _mergedSlots.Clear();
            _usedMaterialSlots.Clear();

            int defaultSlot = defaults != null ? GetOrAllocateMaterialSlot(defaults) : -1;
            bool anyOverride = false;
            for (int i = 0; i < count; i++)
            {
                ShaderProperties merged = materialProperties[i];

                // 材质默认属性（无逐笔块，或块没有改数值）：直接用该材质自己的常驻槽。
                if (_materialSlots.TryGetValue(merged, out int materialSlot))
                {
                    _objectSlots[i] = materialSlot;
                    TrackUsedMaterialSlot(materialSlot);
                    continue;
                }
                if (_mergedSlots.TryGetValue(merged, out int cachedSlot))
                {
                    _objectSlots[i] = cachedSlot;
                    if (cachedSlot >= 0) TrackUsedMaterialSlot(cachedSlot);
                    continue;
                }
                if (defaults == null || !HasMaterialOverride(merged))
                {
                    int fallback = defaultSlot >= 0 ? defaultSlot : 0;
                    _mergedSlots.Add(merged, fallback);
                    _objectSlots[i] = fallback;
                    TrackUsedMaterialSlot(fallback);
                    continue;
                }

                // 逐笔覆盖：统一用共用的临时覆盖槽（-1 哨兵，绘制时解析成槽 M）。
                _mergedSlots.Add(merged, -1);
                _objectSlots[i] = -1;
                anyOverride = true;
            }

            int neededSlots = _materialSlotProperties.Count + (anyOverride ? 1 : 0);
            if (neededSlots > _materialSlotCapacity)
            {
                EnsureMaterialCapacity(neededSlots);
                // 扩容重建了 UBO：本批用到的常驻材质槽旧内容已作废，先重传一次（镜像已清空，会真正上传）。
                for (int k = 0; k < _usedMaterialSlots.Count; k++)
                {
                    int materialSlot = _usedMaterialSlots[k];
                    UniformBufferApplier.UploadPropertiesToSlot(
                        _materialSlotProperties[materialSlot], layout, materialSlot, _materialStride);
                }
            }
        }

        private void TrackUsedMaterialSlot(int slot)
        {
            if (!_usedMaterialSlots.Contains(slot))
            {
                _usedMaterialSlots.Add(slot);
            }
        }

        /// <summary>上传整段逐物体常量：<see cref="AlignmentBufferList{UrpDrawData}"/> 已按动态步长排好每条指针槽位，一次上传即可。</summary>
        private void UploadPerDraw(AlignmentBufferList<UrpDrawData> draws, int count)
        {
            UniformBufferApplier.ApplySpan(PerDrawBlockName, PerDrawBindingPoint, draws.AsSpan(count));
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
