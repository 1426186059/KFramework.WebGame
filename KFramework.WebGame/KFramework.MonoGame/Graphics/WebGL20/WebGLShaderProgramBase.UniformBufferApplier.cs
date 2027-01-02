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
            private readonly int _maxBlockSize;
            // 块名 → 该块的所有页（下标 = 页号，第 0 页为主缓冲，装满单块上限后追加新页独立缓冲）
            private readonly Dictionary<string, List<UniformBlockPage>> _blocks = new(StringComparer.Ordinal);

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

            /// <summary>一个 uniform block 的一页 UBO：绑定点、缓冲句柄与去重镜像；每页字节上限 = 单块常量缓冲上限。</summary>
            private sealed class UniformBlockPage
            {
                // 着色器里的 uniform block 名（getUniformBlockIndex 用）
                public string? BlockName;
                // uniformBlockBinding 指定的绑定点
                public int BindingPoint;
                // 本页 UBO 句柄
                public int BufferHandle;
                // 本页 UBO 当前已分配的字节数
                public int ByteSize;
                // 整块上传用的暂存区（按需扩容）
                public byte[]? Staging;
                // 整块上传的去重镜像（上次上传的内容）
                public byte[]? LastBytes;
                // LastBytes 是否有效（扩容后置 false）
                public bool HasUploaded;
                // 按槽位的去重镜像：槽号 → 最近一次上传到该槽的字节内容（UBO 扩容后清空）
                public Dictionary<int, byte[]>? SlotLastBytes;
                // 临时缓冲句柄（逐笔 MaterialPropertyBlock 用，挂在第 0 页上，0 = 未创建）
                public int ScratchBufferHandle;
                // 临时缓冲当前已分配的字节数
                public int ScratchByteSize;
                // 临时缓冲的去重镜像（同一块属性值不重复上传）
                public byte[]? ScratchLastBytes;
            }

            internal ShaderUniformBufferApplier(int program, int alignment, int maxBlockSize)
            {
                _jsHandle_program = program;
                _alignment = alignment > 0 ? alignment : 256;
                _maxBlockSize = maxBlockSize > 0 ? maxBlockSize : 16384;
            }

            /// <summary>单个 uniform block 的字节上限（运行时 <c>MAX_UNIFORM_BLOCK_SIZE</c>）。</summary>
            internal int MaxBlockSize => _maxBlockSize;

            /// <summary>按给定槽步长，单个常量缓冲（一页）最多能放多少个槽。</summary>
            internal int GetPage_MaxSlotCount(int slotStride)
            {
                return slotStride <= 0 ? 0 : Math.Max(1, _maxBlockSize / slotStride);
            }

            /// <summary>把指定 uniform block 绑到绑定点并创建常驻 UBO（第 0 页）；着色器里没有该块时返回 false。</summary>
            internal bool ConfigureBlock(string blockName, int bindingPoint, int byteSize)
            {
                int alignedSize = WebGL_ShaderFunc.AlignUp(byteSize, _alignment);
                if (alignedSize > _maxBlockSize)
                {
                    throw new InvalidOperationException(
                        $"[webgl20] uniform block「{blockName}」请求大小 {alignedSize} 字节，超过 MAX_UNIFORM_BLOCK_SIZE={_maxBlockSize}。");
                }

                // 已配置且容量够：直接返回，绝不重复查询 getUniformBlockIndex（跨 JS 边界的字符串封送很贵，
                // 逐对象调用 ApplyPropertiesToSlot 时这里曾每笔都走一次）。
                if (_blocks.TryGetValue(blockName, out List<UniformBlockPage>? pages))
                {
                    UniformBlockPage page0 = pages[0];
                    if (page0.ByteSize >= alignedSize)
                    {
                        return true;
                    }
                    BindUniformBuffer(page0.BufferHandle);
                    JSBind_WEBGL20.BufferDataSize(JSBind_WEBGL20.UNIFORM_BUFFER, alignedSize, JSBind_WEBGL20.DYNAMIC_DRAW);
                    page0.ByteSize = alignedSize;
                    page0.LastBytes = null;
                    page0.HasUploaded = false;
                    page0.SlotLastBytes?.Clear();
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

                _blocks.Add(blockName, new List<UniformBlockPage>
                {
                    new UniformBlockPage
                    {
                        BlockName = blockName,
                        BindingPoint = bindingPoint,
                        BufferHandle = bufferHandle,
                        ByteSize = alignedSize,
                    }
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
            /// 把属性打包上传到指定槽位，<b>不绑定区间</b>（绑定留给绘制循环按物体选槽位）。
            /// 按槽位镜像做值去重：同一槽位内容不变则零上传；UBO 扩容后镜像清空会自动重传。
            /// 槽位按单块常量缓冲上限自动分页：页内偏移 0..slotsPerPage-1，超出即使用下一页的独立缓冲。
            /// 调用前主缓冲页容量须已预留。
            /// </summary>
            internal void UploadPropertiesToSlot(ShaderProperties properties, ShaderUniformBlockLayout layout,
                                                 int slotIndex, int slotStride)
            {
                if (!_blocks.TryGetValue(layout.BlockName, out List<UniformBlockPage>? pages))
                {
                    return;
                }
                int slotsPerPage = GetPage_MaxSlotCount(slotStride);
                if (slotStride > _maxBlockSize)
                {
                    throw new InvalidOperationException(
                        $"[webgl20] block「{layout.BlockName}」槽步长 {slotStride} 字节超过 MAX_UNIFORM_BLOCK_SIZE={_maxBlockSize}。");
                }
                int page = slotIndex / slotsPerPage;
                int localSlot = slotIndex % slotsPerPage;
                UniformBlockPage block = EnsureSlotPage(pages, page, slotStride, slotsPerPage);

                if (block.Staging == null || block.Staging.Length != layout.SizeInBytes)
                {
                    block.Staging = new byte[layout.SizeInBytes];
                }
                PackProperties(properties, layout, block.Staging);

                block.SlotLastBytes ??= new Dictionary<int, byte[]>();
                block.SlotLastBytes.TryGetValue(slotIndex, out byte[]? last);
                if (last != null && last.AsSpan(0, layout.SizeInBytes).SequenceEqual(block.Staging))
                {
                    return;
                }

                BindUniformBuffer(block.BufferHandle);
                JSBind_WEBGL20.BufferSubData(JSBind_WEBGL20.UNIFORM_BUFFER, localSlot * slotStride, block.Staging);
                if (last == null || last.Length != layout.SizeInBytes)
                {
                    last = new byte[layout.SizeInBytes];
                    block.SlotLastBytes[slotIndex] = last;
                }
                block.Staging.AsSpan(0, layout.SizeInBytes).CopyTo(last);
            }

            /// <summary>
            /// 把一段按 <paramref name="slotStride"/> 步长排好的记录字节按页上传：每页最多 <c>MAX_UNIFORM_BLOCK_SIZE / slotStride</c> 条，
            /// 第 0 页写主缓冲，装不下就新建下一页独立缓冲（同一个 uniform block 绑定点可换绑多块缓冲），每页都从页内偏移 0 开始。
            /// 调用方用 <see cref="GetSlotBuffer"/> 按记录下标拿到实际缓冲句柄与页内偏移去绑定。
            /// </summary>
            internal void UploadSpanToSlotPages(string blockName, int bindingPoint, Span<byte> data, int slotStride)
            {
                if (!_blocks.TryGetValue(blockName, out List<UniformBlockPage>? pages))
                {
                    return;
                }
                if (slotStride <= 0 || slotStride > _maxBlockSize)
                {
                    throw new InvalidOperationException(
                        $"[webgl20] block「{blockName}」槽步长 {slotStride} 字节非法（上限 {_maxBlockSize}）。");
                }
                int slotsPerPage = GetPage_MaxSlotCount(slotStride);
                int totalRecords = (data.Length + slotStride - 1) / slotStride;
                int pageCount = (totalRecords + slotsPerPage - 1) / slotsPerPage;
                for (int page = 0; page < pageCount; page++)
                {
                    UniformBlockPage pageBlock = EnsureSlotPage(pages, page, slotStride, slotsPerPage);
                    int startBytes = page * slotsPerPage * slotStride;
                    int length = Math.Min(slotsPerPage * slotStride, data.Length - startBytes);
                    BindUniformBuffer(pageBlock.BufferHandle);
                    JSBind_WEBGL20.BufferSubData(JSBind_WEBGL20.UNIFORM_BUFFER, 0, data.Slice(startBytes, length));
                }
                // 绑定点保留在主缓冲上不影响按记录逐次 bindBufferRange。
                _ = bindingPoint;
            }

            /// <summary>取某个槽位实际落在哪块缓冲的哪个偏移（分页后槽位超出第 0 页时会落到下一页独立缓冲）。</summary>
            internal void GetSlotBuffer(string blockName, int slotIndex, int slotStride, out int bufferHandle, out int offset)
            {
                if (!_blocks.TryGetValue(blockName, out List<UniformBlockPage>? pages))
                {
                    throw new InvalidOperationException($"[webgl20] uniform block「{blockName}」尚未配置。");
                }
                int slotsPerPage = GetPage_MaxSlotCount(slotStride);
                int page = slotIndex / slotsPerPage;
                offset = (slotIndex % slotsPerPage) * slotStride;
                bufferHandle = EnsureSlotPage(pages, page, slotStride, slotsPerPage).BufferHandle;
            }

            /// <summary>确保槽位页的缓冲存在；第 0 页用主缓冲（已由 ConfigureBlock 预分配），后续页按整页大小新建并追加到列表。</summary>
            private UniformBlockPage EnsureSlotPage(List<UniformBlockPage> pages, int page, int slotStride, int slotsPerPage)
            {
                if (page == 0)
                {
                    int needed = slotsPerPage * slotStride;
                    UniformBlockPage page0 = pages[0];
                    if (page0.ByteSize < needed)
                    {
                        ConfigureBlock(page0.BlockName!, page0.BindingPoint, needed);
                    }
                    return page0;
                }
                while (pages.Count <= page)
                {
                    UniformBlockPage first = pages[0];
                    int pageBytes = WebGL_ShaderFunc.AlignUp(slotsPerPage * slotStride, _alignment);
                    if (pageBytes > _maxBlockSize)
                    {
                        pageBytes = slotsPerPage * slotStride;
                    }
                    int handle = JSBind_WEBGL20.CreateBuffer();
                    BindUniformBuffer(handle);
                    JSBind_WEBGL20.BufferDataSize(JSBind_WEBGL20.UNIFORM_BUFFER, pageBytes, JSBind_WEBGL20.DYNAMIC_DRAW);
                    pages.Add(new UniformBlockPage
                    {
                        BlockName = first.BlockName,
                        BindingPoint = first.BindingPoint,
                        BufferHandle = handle,
                        ByteSize = pageBytes,
                    });
                }
                return pages[page];
            }

            /// <summary>
            /// 为指定块创建（或扩容）一块独立于常驻 UBO 的<b>临时缓冲</b>，用于逐笔 MaterialPropertyBlock：
            /// 同一 uniform block 绑定点可换绑多块缓冲，常驻材质 UBO 只管材质槽，临时缓冲用完即覆盖。
            /// 着色器里没有该块时返回 0。
            /// </summary>
            internal int EnsureScratchBuffer(string blockName, int byteSize)
            {
                if (!_blocks.TryGetValue(blockName, out List<UniformBlockPage>? pages))
                {
                    return 0;
                }
                UniformBlockPage block = pages[0];
                int alignedSize = WebGL_ShaderFunc.AlignUp(byteSize, _alignment);
                if (alignedSize > _maxBlockSize)
                {
                    throw new InvalidOperationException(
                        $"[webgl20] block「{blockName}」临时缓冲请求 {alignedSize} 字节，超过 MAX_UNIFORM_BLOCK_SIZE={_maxBlockSize}。");
                }
                if (block.ScratchBufferHandle == 0 || alignedSize > block.ScratchByteSize)
                {
                    if (block.ScratchBufferHandle == 0)
                    {
                        block.ScratchBufferHandle = JSBind_WEBGL20.CreateBuffer();
                    }
                    BindUniformBuffer(block.ScratchBufferHandle);
                    JSBind_WEBGL20.BufferDataSize(JSBind_WEBGL20.UNIFORM_BUFFER, alignedSize, JSBind_WEBGL20.DYNAMIC_DRAW);
                    block.ScratchByteSize = alignedSize;
                    block.ScratchLastBytes = null;
                }
                return block.ScratchBufferHandle;
            }

            /// <summary>
            /// 把属性打包上传到该块的临时缓冲（偏移 0）；内容与上次临时缓冲相同则零上传。
            /// 绑定由绘制循环用 <see cref="EnsureScratchBuffer"/> 拿到的句柄做 <c>bindBufferRange</c>。
            /// </summary>
            internal void UploadPropertiesToScratchBuffer(ShaderProperties properties, ShaderUniformBlockLayout layout, int byteSize)
            {
                if (EnsureScratchBuffer(layout.BlockName, byteSize) == 0
                    || !_blocks.TryGetValue(layout.BlockName, out List<UniformBlockPage>? pages))
                {
                    return;
                }
                UniformBlockPage block = pages[0];
                if (block.Staging == null || block.Staging.Length != layout.SizeInBytes)
                {
                    block.Staging = new byte[layout.SizeInBytes];
                }
                PackProperties(properties, layout, block.Staging);

                byte[]? last = block.ScratchLastBytes;
                if (last != null && last.AsSpan(0, layout.SizeInBytes).SequenceEqual(block.Staging))
                {
                    return;
                }
                BindUniformBuffer(block.ScratchBufferHandle);
                JSBind_WEBGL20.BufferSubData(JSBind_WEBGL20.UNIFORM_BUFFER, 0, block.Staging);
                if (last == null || last.Length != layout.SizeInBytes)
                {
                    last = new byte[layout.SizeInBytes];
                    block.ScratchLastBytes = last;
                }
                block.Staging.AsSpan(0, layout.SizeInBytes).CopyTo(last);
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

            /// <summary>取指定块第 0 页（主缓冲）的 UBO 句柄（逐物体绘制要按偏移多次 <c>bindBufferRange</c> 时用）。</summary>
            internal int GetBufferHandle(string blockName)
            {
                if (!_blocks.TryGetValue(blockName, out List<UniformBlockPage>? pages))
                {
                    throw new InvalidOperationException($"[webgl20] uniform block「{blockName}」尚未配置。");
                }
                return pages[0].BufferHandle;
            }

            private void ApplyBytes(
                string blockName, 
                int bindingPoint, 
                Span<byte> data, 
                bool dedup)
            {
                if (!_blocks.TryGetValue(blockName, out List<UniformBlockPage>? pages))
                {
                    return;
                }

                if (data.Length > _maxBlockSize)
                {
                    throw new InvalidOperationException(
                        $"[webgl20] block「{blockName}」上传 {data.Length} 字节，超过 MAX_UNIFORM_BLOCK_SIZE={_maxBlockSize}（调用方应按上限分块）。");
                }
                UniformBlockPage block = pages[0];
                if (data.Length > block.ByteSize)
                {
                    int alignedSize = WebGL_ShaderFunc.AlignUp(Math.Max(data.Length, block.ByteSize * 2), _alignment);
                    if (alignedSize > _maxBlockSize)
                    {
                        alignedSize = _maxBlockSize;
                    }
                    BindUniformBuffer(block.BufferHandle);
                    JSBind_WEBGL20.BufferDataSize(JSBind_WEBGL20.UNIFORM_BUFFER, alignedSize, JSBind_WEBGL20.DYNAMIC_DRAW);
                    block.ByteSize = alignedSize;
                    block.LastBytes = null;
                    block.HasUploaded = false;
                    block.SlotLastBytes?.Clear();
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
                foreach (List<UniformBlockPage> pages in _blocks.Values)
                {
                    foreach (UniformBlockPage block in pages)
                    {
                        JSBind_WEBGL20.DeleteBuffer(block.BufferHandle);
                        // GL 规范：删除当前绑定的缓冲会把绑定置为 null，缓存同步失效。
                        if (s_boundUniformBuffer == block.BufferHandle)
                        {
                            s_boundUniformBuffer = 0;
                        }
                        if (block.ScratchBufferHandle != 0)
                        {
                            JSBind_WEBGL20.DeleteBuffer(block.ScratchBufferHandle);
                            if (s_boundUniformBuffer == block.ScratchBufferHandle)
                            {
                                s_boundUniformBuffer = 0;
                            }
                        }
                    }
                }
                _blocks.Clear();
            }
        }
    }
}
