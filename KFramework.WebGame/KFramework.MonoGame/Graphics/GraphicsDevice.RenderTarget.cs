using System.Numerics;

namespace KFramework.MonoGame
{
    /// <summary>GraphicsDevice 的渲染目标 / 离屏渲染部分。</summary>
    public sealed partial class GraphicsDevice
    {
        // ---- 渲染目标状态（照 MonoGame 的 GraphicsDevice 渲染目标管理） ----

        /// <summary>当前绑定的渲染目标；长度固定为 4，只有前 RenderTargetCount 项有效（照 MonoGame）。</summary>
        private readonly RenderTargetBinding[] _currentRenderTargetBindings = new RenderTargetBinding[4];

        /// <summary>SetRenderTarget(单个) 用的临时数组（照 MonoGame，避免每次分配）。</summary>
        private readonly RenderTargetBinding[] _tempRenderTargetBinding = new RenderTargetBinding[1];

        private int _currentRenderTargetCount;
        // 照 MonoGame 的 GraphicsDevice：Intel 集显对「各分量非 0 即 255」的颜色有清屏硬件快路径，
        // 用紫色会触发性能告警，故 Release 用不透明黑；XNA4 传统的紫色只在 Debug 下保留。
#if DEBUG
        private static Color _discardColor = new Color(68, 34, 136, 255);
#else
        private static Color _discardColor = new Color(0, 0, 0, 255);
#endif
        /// <summary>
        /// 渲染目标在「被绑定」时清屏所用的颜色（照 MonoGame 的 GraphicsDevice.DiscardColor，静态属性）。
        /// 仅对 <see cref="RenderTargetUsage.DiscardContents"/> 的目标生效。
        /// <para>
        /// 默认值照 MonoGame：Debug 为 XNA4 传统的紫色，Release 为黑色（不透明）——
        /// MonoGame 的注释说明：Intel 集显对「分量全 0 或全 255」的清屏有硬件快路径，
        /// 用紫色会触发性能告警，故 Release 改用黑色。
        /// </para>
        /// </summary>
        public static Color DiscardColor
        {
            get { return _discardColor; }
            set { _discardColor = value; }
        }
        // ================================================================
        // 渲染目标 / 离屏渲染（照 MonoGame 的 GraphicsDevice + OpenGL 平台层）
        // ================================================================
        /// <summary>当前绑定的渲染目标数量；0 表示直接渲染到画布。</summary>
        public int RenderTargetCount => _currentRenderTargetCount;

        /// <summary>绑定单个渲染目标；传 null 回到画布（照 MonoGame 的 SetRenderTarget）。</summary>
        public void SetRenderTarget(RenderTarget2D? renderTarget)
        {
            if (renderTarget == null)
            {
                SetRenderTargets(Array.Empty<RenderTargetBinding>());
                return;
            }

            _tempRenderTargetBinding[0] = new RenderTargetBinding(renderTarget);
            SetRenderTargets(_tempRenderTargetBinding);
        }

        /// <summary>
        /// 同时绑定多个渲染目标（MRT，照 MonoGame 的 SetRenderTargets）；传空数组回到画布。
        /// </summary>
        public void SetRenderTargets(params RenderTargetBinding[] renderTargets)
        {
            ArgumentNullException.ThrowIfNull(renderTargets);
            if (renderTargets.Length > _currentRenderTargetBindings.Length)
                throw new ArgumentOutOfRangeException(nameof(renderTargets),
                    $"最多支持 {_currentRenderTargetBindings.Length} 个渲染目标。");

            // 与当前绑定完全一致则复用（照 MonoGame：避免重复 resolve / 重建绘制批）。
            if (_currentRenderTargetCount == renderTargets.Length)
            {
                bool isEqual = true;
                for (int i = 0; i < _currentRenderTargetCount; i++)
                {
                    if (!ReferenceEquals(_currentRenderTargetBindings[i].RenderTarget, renderTargets[i].RenderTarget))
                    {
                        isEqual = false;
                        break;
                    }
                }
                if (isEqual) return;
            }

            ApplyRenderTargets(renderTargets);
        }

        /// <summary>取当前绑定渲染目标的副本（照 MonoGame 的 GetRenderTargets）。</summary>
        public RenderTargetBinding[] GetRenderTargets()
        {
            var bindings = new RenderTargetBinding[_currentRenderTargetCount];
            Array.Copy(_currentRenderTargetBindings, bindings, _currentRenderTargetCount);
            return bindings;
        }

        /// <summary>真正切换渲染目标：解绑 → 重绑 → 同步视口 / 裁剪 → 按需清屏（照 MonoGame 的 ApplyRenderTargets）。</summary>
        internal void ApplyRenderTargets(RenderTargetBinding[]? renderTargets)
        {
            bool clearTarget;
            int renderTargetWidth;
            int renderTargetHeight;

            // 多重采样：切走之前先把当前绑定的 MSAA 目标 resolve 到纹理（否则离屏结果是未解析的多重采样缓冲）。
            if (_currentRenderTargetCount > 0)
            {
                for (int i = 0; i < _currentRenderTargetCount; i++)
                    Backend.ResolveRenderTarget((IRenderTarget)_currentRenderTargetBindings[i].RenderTarget!);
            }

            Array.Clear(_currentRenderTargetBindings, 0, _currentRenderTargetBindings.Length);

            if (renderTargets == null || renderTargets.Length == 0)
            {
                _currentRenderTargetCount = 0;
                Backend.ApplyDefaultRenderTarget();
                _metrics._targetCount++;                    // 照 MonoGame：绑回默认目标记一次

                // 目标换了，纹理单元绑定失效（照 MonoGame 的 Textures.Dirty()）；
                // 采样参数写在纹理对象上、随纹理存活，切 FBO 不会失效，无需重发。
                Textures.Clear();

                // 照 MonoGame 的 ApplyRenderTargets：切回画布是否清屏由后台缓冲的 RenderTargetUsage 决定
                //（默认 DiscardContents → 清屏）。多个离屏目标轮流回绑画布做合成时，把 PP 里的
                // RenderTargetUsage 设为 PreserveContents，才不会擦掉已合成的内容（清屏交给每帧显式 Clear）。
                clearTarget = PresentationParameters.RenderTargetUsage == RenderTargetUsage.DiscardContents;
                renderTargetWidth = PresentationParameters.BackBufferWidth;
                renderTargetHeight = PresentationParameters.BackBufferHeight;
            }
            else
            {
                _currentRenderTargetCount = renderTargets.Length;
                Array.Copy(renderTargets, _currentRenderTargetBindings, renderTargets.Length);
                _metrics._targetCount += renderTargets.Length;   // 照 MonoGame：按绑定数量累加

                IRenderTarget platformTarget = Backend.ApplyRenderTargets(_currentRenderTargetBindings, _currentRenderTargetCount);

                // 目标换了，纹理单元绑定失效（照 MonoGame 的 Textures.Dirty()）；
                // 采样参数写在纹理对象上、随纹理存活，切 FBO 不会失效，无需重发。
                Textures.Clear();

                renderTargetWidth = platformTarget.Width;
                renderTargetHeight = platformTarget.Height;
                clearTarget = platformTarget.RenderTargetUsage == RenderTargetUsage.DiscardContents;
            }

            // 视口与裁剪矩形跟随渲染目标尺寸（照 MonoGame）。
            Viewport = new Viewport(0, 0, renderTargetWidth, renderTargetHeight);
            Backend.SetScissor(0, 0, renderTargetWidth, renderTargetHeight);

            if (clearTarget) Clear(DiscardColor);
        }

        /// <summary>创建渲染目标的深度 / 模板附件（转发给后端，照 MonoGame 的 PlatformCreateRenderTarget）。</summary>
        internal void PlatformCreateRenderTarget(IRenderTarget renderTarget, int width, int height, DepthFormat depthFormat)
        {
            Backend.CreateRenderTarget(renderTarget, width, height, depthFormat);
        }

        /// <summary>释放渲染目标的附件，并丢弃引用到它的 FBO 缓存（转发给后端，照 MonoGame 的 PlatformDeleteRenderTarget）。</summary>
        internal void PlatformDeleteRenderTarget(IRenderTarget renderTarget)
        {
            Backend.DeleteRenderTarget(renderTarget);
        }

        /// <summary>渲染目标等内部资源用的排序键（照 MonoGame 的 sorting key 分配）。</summary>
        internal ulong NextSortingKey()
        {
            return _sortingKeySource++;
        }
    }
}
