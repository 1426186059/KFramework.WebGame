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
    /// 逐笔 <see cref="ShaderPropertyBlock"/> 对应 Unity 的 <c>MaterialPropertyBlock</c>：
    /// Unity 中它会让该物体<b>踢出 SRP Batcher</b>。这里同样处理——带逐笔覆盖的物体改绑材质 UBO 的覆盖槽
    /// （槽 1 起，批内相同覆盖内容去重共用同一槽位、每份内容只上传一次），常驻材质仍在槽 0；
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
    internal sealed class WebGL_ShaderProgram_2D_Urp_Unity : WebGLShaderProgramBase
    {
        /// <summary>逐物体常量块的绑定点（顶点着色器里的 <c>UnityPerDraw</c>）。</summary>
        private const int PerDrawBindingPoint = 0;

        /// <summary>逐材质常量块的绑定点（片元着色器里的 <c>UnityPerMaterial</c>）。</summary>
        private const int PerMaterialBindingPoint = 1;

        private const string PerDrawBlockName = "UnityPerDraw";
        private const string PerMaterialBlockName = "UnityPerMaterial";

        /// <summary>逐物体缓冲的初始容量（不够会自动增长，故只是个起步值）。</summary>
        private const int InitialCapacity = 256;

        /// <summary>材质 UBO 初始槽数：槽 0 常驻材质；槽 1 起预留给逐笔 MaterialPropertyBlock 覆盖，按需扩容。</summary>
        private const int MaterialSlotCount = 2;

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

        /// <summary>本段材质的默认属性（<see cref="Material.Effect"/>），用来判定逐笔块是否踢出 SRP Batcher。</summary>
        private ShaderProperties? _materialDefaults;

        /// <summary>材质 UBO 已分配的槽位容量（含槽 0 常驻材质）。</summary>
        private int _materialSlotCapacity = MaterialSlotCount;

        /// <summary>本次绘制内按「合并属性对象引用」复用覆盖槽：同一块被多个物体共用时只打包上传一次（0 = 无覆盖）。</summary>
        private readonly Dictionary<ShaderProperties, int> _overrideSlots = new(ReferenceEqualityComparer.Instance);

        /// <summary>逐物体对应的材质槽号（0 = 常驻材质槽；&gt;0 = 覆盖槽），复用数组。</summary>
        private int[] _objectSlots = new int[256];

        internal WebGL_ShaderProgram_2D_Urp_Unity(WebGl20Backend backend, string? fragmentSource)
            : base(backend, VertexSource,
                   string.IsNullOrWhiteSpace(fragmentSource) ? DefaultFragmentSource : fragmentSource!,
                   "URP 着色器")
        {
            if (Unsafe.SizeOf<UrpDrawData>() != UrpDrawData.SizeInBytes)
            {
                throw new InvalidOperationException(
                    $"UrpDrawData 实际大小 {Unsafe.SizeOf<UrpDrawData>()} 与声明的 {UrpDrawData.SizeInBytes} 不一致，std140 布局会错位。");
            }
            _vao = WebGL_SharedVAOSet.Get2DURP();
            _stride = backend.GetUrpDrawDataStride();
            int alignment = backend.GetUniformBufferOffsetAlignment();
            // 材质块不存在时 _materialStride = 0：着色器没有 UnityPerMaterial，绘制循环就只绑 UnityPerDraw。
            _materialStride = MaterialBlockLayout != null
                ? WebGL_ShaderFunc.AlignUp(MaterialBlockLayout.SizeInBytes, alignment)
                : 0;

            // 逐物体 / 逐材质常量 UBO：绑定点由 GLSL ES 3.00 的 glUniformBlockBinding 显式指定，对齐由应用器按运行时值处理。
            UniformBufferApplier.ConfigureBlock(PerDrawBlockName, PerDrawBindingPoint, InitialCapacity * _stride);
            if (MaterialBlockLayout != null)
            {
                UniformBufferApplier.ConfigureBlock(
                    PerMaterialBlockName, PerMaterialBindingPoint, _materialStride * MaterialSlotCount);
            }

            PrintTool.Log($"[WebGL_ShaderProgram_2D_Urp_Unity] block: perDraw={PerDrawBlockName}@{PerDrawBindingPoint} " +
                          $"perMaterial={(MaterialBlockLayout != null ? $"{MaterialBlockLayout.BlockName}({MaterialBlockLayout.SizeInBytes}B)" : "无")} | " +
                          $"offsetAlignment={alignment} → perDraw 每条占位 {_stride} 字节（有效 {UrpDrawData.SizeInBytes} 字节）" +
                          $" / perMaterial 常驻槽 {_materialStride} 字节 + 覆盖槽按需扩容 | capacity={InitialCapacity}");
        }

        /// <summary>
        /// 材质级入口：普通 uniform 交给基类，<c>UnityPerMaterial</c> 按材质默认值写入常驻槽 0（值不变零上传）。
        /// 绘制循环不再逐物体重绑或重传材质常量。
        /// </summary>
        public override void ApplyShaderUniformBuffer(
            Texture2D mainTexture,
            in Matrix4x4 mvpMatrix,
            Material material,
            ShaderProperties mMaterialShaderProperties,
            ShaderProperties? overrideblock)
        {
            base.ApplyShaderUniformBuffer(mainTexture, mvpMatrix, material, mMaterialShaderProperties, overrideblock);
            _materialDefaults = mMaterialShaderProperties;
            if (MaterialBlockLayout != null)
            {
                UniformBufferApplier.ApplyPropertiesToSlot(
                    mMaterialShaderProperties, MaterialBlockLayout, PerMaterialBindingPoint, 0, _materialStride);
            }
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

            // 带逐笔 MaterialPropertyBlock 的物体：先把批内不同的覆盖内容去重打包进材质 UBO 覆盖槽并各上传一次，
            // 绘制循环里只按槽位绑区间（对齐 Unity：这类物体踢出 SRP Batcher 走逐物体覆盖，但不逐物体重传/分配）。
            if (MaterialBlockLayout != null)
            {
                PrepareMaterialSlots(materialProperties, count);
            }

            int boundMaterialSlot = 0;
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
                    if (slot != boundMaterialSlot)
                    {
                        // 覆盖槽（槽 1 起）或回到材质常驻槽 0。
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
        /// 预扫描本段物体：把逐笔覆盖按合并属性对象引用去分成材质 UBO 的覆盖槽（槽 1 起），
        /// 每份不同内容只打包上传一次；同一 <see cref="ShaderPropertyBlock"/> 被多个物体共用时它们共享同一槽位。
        /// 无覆盖的物体槽号为 0（材质常驻槽）。
        /// </summary>
        private void PrepareMaterialSlots(ShaderProperties[] materialProperties, int count)
        {
            if (_objectSlots.Length < count)
            {
                Array.Resize(ref _objectSlots, Math.Max(count, _objectSlots.Length * 2));
            }

            ShaderUniformBlockLayout layout = MaterialBlockLayout!;
            ShaderProperties? defaults = _materialDefaults;
            _overrideSlots.Clear();

            int slotCount = 0;
            for (int i = 0; i < count; i++)
            {
                ShaderProperties merged = materialProperties[i];
                if (defaults == null || ReferenceEquals(merged, defaults))
                {
                    _objectSlots[i] = 0;
                    continue;
                }
                if (_overrideSlots.TryGetValue(merged, out int slot))
                {
                    _objectSlots[i] = slot;
                    continue;
                }
                if (!HasMaterialOverride(merged))
                {
                    _overrideSlots.Add(merged, 0);
                    _objectSlots[i] = 0;
                    continue;
                }
                slot = ++slotCount;
                _overrideSlots.Add(merged, slot);
                _objectSlots[i] = slot;
            }

            if (slotCount == 0)
            {
                return;
            }

            int neededSlots = slotCount + 1;   // 槽 0 是常驻材质
            if (neededSlots > _materialSlotCapacity)
            {
                int newCapacity = _materialSlotCapacity;
                while (newCapacity < neededSlots)
                {
                    newCapacity *= 2;
                }
                UniformBufferApplier.ConfigureBlock(PerMaterialBlockName, PerMaterialBindingPoint,
                                                    newCapacity * _materialStride);
                _materialSlotCapacity = newCapacity;
                // 扩容会重新分配 UBO（原内容丢弃），槽 0 的常驻材质要重传一次。
                if (defaults != null)
                {
                    UniformBufferApplier.ApplyPropertiesToSlot(defaults, layout, PerMaterialBindingPoint, 0, _materialStride);
                }
            }

            foreach (KeyValuePair<ShaderProperties, int> pair in _overrideSlots)
            {
                if (pair.Value > 0)
                {
                    UniformBufferApplier.UploadPropertiesToSlot(pair.Key, layout, pair.Value, _materialStride);
                }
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
