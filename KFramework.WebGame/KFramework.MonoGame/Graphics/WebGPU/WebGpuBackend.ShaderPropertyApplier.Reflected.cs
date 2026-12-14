using System.Numerics;
using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGPU 后端 —— 反射布局的材质属性应用器（只服务 <see cref="WebGPU_ShaderProgram_2D_Custom"/>）。
    /// <para>
    /// 手动固定布局在 <c>WebGpuBackend.ShaderPropertyApplier.Manual.cs</c>；本文件不依赖
    /// <c>FrameUniformMaterial</c> / <c>UniformLayout</c>，字段偏移与大小全部来自 TS 对 WGSL 的反射结果。
    /// </para>
    /// </summary>
    internal sealed partial class WebGpuBackend
    {
        /// <summary>
        /// 自定义 WGSL 的反射 uniform 布局：字段偏移与总大小完全来自 TS 对 WGSL 的反射结果。
        /// </summary>
        internal sealed class ReflectedUniformLayout
        {
            internal readonly struct Field
            {
                internal readonly string Name;
                internal readonly int Offset;
                internal readonly int Size;
                internal readonly string Kind;

                internal Field(string name, int offset, int size, string kind)
                {
                    Name = name;
                    Offset = offset;
                    Size = size;
                    Kind = kind;
                }
            }

            private readonly Dictionary<string, Field> _fields;
            private readonly int _projectionOffset;

            /// <summary>反射得到的 uniform 结构体总字节数（绑定组与写入都按它来）。</summary>
            internal int Size { get; }

            private ReflectedUniformLayout(Dictionary<string, Field> fields, int size, int projectionOffset)
            {
                _fields = fields;
                Size = size;
                _projectionOffset = projectionOffset;
            }

            /// <summary>
            /// 从 shader module 的 WGSL 反射结果构建布局。使用 <c>@group(0) @binding(0)</c> 的 uniform 变量。
            /// </summary>
            internal static ReflectedUniformLayout FromShaderModule(int _jsHandle_shaderModule)
            {
                string json = JSBind_WebGPU.GetShaderReflection(_jsHandle_shaderModule);
                WebGpuShaderReflectionDescriptor? reflection = JsonTool.FromJson(json, AppJsonContext.Default.WebGpuShaderReflectionDescriptor);
                if (reflection?.Uniforms is null)
                {
                    throw new InvalidOperationException("[webgpu] 自定义 WGSL 反射结果为空。");
                }

                WebGpuUniformDescriptor? uniform = null;
                foreach (WebGpuUniformDescriptor candidate in reflection.Uniforms)
                {
                    if (candidate is not null && candidate.Group == 0 && candidate.Binding == 0)
                    {
                        uniform = candidate;
                        break;
                    }
                }
                if (uniform is null)
                {
                    throw new InvalidOperationException(
                        "[webgpu] 自定义 WGSL 缺少 @group(0) @binding(0) var<uniform> 声明（标准 FrameUniform 契约）。");
                }
                if (uniform.Size <= 0 || uniform.Size > UniformSlotStride)
                {
                    throw new InvalidOperationException(
                        $"[webgpu] 自定义 WGSL uniform 大小 {uniform.Size} 超出单槽容量 {UniformSlotStride}。");
                }
                if (uniform.Fields is null || uniform.Fields.Length == 0)
                {
                    throw new InvalidOperationException("[webgpu] 自定义 WGSL uniform 反射不到任何字段。");
                }

                var fields = new Dictionary<string, Field>(StringComparer.Ordinal);
                foreach (WebGpuUniformFieldDescriptor reflected in uniform.Fields)
                {
                    if (reflected is null || string.IsNullOrEmpty(reflected.Name)) continue;
                    if (reflected.Offset < 0 || reflected.Size < 0 || reflected.Offset + reflected.Size > uniform.Size)
                    {
                        throw new InvalidOperationException(
                            $"[webgpu] 自定义 WGSL uniform 字段 {reflected.Name} 的反射范围越界" +
                            $"（offset={reflected.Offset}, size={reflected.Size}, total={uniform.Size}）。");
                    }
                    fields[reflected.Name] = new Field(reflected.Name, reflected.Offset, reflected.Size, reflected.Kind ?? string.Empty);
                }

                if (!fields.TryGetValue("proj", out Field proj) || proj.Size < 64 || proj.Kind != "mat4")
                {
                    throw new InvalidOperationException(
                        "[webgpu] 自定义 WGSL uniform 结构缺少 mat4 字段 proj（顶点着色器需要它接收投影矩阵）。");
                }

                return new ReflectedUniformLayout(fields, uniform.Size, proj.Offset);
            }

            /// <summary>
            /// 查属性名对应的 WGSL 成员：先按原名精确匹配（WGSL 里可直接写 uTint 这类字段），
            /// 再按内置约定把 C# 的 uXxx 映射到 camelCase 成员（uUvMatrix → uvMatrix）。
            /// </summary>
            internal bool TryGetField(string propertyName, out Field field)
            {
                if (_fields.TryGetValue(propertyName, out field)) return true;
                if (propertyName.Length > 1 && propertyName[0] == 'u' && char.IsUpper(propertyName[1]))
                {
                    string camel = char.ToLowerInvariant(propertyName[1]) + propertyName.Substring(2);
                    if (_fields.TryGetValue(camel, out field)) return true;
                }
                field = default;
                return false;
            }

            /// <summary>
            /// 按反射字段名写入默认值：投影矩阵来自入参；uvMatrix = 单位矩阵、tint = 全 1、pulse = 1，其余清零。
            /// 只处理当前着色器实际声明了对应字段的属性。
            /// </summary>
            internal void WriteDefaults(Span<byte> bytes, in Matrix4x4 projection)
            {
                bytes.Clear();

                Matrix4x4 proj = projection;
                proj.GetSpan().CopyTo(bytes.Slice(_projectionOffset, 64));

                if (TryGetField("uUvMatrix", out Field uvMatrix) && uvMatrix.Kind == "mat4" && uvMatrix.Size == 64)
                {
                    Matrix4x4 identity = Matrix4x4.Identity;
                    identity.GetSpan().CopyTo(bytes.Slice(uvMatrix.Offset, 64));
                }
                if (TryGetField("uTint", out Field tint) && tint.Kind == "vec4" && tint.Size == 16)
                {
                    Vector4 one = Vector4.One;
                    MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref one, 1)).CopyTo(bytes.Slice(tint.Offset, 16));
                }
                if (TryGetField("uPulse", out Field pulse) && pulse.Kind == "f32" && pulse.Size == 4)
                {
                    float one = 1f;
                    MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref one, 1)).CopyTo(bytes.Slice(pulse.Offset, 4));
                }
            }
        }

        /// <summary>
        /// 反射路径的属性应用器：数值属性按 <see cref="ReflectedUniformLayout"/> 的字段偏移写入当前 uniform 槽；
        /// 贴图属性仍按 <c>_MainTex</c> / <c>uMask</c> 记录到后端供绑定组使用。
        /// </summary>
        internal sealed class ReflectedShaderPropertyApplier
        {
            private readonly WebGpuBackend _backend;
            private readonly ReflectedUniformLayout _layout;
            private int _uniformSlot;

            internal ReflectedShaderPropertyApplier(WebGpuBackend backend, ReflectedUniformLayout layout)
            {
                _backend = backend ?? throw new ArgumentNullException(nameof(backend));
                _layout = layout ?? throw new ArgumentNullException(nameof(layout));
            }

            internal void SetCurrentSlot(int uniformSlot)
            {
                _uniformSlot = uniformSlot;
            }

            internal void ApplyProperties(ShaderProperties? source, SamplerState fallbackSampler)
            {
                if (source is null || source.IsEmpty) return;

                foreach (KeyValuePair<string, ShaderProperty> pair in source.Properties)
                {
                    ShaderProperty property = pair.Value;
                    int offset = 0;
                    ReflectedUniformLayout.Field field = default;
                    if (property.Type != ShaderPropertyType.Texture)
                    {
                        if (!_layout.TryGetField(pair.Key, out field)) continue;
                        offset = _uniformSlot * UniformSlotStride + field.Offset;
                    }

                    switch (property.Type)
                    {
                        case ShaderPropertyType.Texture:
                            _backend.BindTextureProperty(pair.Key, property.Texture);
                            break;
                        case ShaderPropertyType.Float:
                            if (field.Size >= 4) WriteFloat(offset, property.Float);
                            break;
                        case ShaderPropertyType.Int:
                            if (field.Size >= 4) WriteInt(offset, property.Int);
                            break;
                        case ShaderPropertyType.Vector:
                        case ShaderPropertyType.Color:
                            if (field.Size >= 8) WriteVector(offset, property.Vector, Math.Min(field.Size, 16));
                            break;
                        case ShaderPropertyType.Matrix:
                            if (field.Size >= 64) WriteMatrix(offset, property.Matrix);
                            break;
                        default:
                            break;
                    }
                }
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

            private void WriteVector(int offset, Vector4 value, int byteCount)
            {
                Vector4 v = value;
                Write(offset, MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref v, 1)).Slice(0, byteCount));
            }

            private void WriteMatrix(int offset, Matrix4x4 value)
            {
                Matrix4x4 m = value;
                Write(offset, m.GetSpan());
            }

            private void Write(int offset, Span<byte> bytes)
                => JSBind_WebGPU.WriteBuffer(_backend._jsHandle_uniformBuffer, offset, bytes);
        }
    }
}
