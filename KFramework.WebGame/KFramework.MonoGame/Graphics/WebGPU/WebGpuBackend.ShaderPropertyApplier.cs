using System.Numerics;
using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGPU 后端 —— 通用材质属性应用器（照 WebGL2 的 <see cref="WebGl20Backend.ShaderPropertyApplier"/> 移植）。
    /// <para>
    /// WebGPU 没有 <c>getUniformLocation</c>：管线布局从 WGSL 推导，uniform 成员偏移由着色器声明决定。
    /// 因此这里把「属性名 → 偏移」固化在后端布局里（与内置 WGSL 的 <c>FrameUniform</c> 一一对应），
    /// 着色器里没有声明的属性同样被忽略（同 WebGL / Unity 行为）。
    /// </para>
    /// <para>
    /// 数值属性写进当前 uniform 槽（投影矩阵之后的 112 字节区域）；纹理属性不占这段字节，
    /// 而是记录成后端绑定纹理，建 bind group 时作为额外 binding 下发。
    /// </para>
    /// </summary>
    internal sealed partial class WebGpuBackend
    {
        /// <summary>投影矩阵 mat4x4&lt;f32&gt; 的字节数。</summary>
        internal const int UniformTransformSizeInBytes = 64;

        /// <summary>材质属性区大小（见 <see cref="FrameUniformMaterial"/> 布局）。</summary>
        internal const int UniformMaterialSizeInBytes = 112;

        /// <summary>绑定组一次要暴露的 uniform 总字节数：投影 + 材质属性。</summary>
        internal const int FrameUniformSizeInBytes = UniformTransformSizeInBytes + UniformMaterialSizeInBytes;

        /// <summary>
        /// 与 WGSL <c>FrameUniform</c> 投影之后的部分逐字段对齐：mat4(64) + vec4(16) + vec4(16)
        /// + f32(4) + i32(4) + f32(4) + pad(4) = 112 字节。
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct FrameUniformMaterial
        {
            public Matrix4x4 UvMatrix;
            public Vector4 Params;
            public Vector4 Tint;
            public float Pulse;
            public int Orientation;
            public float Time;
            private float _padding;

            /// <summary>中性值：未设置任何材质属性时，默认精灵绘制结果与移植前逐像素一致。</summary>
            internal static FrameUniformMaterial Neutral
            {
                get
                {
                    return new FrameUniformMaterial
                    {
                        UvMatrix = Matrix4x4.Identity,
                        Params = Vector4.Zero,
                        Tint = Vector4.One,
                        Pulse = 1f,
                        Orientation = 0,
                        Time = 0f,
                        _padding = 0f,
                    };
                }
            }
        }

        /// <summary>
        /// WebGPU 通用材质属性应用器：把 <see cref="ShaderProperties"/>（Effect 默认值 / Block 覆盖值）
        /// 写进当前 uniform 槽，或把纹理属性记到后端供 bind group 使用。
        /// </summary>
        internal sealed class ShaderPropertyApplier
        {
            private readonly WebGpuBackend _backend;
            private int _uniformSlot;

            /// <summary>属性名 →（材质区内的字节偏移，声明类型）；名字照 WebGL 测试着色器。</summary>
            private static readonly Dictionary<string, (int Offset, ShaderPropertyType Type)> UniformLayout =
                new(StringComparer.Ordinal)
                {
                    { "uUvMatrix", (0, ShaderPropertyType.Matrix) },
                    { "uParams", (64, ShaderPropertyType.Vector) },
                    { "uTint", (80, ShaderPropertyType.Vector) },
                    { "uPulse", (96, ShaderPropertyType.Float) },
                    { "uOrientation", (100, ShaderPropertyType.Int) },
                    { "uTime", (104, ShaderPropertyType.Float) },
                };

            private const string MaskTexturePropertyName = "uMask";

            internal ShaderPropertyApplier(WebGpuBackend backend)
            {
                _backend = backend ?? throw new ArgumentNullException(nameof(backend));
            }

            /// <summary>绑定本次 Apply 使用的 uniform 槽号。</summary>
            internal void SetCurrentSlot(int uniformSlot)
            {
                _uniformSlot = uniformSlot;
            }

            /// <summary>
            /// 应用一份属性表：Effect 先写、Block 后覆盖（同名以块为准）。着色器里没有的属性忽略。
            /// <paramref name="fallbackSampler"/> 由后端全局采样器承接（纹理自身 ImportSetting.Sampler 仍优先）。
            /// </summary>
            internal void ApplyProperties(ShaderProperties? source, SamplerState fallbackSampler)
            {
                if (source is null || source.IsEmpty) return;

                foreach (KeyValuePair<string, ShaderProperty> pair in source.Properties)
                {
                    if (pair.Key == ShaderProperties.DefaultMainTextureName)
                    {
                        if (pair.Value.Type == ShaderPropertyType.Texture && pair.Value.Texture is not null)
                        {
                            _backend.BindTexture(pair.Value.Texture);
                        }
                        continue;
                    }
                    if (pair.Key == MaskTexturePropertyName)
                    {
                        if (pair.Value.Type == ShaderPropertyType.Texture)
                        {
                            _backend.BindMaskTexture(pair.Value.Texture);
                        }
                        continue;
                    }
                    if (!UniformLayout.TryGetValue(pair.Key, out (int Offset, ShaderPropertyType Type) slot)) continue;

                    int offset = _uniformSlot * WebGpuBackend.UniformSlotStride
                                 + UniformTransformSizeInBytes + slot.Offset;
                    switch (pair.Value.Type)
                    {
                        case ShaderPropertyType.Float:
                            WriteFloat(offset, pair.Value.Float);
                            break;
                        case ShaderPropertyType.Int:
                            WriteInt(offset, pair.Value.Int);
                            break;
                        case ShaderPropertyType.Vector:
                        case ShaderPropertyType.Color:
                            WriteVector(offset, pair.Value.Vector);
                            break;
                        case ShaderPropertyType.Matrix:
                            WriteMatrix(offset, pair.Value.Matrix);
                            break;
                        default:
                            // Texture 属性只认 _MainTex / uMask，其余纹理属性没有对应 binding。
                            break;
                    }
                }
            }

            /// <summary>应用主贴图（_MainTex）：逐贴图 sampler 优先级由后端 ResolveSampler 统一处理。</summary>
            internal void ApplyMainTexture(Texture2D texture, SamplerState fallbackSampler)
            {
                _backend.BindTexture(texture);
            }

            private void WriteFloat(int offset, float value)
            {
                float v = value;
                Write(offset, MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref v, 1)));
            }

            private void WriteInt(int offset, int value)
            {
                int v = value;
                Write(offset, MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref v, 1)));
            }

            private void WriteVector(int offset, Vector4 value)
            {
                Vector4 v = value;
                Write(offset, MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref v, 1)));
            }

            private void WriteMatrix(int offset, Matrix4x4 value)
            {
                Matrix4x4 m = value;
                Write(offset, m.GetSpan());
            }

            private void Write(int offset, Span<byte> bytes)
                => JSBind_WebGPU.WriteBuffer(_backend._jsHandle_uniformBuffer, offset, bytes);
        }

        /// <summary>给新分配的 uniform 槽写入中性材质属性，避免着色器读到上一帧残留值。</summary>
        internal void WriteMaterialDefaults(int uniformSlot)
        {
            FrameUniformMaterial defaults = FrameUniformMaterial.Neutral;
            int offset = uniformSlot * UniformSlotStride + UniformTransformSizeInBytes;
            JSBind_WebGPU.WriteBuffer(_jsHandle_uniformBuffer, offset,
                MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref defaults, 1)));
        }
    }
}
