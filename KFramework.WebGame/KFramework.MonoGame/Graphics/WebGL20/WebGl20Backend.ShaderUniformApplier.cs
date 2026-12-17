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
        internal sealed class ShaderUniformApplier
        {
            private readonly int _jsHandle_program;
            private readonly Dictionary<string, int> _UniformLocationsDic = new(StringComparer.Ordinal);
            private readonly Dictionary<string, int> _textureUnits = new(StringComparer.Ordinal);

            /// <summary>WebGL2 保证 ≥ 16 个片元纹理单元，留一个余量防越界。</summary>
            private const int MaxTextureUnits = 16;
            private const int FirstTextureUnit = 0;
            private int _nextTextureUnit = FirstTextureUnit;

            internal ShaderUniformApplier(int _jsHandle_program)
            {
                this._jsHandle_program = _jsHandle_program;
            }

            /// <summary>材质级入口：采样器从 material.BatchParam.Sampler 取，优先传材质而不是采样器。</summary>
            internal void ApplyProperties(ShaderProperties properties, Material material)
            {
                ApplyProperties(properties, material.BatchParam.Sampler);
            }

            /// <summary>
            /// 应用本 program 的唯一属性表：只下发 bDirty 的属性，写完清脏。
            /// 值比较由 ShaderProperties 的 SetXXX / CopyFrom 在写入时完成；切换 program 时整表置脏强制重灌。
            /// 着色器里不存在的属性会被忽略（同 Unity），shader 只需要声明自己用到的 uniform。
            /// 底层采样器回退值用于没有 Material 上下文的绘制路径。
            /// </summary>
            internal void ApplyProperties(ShaderProperties properties, SamplerState sampler)
            {
                IReadOnlyDictionary<string, ShaderProperty> values = properties.Properties;
                if (values.Count == 0) return;

                foreach (KeyValuePair<string, ShaderProperty> pair in values)
                {
                    ShaderProperty property = pair.Value;
                    if (!property.bDirty) continue;
                    int _jsHandle_location = GetUniformLocation(pair.Key);
                    if (_jsHandle_location == 0)
                    {
                        property.bDirty = false;
                        continue;
                    }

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
                            JSBind_WEBGL20.UniformMatrix4fv(_jsHandle_location, JSBind_WEBGL20.NO_TRANSPOSE, property.Matrix.GetSpan());
                            break;
                        case ShaderPropertyType.Texture:
                            BindTexture(_jsHandle_location, GetTextureUnit(pair.Key), sampler, property.Texture);
                            break;
                        default:
                            JSBind_WEBGL20.Uniform1f(_jsHandle_location, property.Float);
                            break;
                    }

                    property.bDirty = false;
                }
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
                        ApplyTextureSampler(effectiveSampler);
                        texture._appliedSampler = effectiveSampler;
                    }
                }
                JSBind_WEBGL20.ActiveTexture(JSBind_WEBGL20.TEXTURE0);
                JSBind_WEBGL20.Uniform1i(_jsHandle_location, unit);
            }
        }
    }
}
