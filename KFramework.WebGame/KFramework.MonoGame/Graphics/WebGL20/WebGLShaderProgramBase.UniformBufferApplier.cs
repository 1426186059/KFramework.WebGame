using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{
    public abstract partial class WebGLShaderProgramBase
    {
        /// <summary>
        /// UBO 通用应用器（照 <see cref="ShaderUniformApplier"/>）：按块名解析绑定点、创建常驻缓冲、
        /// 按运行时 <c>UNIFORM_BUFFER_OFFSET_ALIGNMENT</c> 对齐，并去重上传后 <c>bindBufferRange</c>。
        /// 着色器里没声明的块会被跳过（同 ShaderUniformApplier 忽略不存在的 uniform）。
        /// </summary>
        internal sealed class ShaderUniformBufferApplier : IDisposable
        {
            private readonly int _jsHandle_program;
            private readonly int _alignment;
            private readonly Dictionary<string, UniformBlock> _blocks = new(StringComparer.Ordinal);
            private byte[] _materialStaging = Array.Empty<byte>();

            /// <summary>
            /// 当前绑在 <c>UNIFORM_BUFFER</c> 上的缓冲句柄（GL 状态全局共享，故用静态）。
            /// 只在本类内绑定 UBO，命中同一句柄时跳过 <c>bindBuffer</c>（逐对象上传时每笔少一次 JS 调用）。
            /// </summary>
            private static int s_boundUniformBuffer;

            private static void BindUniformBuffer(int bufferHandle)
            {
                if (s_boundUniformBuffer == bufferHandle)
                {
                    return;
                }
                JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.UNIFORM_BUFFER, bufferHandle);
                s_boundUniformBuffer = bufferHandle;
            }

            /// <summary>一个已配置的 uniform block：绑定点、UBO 句柄与去重镜像。</summary>
            private sealed class UniformBlock
            {
                public int BindingPoint;
                public int BufferHandle;
                public int ByteSize;
                public byte[]? Staging;
                public byte[]? LastBytes;
                public bool HasUploaded;
                /// <summary>槽 1（逐笔 MaterialPropertyBlock 踢出 SRP Batcher 时的临时材质槽）的去重镜像。</summary>
                public byte[]? OverrideLastBytes;
                public bool HasOverrideUploaded;
            }

            internal ShaderUniformBufferApplier(int program, int alignment)
            {
                _jsHandle_program = program;
                _alignment = alignment > 0 ? alignment : 256;
            }

            /// <summary>把指定 uniform block 绑到绑定点并创建常驻 UBO；着色器里没有该块时返回 false。</summary>
            internal bool ConfigureBlock(string blockName, int bindingPoint, int byteSize)
            {
                int alignedSize = WebGL_ShaderFunc.AlignUp(byteSize, _alignment);

                // 已配置且容量够：直接返回，绝不重复查询 getUniformBlockIndex（跨 JS 边界的字符串封送很贵，
                // 逐对象调用 ApplyPropertiesToSlot 时这里曾每笔都走一次）。
                if (_blocks.TryGetValue(blockName, out UniformBlock? existing))
                {
                    if (existing.ByteSize >= alignedSize)
                    {
                        return true;
                    }
                    BindUniformBuffer(existing.BufferHandle);
                    JSBind_WEBGL20.BufferDataSize(JSBind_WEBGL20.UNIFORM_BUFFER, alignedSize, JSBind_WEBGL20.DYNAMIC_DRAW);
                    existing.ByteSize = alignedSize;
                    existing.LastBytes = null;
                    existing.HasUploaded = false;
                    existing.OverrideLastBytes = null;
                    existing.HasOverrideUploaded = false;
                    return true;
                }

                int blockIndex = JSBind_WEBGL20.GetUniformBlockIndex(_jsHandle_program, blockName);
                if (blockIndex == JSBind_WEBGL20.INVALID_INDEX)
                {
                    return false;
                }

                JSBind_WEBGL20.UniformBlockBinding(_jsHandle_program, blockIndex, bindingPoint);
                int bufferHandle = JSBind_WEBGL20.CreateBuffer();
                BindUniformBuffer(bufferHandle);
                JSBind_WEBGL20.BufferDataSize(JSBind_WEBGL20.UNIFORM_BUFFER, alignedSize, JSBind_WEBGL20.DYNAMIC_DRAW);

                _blocks.Add(blockName, new UniformBlock
                {
                    BindingPoint = bindingPoint,
                    BufferHandle = bufferHandle,
                    ByteSize = alignedSize,
                });
                return true;
            }

            /// <summary>把一个结构体上传到指定块并绑定；值没变则不重传（逐材质常量的去重）。</summary>
            internal void Apply<T>(string blockName, int bindingPoint, in T data) where T : struct
            {
                ConfigureBlock(blockName, bindingPoint, Unsafe.SizeOf<T>());
                Span<byte> bytes = MemoryMarshal.AsBytes(
                    MemoryMarshal.CreateSpan(ref Unsafe.AsRef(in data), 1));
                ApplyBytes(blockName, bindingPoint, bytes, true);
            }

            /// <summary>上传整段字节到指定块并绑定（逐物体常量每帧都变，不做去重）。</summary>
            internal void ApplySpan(string blockName, int bindingPoint, Span<byte> data)
            {
                ApplyBytes(blockName, bindingPoint, data, false);
            }

            /// <summary>
            /// 按 C# 反射出的 std140 布局把 <see cref="ShaderProperties"/> 的数值属性打包进 UBO 并去重上传；
            /// 贴图属性跳过（sampler 不能进 UBO，仍由 <see cref="ShaderUniformApplier"/> 走普通 uniform）。
            /// </summary>
            internal void ApplyProperties(ShaderProperties properties, ShaderUniformBlockLayout layout, int bindingPoint)
            {
                if (!ConfigureBlock(layout.BlockName, bindingPoint, layout.SizeInBytes))
                {
                    return;
                }

                if (!_blocks.TryGetValue(layout.BlockName, out UniformBlock? block))
                {
                    return;
                }
                if (block.Staging == null || block.Staging.Length != layout.SizeInBytes)
                {
                    block.Staging = new byte[layout.SizeInBytes];
                }
                PackProperties(properties, layout, block.Staging);

                ApplyBytes(layout.BlockName, bindingPoint, block.Staging, true);
            }

            /// <summary>
            /// 把一条材质属性打包到指定块的某个对齐槽位并只绑定该槽位；内容未变则不重传。
            /// 槽 0 是 <c>UnityPerMaterial</c> 的常驻材质槽，槽 1 供 Unity SRP Batcher 的
            /// 「逐笔 MaterialPropertyBlock 踢出批」降级路径使用。
            /// </summary>
            internal void ApplyPropertiesToSlot(ShaderProperties properties, ShaderUniformBlockLayout layout,
                                                int bindingPoint, int slotIndex, int slotStride)
            {
                int offset = slotIndex * slotStride;
                if (!ConfigureBlock(layout.BlockName, bindingPoint, offset + slotStride)
                    || !_blocks.TryGetValue(layout.BlockName, out UniformBlock? block))
                {
                    return;
                }

                if (block.Staging == null || block.Staging.Length != layout.SizeInBytes)
                {
                    block.Staging = new byte[layout.SizeInBytes];
                }
                PackProperties(properties, layout, block.Staging);

                byte[]? lastBytes = slotIndex == 0 ? block.LastBytes : block.OverrideLastBytes;
                bool hasUploaded = slotIndex == 0 ? block.HasUploaded : block.HasOverrideUploaded;
                bool unchanged = hasUploaded && lastBytes != null
                    && lastBytes.AsSpan(0, layout.SizeInBytes).SequenceEqual(block.Staging);
                if (!unchanged)
                {
                    BindUniformBuffer(block.BufferHandle);
                    JSBind_WEBGL20.BufferSubData(JSBind_WEBGL20.UNIFORM_BUFFER, offset, block.Staging);
                    // 复用去重镜像（旧实现每笔 ToArray()，逐对象覆盖时每帧数千次分配）。
                    if (lastBytes == null || lastBytes.Length != layout.SizeInBytes)
                    {
                        lastBytes = new byte[layout.SizeInBytes];
                        if (slotIndex == 0) block.LastBytes = lastBytes;
                        else block.OverrideLastBytes = lastBytes;
                    }
                    block.Staging.AsSpan(0, layout.SizeInBytes).CopyTo(lastBytes);
                    if (slotIndex == 0) block.HasUploaded = true;
                    else block.HasOverrideUploaded = true;
                }

                JSBind_WEBGL20.BindBufferRange(JSBind_WEBGL20.UNIFORM_BUFFER, bindingPoint,
                                               block.BufferHandle, offset, slotStride);
            }

            /// <summary>
            /// 把属性打包上传到指定槽位，但<b>不绑定区间</b>（绑定留给绘制循环按物体选槽位）。
            /// 调用前槽位容量须已由 <see cref="ConfigureBlock"/> 预留；用于 Unity SRP Batcher 的逐笔覆盖槽预上传。
            /// </summary>
            internal void UploadPropertiesToSlot(ShaderProperties properties, ShaderUniformBlockLayout layout,
                                                 int slotIndex, int slotStride)
            {
                if (!_blocks.TryGetValue(layout.BlockName, out UniformBlock? block))
                {
                    return;
                }
                if (block.Staging == null || block.Staging.Length != layout.SizeInBytes)
                {
                    block.Staging = new byte[layout.SizeInBytes];
                }
                PackProperties(properties, layout, block.Staging);
                BindUniformBuffer(block.BufferHandle);
                JSBind_WEBGL20.BufferSubData(JSBind_WEBGL20.UNIFORM_BUFFER, slotIndex * slotStride, block.Staging);
            }

            private static void PackProperties(ShaderProperties properties, ShaderUniformBlockLayout layout, Span<byte> destination)
            {
                destination.Clear();
                IReadOnlyDictionary<string, ShaderProperty> values = properties.Properties;
                foreach (string key in values.Keys)
                {
                    ref ShaderProperty property = ref properties.GetPropertyRef(key);
                    if (property.Type != ShaderPropertyType.Texture)
                    {
                        layout.TryWrite(key, in property, destination);
                    }
                }
            }

            /// <summary>
            /// 把逐物体材质属性按 std140 布局依次打包进 UBO（每条占 <paramref name="stride"/> 字节），
            /// 一次上传；绘制时每个物体用 <c>bindBufferRange</c> 切到自己的槽位。
            /// </summary>
            internal void ApplyMaterialProperties(Span<ShaderProperties> properties,
                                                  ShaderUniformBlockLayout layout, int bindingPoint, int stride)
            {
                int count = properties.Length;
                if (count <= 0 || !ConfigureBlock(layout.BlockName, bindingPoint, stride * count))
                {
                    return;
                }

                int totalBytes = count * stride;
                if (_materialStaging.Length < totalBytes)
                {
                    _materialStaging = new byte[totalBytes];
                }
                Array.Clear(_materialStaging, 0, totalBytes);
                byte[] staging = _materialStaging;
                for (int i = 0; i < count; i++)
                {
                    Span<byte> slot = staging.AsSpan(i * stride, layout.SizeInBytes);
                    IReadOnlyDictionary<string, ShaderProperty> values = properties[i].Properties;
                    foreach (string key in values.Keys)
                    {
                        ref ShaderProperty property = ref properties[i].GetPropertyRef(key);
                        if (property.Type != ShaderPropertyType.Texture)
                        {
                            layout.TryWrite(key, in property, slot);
                        }
                    }
                }

                ApplyBytes(layout.BlockName, bindingPoint, staging.AsSpan(0, totalBytes), false);
            }

            /// <summary>取指定块的 UBO 句柄（逐物体绘制要按偏移多次 <c>bindBufferRange</c> 时用）。</summary>
            internal int GetBufferHandle(string blockName)
            {
                if (!_blocks.TryGetValue(blockName, out UniformBlock? block))
                {
                    throw new InvalidOperationException($"[webgl20] uniform block「{blockName}」尚未配置。");
                }
                return block.BufferHandle;
            }

            private void ApplyBytes(string blockName, int bindingPoint, Span<byte> data, bool dedup)
            {
                if (!_blocks.TryGetValue(blockName, out UniformBlock? block))
                {
                    return;
                }

                if (data.Length > block.ByteSize)
                {
                    int alignedSize = WebGL_ShaderFunc.AlignUp(Math.Max(data.Length, block.ByteSize * 2), _alignment);
                    BindUniformBuffer(block.BufferHandle);
                    JSBind_WEBGL20.BufferDataSize(JSBind_WEBGL20.UNIFORM_BUFFER, alignedSize, JSBind_WEBGL20.DYNAMIC_DRAW);
                    block.ByteSize = alignedSize;
                    block.LastBytes = null;
                    block.HasUploaded = false;
                    block.OverrideLastBytes = null;
                    block.HasOverrideUploaded = false;
                }

                bool unchanged = dedup && block.HasUploaded
                    && block.LastBytes != null
                    && block.LastBytes.AsSpan(0, data.Length).SequenceEqual(data);
                if (!unchanged)
                {
                    BindUniformBuffer(block.BufferHandle);
                    JSBind_WEBGL20.BufferSubData(JSBind_WEBGL20.UNIFORM_BUFFER, 0, data);
                    if (dedup)
                    {
                        if (block.LastBytes == null || block.LastBytes.Length != data.Length)
                        {
                            block.LastBytes = data.ToArray();
                        }
                        else
                        {
                            data.CopyTo(block.LastBytes);
                        }
                        block.HasUploaded = true;
                    }
                }

                JSBind_WEBGL20.BindBufferRange(JSBind_WEBGL20.UNIFORM_BUFFER, bindingPoint,
                                               block.BufferHandle, 0, block.ByteSize);
            }

            public void Dispose()
            {
                foreach (UniformBlock block in _blocks.Values)
                {
                    JSBind_WEBGL20.DeleteBuffer(block.BufferHandle);
                    // GL 规范：删除当前绑定的缓冲会把绑定置为 null，缓存同步失效。
                    if (s_boundUniformBuffer == block.BufferHandle)
                    {
                        s_boundUniformBuffer = 0;
                    }
                }
                _blocks.Clear();
            }
        }
    }
}
