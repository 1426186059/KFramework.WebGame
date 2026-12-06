using System.Buffers.Binary;
using System.Numerics;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL2 后端 —— 通用材质属性应用器（所有 WebGL shader program 共用）。
    /// </summary>
    internal sealed partial class WebGl20Backend
    {
        /// <summary>
        /// WebGL2 通用材质属性应用器：把 <see cref="ShaderProperties"/>（Effect 默认值 / Block 覆盖值）
        /// 里的任意属性映射到某个具体 program 的 uniform。所有 WebGL shader 共用这同一套实现。
        /// <para>
        /// 每个 program 持有一个实例 —— uniform location 是 program 相关的，不能跨 program 共享。
        /// 属性名 → uniform location 缓存（着色器里没有就缓存 0，之后一直跳过）；
        /// 贴图属性名 → 纹理单元缓存（主贴图 _MainTex 与材质贴图共用同一个分配器，都按属性名分配）。
        /// </para>
        /// </summary>
        internal sealed class ShaderPropertyApplier
        {
            private readonly int _jsHandle_program;
            private readonly Dictionary<string, int> _UniformLocationsDic = new(StringComparer.Ordinal);
            private readonly Dictionary<string, int> _textureUnits = new(StringComparer.Ordinal);
            private readonly byte[] _matrixBuffer = new byte[16 * sizeof(float)];

            /// <summary>WebGL2 保证 ≥ 16 个片元纹理单元，留一个余量防越界。</summary>
            private const int MaxTextureUnits = 16;
            private const int FirstTextureUnit = 0;
            private int _nextTextureUnit = FirstTextureUnit;

            internal ShaderPropertyApplier(int _jsHandle_program)
            {
                this._jsHandle_program = _jsHandle_program;
            }

            /// <summary>
            /// 应用一份属性表：先 Effect 默认值、后 Block 覆盖值（同名以块为准）。
            /// 着色器里不存在的属性会被忽略（同 Unity），shader 只需要声明自己用到的 uniform。
            /// </summary>
            internal void ApplyProperties(ShaderProperties source, SamplerState sampler)
            {
                IReadOnlyDictionary<string, ShaderProperty> properties = source.Properties;
                if (properties.Count == 0) return;

                foreach (KeyValuePair<string, ShaderProperty> pair in properties)
                {
                    int _jsHandle_location = GetUniformLocation(pair.Key);
                    if (_jsHandle_location == 0) continue;

                    ShaderProperty property = pair.Value;
                    switch (property.Type)
                    {
                        case ShaderPropertyType.Int:
                            JSBind_WEBGL20.Uniform1i(_jsHandle_location, property.Int);
                            break;
                        case ShaderPropertyType.Vector:
                        case ShaderPropertyType.Color:
                            JSBind_WEBGL20.Uniform4f(_jsHandle_location, property.Vector.X, property.Vector.Y, property.Vector.Z, property.Vector.W);
                            break;
                        case ShaderPropertyType.Matrix:
                            WriteMeshMatrix(property.Matrix, _matrixBuffer);
                            JSBind_WEBGL20.UniformMatrix4fv(_jsHandle_location, 0, _matrixBuffer);
                            break;
                        case ShaderPropertyType.Texture:
                            BindTexture(_jsHandle_location, GetTextureUnit(pair.Key), sampler, property.Texture);
                            break;
                        default:
                            JSBind_WEBGL20.Uniform1f(_jsHandle_location, property.Float);
                            break;
                    }
                }
            }

            /// <summary>
            /// 应用主贴图（_MainTex）：与材质贴图走同一个分配器；逐贴图采样器优先，未指定时用调用方给的回退采样器。
            /// 采样参数写在纹理对象上（WebGL2 无独立 sampler），同一张纹理 + 同一采样器只发一次。
            /// </summary>
            internal void ApplyMainTexture(Texture2D texture, SamplerState sampler)
            {
                int _jsHandle_location = GetUniformLocation(ShaderProperties.DefaultMainTextureName);
                if (_jsHandle_location == 0) return;
                BindTexture(_jsHandle_location, GetTextureUnit(ShaderProperties.DefaultMainTextureName), sampler, texture);
            }

            /// <summary>写矩阵型 uniform（uProjection / uMVP 等），与材质属性共用暂存缓冲。</summary>
            internal void SetMatrix(string name, in Matrix4x4 value)
            {
                int _jsHandle_location = GetUniformLocation(name);
                if (_jsHandle_location == 0) return;
                WriteMeshMatrix(value, _matrixBuffer);
                JSBind_WEBGL20.UniformMatrix4fv(_jsHandle_location, 0, _matrixBuffer);
            }

            /// <summary>取属性的 uniform location（首次查询后缓存；着色器里没有则缓存 0 并一直跳过）。</summary>
            private int GetUniformLocation(string name)
            {
                if (_UniformLocationsDic.TryGetValue(name, out int _jsHandle_cached)) return _jsHandle_cached;
                int _jsHandle_location = JSBind_WEBGL20.GetUniformLocation(_jsHandle_program, name);
                _UniformLocationsDic[name] = _jsHandle_location;
                return _jsHandle_location;
            }

            /// <summary>按属性名取（或分配）贴图单元；同名恒定，Effect 与 Block 覆盖同一单元，主贴图与材质贴图一视同仁。</summary>
            private int GetTextureUnit(string name)
            {
                if (_textureUnits.TryGetValue(name, out int unit)) return unit;
                if (_nextTextureUnit >= MaxTextureUnits)
                    throw new InvalidOperationException($"[webgl20] 材质贴图属性过多（> {MaxTextureUnits} 张），已耗尽纹理单元。");
                unit = _nextTextureUnit++;
                _textureUnits.Add(name, unit);
                return unit;
            }

            /// <summary>
            /// 把纹理绑到指定单元并把单元号写进 sampler uniform；单元号由 GetTextureUnit 按属性名分配。
            /// null = 解绑该单元（不清空会采到上一帧残留纹理）；非 null 时逐贴图 ImportSetting.Sampler 优先，
            /// 采样参数写在纹理对象上（WebGL2 无独立 sampler），同一张纹理 + 同一采样器只发一次。
            /// </summary>
            private void BindTexture(int _jsHandle_location, int unit, SamplerState sampler, Texture2D? texture)
            {
                JSBind_WEBGL20.ActiveTexture(JSBind_WEBGL20.TEXTURE0 + unit);
                if (texture is null)
                {
                    JSBind_WEBGL20.BindTexture(JSBind_WEBGL20.TEXTURE_2D, 0);
                }
                else
                {
                    JSBind_WEBGL20.BindTexture(JSBind_WEBGL20.TEXTURE_2D, texture._jsHandle_texture);

                    SamplerState effectiveSampler = texture.ImportSetting.ResolveSampler(sampler);
                    if (!ReferenceEquals(texture._appliedSampler, effectiveSampler))
                    {
                        JSBind_WEBGL20.TexParameteri(JSBind_WEBGL20.TEXTURE_2D, JSBind_WEBGL20.TEXTURE_MIN_FILTER, ToGLFilter(effectiveSampler.MinFilter));
                        JSBind_WEBGL20.TexParameteri(JSBind_WEBGL20.TEXTURE_2D, JSBind_WEBGL20.TEXTURE_MAG_FILTER, ToGLFilter(effectiveSampler.MagFilter));
                        JSBind_WEBGL20.TexParameteri(JSBind_WEBGL20.TEXTURE_2D, JSBind_WEBGL20.TEXTURE_WRAP_S, ToGLAddressMode(effectiveSampler.WrapMode));
                        JSBind_WEBGL20.TexParameteri(JSBind_WEBGL20.TEXTURE_2D, JSBind_WEBGL20.TEXTURE_WRAP_T, ToGLAddressMode(effectiveSampler.WrapMode));
                        texture._appliedSampler = effectiveSampler;
                    }
                }
                JSBind_WEBGL20.ActiveTexture(JSBind_WEBGL20.TEXTURE0);
                JSBind_WEBGL20.Uniform1i(_jsHandle_location, unit);
            }
        }

        private static void WriteMeshMatrix(in Matrix4x4 value, Span<byte> destination)
        {
            WriteSingle(destination, 0, value.M11); WriteSingle(destination, 1, value.M12);
            WriteSingle(destination, 2, value.M13); WriteSingle(destination, 3, value.M14);
            WriteSingle(destination, 4, value.M21); WriteSingle(destination, 5, value.M22);
            WriteSingle(destination, 6, value.M23); WriteSingle(destination, 7, value.M24);
            WriteSingle(destination, 8, value.M31); WriteSingle(destination, 9, value.M32);
            WriteSingle(destination, 10, value.M33); WriteSingle(destination, 11, value.M34);
            WriteSingle(destination, 12, value.M41); WriteSingle(destination, 13, value.M42);
            WriteSingle(destination, 14, value.M43); WriteSingle(destination, 15, value.M44);
        }

        private static void WriteSingle(Span<byte> destination, int index, float value)
        {
            BinaryPrimitives.WriteSingleLittleEndian(destination.Slice(index * 4, 4), value);
        }
    }
}
