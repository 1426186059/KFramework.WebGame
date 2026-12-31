using System.Numerics;

namespace KFramework.MonoGame
{
    /// <summary>
    /// SRP-Batcher 式的批处理器（照 Unity 的 URP / SRP Batcher）：<b>不减少 DrawCall</b>，
    /// 而是把"换物体"的 CPU 开销压到只剩<b>一次绑定</b>。
    /// <para>
    /// <b>API 形态与 <see cref="SpriteBatch"/> 一致</b>：构造只给设备，<see cref="Begin"/> 里给
    /// 材质 / 渲染顺序 / 相机矩阵，<see cref="Draw"/> 的参数（texture / targetRectangle / sourceRectangle / color /
    /// rotation / origin / scale / effects / layerDepth）与
    /// <see cref="SpriteBatch.Draw(Texture2D, Rectangle, Rectangle?, Color, float, Vector2, SpriteEffects, float)"/>
    /// 逐参数对应，三个批处理之间换用不必改调用代码。
    /// <b>纹理走 <see cref="Draw"/> 而不是构造</b> —— 因为每个物体本来就是一次独立 draw，
    /// 每条记录可以带自己的纹理（同纹理连着的会拼成一段，避免重复绑定）。
    /// </para>
    /// <para>
    /// <b>自定义着色器走 <see cref="Material.Effect"/></b>（和 <see cref="SpriteBatch"/> 同一条路子）：
    /// <c>var effect = Device.CreateShaderEffect(fragmentSource); material.Effect = effect;</c>
    /// 引擎从 <see cref="ShaderEffect.FragmentSource"/> 取回源码，为这条路创建对应的程序，并按源码缓存
    /// —— <b>同一个源码只编译一次</b>，所以把它放在 <see cref="Begin"/> 里不会每帧重编译。
    /// 自定义片元着色器必须声明 <c>UnityPerMaterial</c> 常量块（照 Unity 的 SRP Batcher 兼容要求）。
    /// </para>
    /// <para>
    /// <b>Unity 的 SRP Batcher 到底省什么</b>（三条硬性机制，本类一一对应）：
    /// <list type="number">
    ///   <item><description><b>材质属性集中在常量缓冲里</b>（Unity 的 <c>CBUFFER_START(UnityPerMaterial)</c>）：
    ///   <see cref="Material.Effect"/> 的默认属性常驻 GPU，材质不变不上传、不重绑；
    ///   逐笔 <see cref="ShaderPropertyBlock"/> 对应 Unity 的 <c>MaterialPropertyBlock</c>，在 <see cref="UrpMode.Unity"/> 模式下会踢出批
    ///   （改绑材质 UBO 覆盖槽，批内相同块去重、每份只上传一次）。</description></item>
    ///   <item><description><b>逐物体数据放在另一份缓冲里</b>（Unity 的 <c>UnityPerDraw</c> / <c>unity_ObjectToWorld</c>），
    ///   一批物体的数据一次性上传，之后每个物体只是"绑到哪一段"。→ 本类整段上传 <see cref="UrpDrawData"/> + 逐个 <c>bindBufferRange</c>。</description></item>
    ///   <item><description><b>同一 shader 变体连续绘制时不切程序、不重设状态</b>（Unity 里就是"不 SetPass"）：
    ///   每段只按纹理切分（sampler 不能进 UBO），段内逐物体换一次绑定范围即可。</description></item>
    /// </list>
    /// 结果是：<b>DrawCall 数量不变</b>，但每物体之间的 CPU 成本从"设一堆 uniform + 可能切程序"变成"改一次绑定"。
    /// 它和 GPU 实例化是<b>互补</b>的两条路：实例化能把 DrawCall 压到 1（但一次 Begin 只能一张纹理、且受顶点属性槽/格式限制）；
    /// 这条路不压 DrawCall，却什么数据都装得下（矩阵、整型、任意分量），还能逐笔换纹理。
    /// </para>
    /// <para>
    /// <b>两套底层实现，顶层 API 完全一致</b>（由 <see cref="BatchParam.UrpMode"/> 选择）：
    /// <see cref="UrpMode.Unity"/> 忠实照 Unity：<c>UnityPerMaterial</c> 材质常驻、逐物体只换 <c>UnityPerDraw</c> 动态范围、每物体一次 draw；
    /// <see cref="UrpMode.Cocos"/>（默认）照 Cocos / PixiJS 思路，
    /// 把逐物体常量与逐笔材质属性放进 UBO 定长数组、用逐顶点 <c>aDynBatchId</c> 索引，CPU 合并 VB 后一次 draw 覆盖至多 128 个物体。
    /// </para>
    /// <para>
    /// 三条路的选型（都能"同材质画 N 个精灵"）：
    /// <list type="table">
    ///   <item><term><see cref="SpriteBatch"/>（CPU 合批）</term><description>按纹理分批，DrawCall 少；每帧重传整批顶点几何。</description></item>
    ///   <item><term><see cref="GpuInstanceBatch"/>（GPU 实例化）</term><description>DrawCall = 1/缓冲；逐物体数据走顶点属性通道（受格式与槽数限制），一次 Begin 一张纹理。</description></item>
    ///   <item><term>UrpBatch（本类，SRP Batcher 式）</term><description>DrawCall = 物体数；换物体成本 ≈ 一次 <c>bindBufferRange</c>，数据走 UBO（不受顶点格式限制），可逐笔换纹理。</description></item>
    /// </list>
    /// </para>
    /// <para>用法：</para>
    /// <code>
    /// using var urp = new UrpBatch(Device);
    /// effect.SetVector("uColorScale", new Vector4(1f, 0.9f, 0.8f, 1f)); // 材质常量：进 UnityPerMaterial UBO
    /// material.Effect = effect;
    /// material.BatchParam.sortMode = SpriteSortMode.Deferred; // 批参数现在是材质的一部分
    /// urp.Begin(material);
    /// for (int i = 0; i &lt; 512; i++)
    ///     urp.Draw(atlas, targetRect, sourceRect, tint, rotation, origin, scale, SpriteEffects.None, layerDepth);
    /// int drawCalls = urp.End();                            // = 512（不降 DrawCall），UnityPerDraw 整段上传 1 次，材质 UBO 常驻
    /// </code>
    /// </para>
    /// </summary>
    public sealed partial class UrpBatch : IDisposable
    {
        private const int InitialBatchSize = 256;

        private readonly GraphicsDevice _device;

        /// <summary>本批的材质快照（照 <see cref="SpriteBatch"/> 的 <c>_cache_Mat</c>：复用同一个材质，每帧零分配）。</summary>
        private readonly Material _material = new();

        /// <summary>按「片元源码 + URP 策略」缓存的后端程序：同一组合只创建（编译）一次。</summary>
        private readonly Dictionary<(string Source, UrpMode Mode), IShaderProgram?> _programs = new();

        /// <summary>待绘制项对象池（照 <see cref="SpriteBatch"/>：复用 <see cref="UrpBatchItem"/>，每帧零分配）。</summary>
        private UrpBatchItem[] _batchItemList;

        /// <summary>本批已排队的绘制项数（提交后清零）。</summary>
        private int _batchItemCount;

        /// <summary>提交时用的逐物体常量缓冲：指针槽位按当前策略分配（Unity 用运行时对齐步长，Cocos 用 96B 紧排）。</summary>
        private AlignmentBufferList<UrpDrawData> _drawBuffer;

        private IShaderProgram? _impl;
        private SpriteSortMode _sortMode;
        private Matrix4x4 _transform = Matrix4x4.Identity;
        private Matrix4x4 _projection;

        /// <summary>「世界 → 屏幕」矩阵（= 相机矩阵 × 投影）：批内不变，开批时算一次。</summary>
        private Matrix4x4 _transformProjection;

        private bool _begun;

        /// <summary>逐物体合并后的材质属性槽（<see cref="Material.Effect"/> 默认值 + 逐笔 ShaderPropertyBlock，对象池复用）。</summary>
        private ShaderProperties[] _materialProperties;

        /// <summary>
        /// 提交给后端的逐物体属性引用：不带逐笔块时直接指向 <see cref="Material.Effect"/>（共享、不复制），
        /// 带块时才用 <see cref="_materialProperties"/> 里的合并槽 —— 省掉"每个物体都把材质默认值重拷一遍"。
        /// </summary>
        private ShaderProperties[] _activeProperties;

        /// <summary>材质没有 <see cref="Material.Effect"/> 且该笔没有逐笔块时用的空属性表（只读共享）。</summary>
        private readonly ShaderProperties _emptyProperties = new();

        /// <summary>
        /// 一次 Flush 内按块引用复用合并结果（同一 <see cref="ShaderPropertyBlock"/> 被多个物体共用时只合并一次）。
        /// 每帧 Flush 开头清空；不同物体共享同一合并对象引用，后端即可据此合并去重上传。
        /// </summary>
        private readonly Dictionary<ShaderPropertyBlock, ShaderProperties> _mergeCache = new(ReferenceEqualityComparer.Instance);

        /// <summary>本次 Flush 已用的合并槽计数（从 <see cref="_materialProperties"/> 池里依次取）。</summary>
        private int _mergeScratchIndex;

        /// <summary>创建 SRP-Batcher 式批处理器（只给设备；材质 / 排序 / 相机矩阵在 <see cref="Begin"/> 里给）。</summary>
        public UrpBatch(GraphicsDevice device)
        {
            ArgumentNullException.ThrowIfNull(device);
            _device = device;
            _drawBuffer = new AlignmentBufferList<UrpDrawData>(device.Backend.GetUrpDrawDataStride());

            _batchItemList = new UrpBatchItem[InitialBatchSize];
            _materialProperties = new ShaderProperties[InitialBatchSize];
            _activeProperties = new ShaderProperties[InitialBatchSize];
            for (int i = 0; i < InitialBatchSize; i++)
            {
                _batchItemList[i] = new UrpBatchItem();
                _materialProperties[i] = new ShaderProperties();
                _activeProperties[i] = _emptyProperties;
            }
        }

        /// <summary>当前后端是否支持 SRP-Batcher 式的 UBO 绘制（WebGL2 支持；WebGPU 尚未接入）。</summary>
        public bool IsSupported => _device.Backend.SupportsUrpBatching();

        /// <summary>本次 Begin 之后已加入的物体数。</summary>
        public int ObjectCount => _batchItemCount;

        /// <summary>
        /// 开一批：材质、排序、相机矩阵与采样器都从 <paramref name="material"/> 取
        /// （批参数在 <see cref="Material.BatchParam"/> 里）。
        /// </summary>
        public void Begin(Material material)
        {
            if (_begun) throw new InvalidOperationException("上一次 Begin 还没有对应的 End。");
            ArgumentNullException.ThrowIfNull(material);
            BatchParam param = material.BatchParam;

            _material.Reset();
            _material.Effect = material.Effect;
            _material.Blend = material.Blend;
            _material.DepthStencil = material.DepthStencil;
            _material.Rasterizer = material.Rasterizer;
            _material.BatchParam.CopyFrom(param);

            UrpMode mode = param.UrpMode;
            _impl = ResolveProgram(material.Effect?.FragmentSource, mode);
            if (_impl is null)
            {
                throw new NotSupportedException(
                    $"后端「{_device.Backend.Name}」尚未接入 SRP-Batcher 式的 UBO 绘制。");
            }

            // Unity 要按 bindBufferRange 换偏移，每条记录须按运行时对齐值占位；
            // Cocos 一次绑定整段 UBO 数组，按 std140 96B 紧排即可，无需对齐填充。
            int wantedStride = mode == UrpMode.Unity
                ? _device.Backend.GetUrpDrawDataStride()
                : UrpDrawData.SizeInBytes;
            if (_drawBuffer.Stride != wantedStride)
            {
                _drawBuffer.Dispose();
                _drawBuffer = new AlignmentBufferList<UrpDrawData>(wantedStride);
            }

            _sortMode = param.sortMode;
            _transform = param.WorldToCameraMatrix ?? Matrix4x4.Identity;
            _projection = param.CameraToClipSpaceMatrix ?? _device.CreateCameraProjectionMatrix();
            _transformProjection = _transform * _projection;
            _batchItemCount = 0;
            _begun = true;
        }

        /// <summary>取（必要时创建）指定片元源码 + 策略对应的 URP 程序；同一组合只创建一次。</summary>
        private IShaderProgram? ResolveProgram(string? fragmentSource, UrpMode mode)
        {
            (string, UrpMode) key = (fragmentSource ?? string.Empty, mode);
            if (!_programs.TryGetValue(key, out IShaderProgram? program))
            {
                program = _device.Backend.CreateUrpProgram(fragmentSource, mode);
                _programs.Add(key, program);
            }
            return program;
        }

        /// <summary>
        /// 加入一个物体（本类唯一的 Draw 重载）。参数语义与
        /// <see cref="SpriteBatch.Draw(Texture2D, Rectangle, Rectangle?, Color, float, Vector2, SpriteEffects, float)"/>
        /// 完全一致（targetRectangle 的 X/Y 是锚点落点、Width/Height 是基准尺寸，null = 落点在原点、尺寸取源尺寸；scale 在矩形尺寸之上再做额外缩放）。
        /// </summary>
        public void Draw(Texture2D texture, RectangleF? targetRectangle, Rectangle? sourceRectangle, Color color, float rotation,
                         Vector2 origin, Vector2 scale, SpriteEffects effects, float layerDepth = 0f,
                         ShaderPropertyBlock? uniformBlock = null)
        {
            ArgumentNullException.ThrowIfNull(texture);
            if (!_begun) throw new InvalidOperationException("Draw 必须在 Begin / End 之间调用。");

            UrpBatchItem item = CreateBatchItem();
            item.Set(texture, targetRectangle, sourceRectangle, color, rotation, origin, scale, effects,
                     SortKeyFor(texture, layerDepth), _batchItemCount - 1, uniformBlock);
        }

        /// <summary>从对象池取一个可复用的绘制项；池满了就按 1.5 倍扩容（并按 64 对齐），材质属性槽同步扩容。</summary>
        private UrpBatchItem CreateBatchItem()
        {
            if (_batchItemCount >= _batchItemList.Length)
            {
                int oldSize = _batchItemList.Length;
                int newSize = (oldSize + oldSize / 2 + 63) & (~63);
                Array.Resize(ref _batchItemList, newSize);
                Array.Resize(ref _materialProperties, newSize);
                Array.Resize(ref _activeProperties, newSize);
                for (int i = oldSize; i < newSize; i++)
                {
                    _batchItemList[i] = new UrpBatchItem();
                    _materialProperties[i] = new ShaderProperties();
                }
            }
            return _batchItemList[_batchItemCount++];
        }

        /// <summary>
        /// 提交本批：按"连续同一张纹理"切段，每段整段上传逐物体常量后提交给后端
        ///（Unity 逐物体换一次 UBO 偏移；Cocos 合并 VB 后一次 draw）。
        /// 返回提交的物体数（Unity 下等于 DrawCall 数；Cocos 下每 128 个物体才一次真实 DrawCall）。
        /// </summary>
        public int End()
        {
            if (!_begun) throw new InvalidOperationException("End 必须在 Begin 之后调用。");
            _begun = false;

            return FlushQueued();
        }

        /// <summary>
        /// 把已排队的物体提交掉（只由 End 调用）。
        /// <para>
        /// <b>每段只按「纹理」切分</b>：贴图 sampler 不能进 UBO，只能走普通 uniform，所以同纹理连着的拼成一段；
        /// 逐笔 <see cref="ShaderPropertyBlock"/> 的数值属性与材质的 <see cref="Material.Effect"/>
        /// 默认属性合并到逐物体属性槽里（不带块时直接共享 Effect 引用；同一块被多个物体共用时只合并一次）：
        /// Cocos 模式把它们打包进 <c>UnityPerMaterial</c> 数组；Unity 模式下用于判定是否踢出 SRP Batcher 并按块去重成覆盖槽。
        /// 渲染状态已在 <see cref="Begin"/> 里下发过一次（批内不变），这里不再重复。
        /// </para>
        /// </summary>
        private int FlushQueued()
        {
            if (_batchItemCount == 0)
            {
                return 0;
            }

            if (_impl is null)
            {
                _batchItemCount = 0;
                return 0;
            }

            if (_sortMode != SpriteSortMode.Deferred)
            {
                Array.Sort(_batchItemList, 0, _batchItemCount);
            }

            Matrix4x4 transform = _transformProjection;
            int draws = 0;
            _mergeCache.Clear();
            _mergeScratchIndex = 0;

            int start = 0;
            while (start < _batchItemCount)
            {
                Texture2D texture = _batchItemList[start].Texture!;
                int end = start + 1;
                while (end < _batchItemCount && ReferenceEquals(_batchItemList[end].Texture, texture))
                {
                    end++;
                }

                int runLength = end - start;
                _drawBuffer.EnsureCapacity(runLength);
                for (int i = 0; i < runLength; i++)
                {
                    UrpBatchItem item = _batchItemList[start + i];
                    _drawBuffer[i] = item.Data;

                    // 合并 Effect 默认属性与该笔的 ShaderPropertyBlock（同名以块为准），供后端按策略打包或判定踢出批。
                    // 没有逐笔块时直接共享材质 Effect（只读引用），不必每个物体都清空 + 重拷一遍默认属性。
                    ShaderPropertyBlock? block = item.Properties;
                    if (block == null)
                    {
                        _activeProperties[i] = _material.Effect ?? _emptyProperties;
                    }
                    else if (_mergeCache.TryGetValue(block, out ShaderProperties? cached))
                    {
                        // 同一块被多个物体共用：合并结果相同，直接复用同一对象引用。
                        _activeProperties[i] = cached;
                    }
                    else
                    {
                        ShaderProperties merged = _materialProperties[_mergeScratchIndex++];
                        merged.ClearProperties();
                        if (_material.Effect != null)
                        {
                            merged.MergeFrom(_material.Effect);
                        }
                        merged.MergeFrom(block);
                        _mergeCache.Add(block, merged);
                        _activeProperties[i] = merged;
                    }
                    item.Reset();
                }

                // 逐物体缓冲在后端按需增长，所以这里不分块：两份 UBO 各整段一次上传 + N 次 drawElements。
                _device.Draw2D_URP(
                    _material, 
                    texture, 
                    _impl, 
                    transform, 
                    _drawBuffer, 
                    _activeProperties, 
                    runLength);

                draws += runLength;
                start = end;
            }

            _batchItemCount = 0;
            return draws;
        }

        /// <summary>排序键：与 <see cref="SpriteBatch"/> 一致。Texture 模式用 Texture.SortingKey，前后排序用 layerDepth。</summary>
        private float SortKeyFor(Texture2D texture, float layerDepth)
        {
            return _sortMode switch
            {
                SpriteSortMode.Texture => texture.SortingKey,
                SpriteSortMode.FrontToBack => layerDepth,
                SpriteSortMode.BackToFront => -layerDepth,
                _ => 0f,
            };
        }

        public void Dispose()
        {
            foreach (IShaderProgram? program in _programs.Values)
            {
                program?.Dispose();
            }
            _programs.Clear();
            _impl = null;
            _drawBuffer.Dispose();
        }

    }
}
