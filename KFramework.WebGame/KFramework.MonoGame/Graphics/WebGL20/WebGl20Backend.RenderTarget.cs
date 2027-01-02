namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL2 后端 —— 渲染目标（FBO / renderbuffer / MSAA 解析）。
    /// </summary>
    internal sealed partial class WebGl20Backend
    {
        /// <summary>FBO 缓存：一组渲染目标绑定组合对应一个 FBO（照 MonoGame 的 glFramebuffers）。</summary>
        private readonly Dictionary<RenderTargetBinding[], int> _glFramebuffers =
            new Dictionary<RenderTargetBinding[], int>(new RenderTargetBindingArrayComparer());

        public void CreateRenderTarget(IRenderTarget renderTarget, int width, int height, DepthFormat depthFormat)
        {
            int internalFormat = depthFormat switch
            {
                DepthFormat.Depth16 => JSBind_WEBGL20.DEPTH_COMPONENT16,
                DepthFormat.Depth24 => JSBind_WEBGL20.DEPTH_COMPONENT24,
                DepthFormat.Depth24Stencil8 => JSBind_WEBGL20.DEPTH24_STENCIL8,
                _ => 0,
            };

            // —— 多重采样：颜色用 multisample renderbuffer，解析后写入纹理 ——
            if (renderTarget.MultiSampleCount > 0)
            {
                int samples = renderTarget.MultiSampleCount;
                int max = JSBind_WEBGL20.GetParameterInt(JSBind_WEBGL20.QUERY_MAX_SAMPLES);
                if (samples > max) samples = max;
                if (samples < 1) samples = 1;

                // MSAA 颜色 renderbuffer（RGBA8）
                int _jsHandle_colorRB = JSBind_WEBGL20.CreateRenderbuffer();
                JSBind_WEBGL20.BindRenderbuffer(JSBind_WEBGL20.RENDERBUFFER, _jsHandle_colorRB);
                JSBind_WEBGL20.RenderbufferStorageMultisample(JSBind_WEBGL20.RENDERBUFFER, samples, JSBind_WEBGL20.RGBA8, width, height);
                renderTarget._jsHandle_colorRenderbuffer = _jsHandle_colorRB;

                // MSAA FBO：颜色挂 multisample renderbuffer
                int _jsHandle_msFbo = JSBind_WEBGL20.CreateFramebuffer();
                JSBind_WEBGL20.BindFramebuffer(JSBind_WEBGL20.FRAMEBUFFER, _jsHandle_msFbo);
                JSBind_WEBGL20.FramebufferRenderbuffer(JSBind_WEBGL20.FRAMEBUFFER, JSBind_WEBGL20.COLOR_ATTACHMENT0, JSBind_WEBGL20.RENDERBUFFER, _jsHandle_colorRB);

                if (internalFormat != 0)
                {
                    int _jsHandle_depthRB = JSBind_WEBGL20.CreateRenderbuffer();
                    JSBind_WEBGL20.BindRenderbuffer(JSBind_WEBGL20.RENDERBUFFER, _jsHandle_depthRB);
                    JSBind_WEBGL20.RenderbufferStorageMultisample(JSBind_WEBGL20.RENDERBUFFER, samples, internalFormat, width, height);
                    JSBind_WEBGL20.FramebufferRenderbuffer(JSBind_WEBGL20.FRAMEBUFFER, JSBind_WEBGL20.DEPTH_ATTACHMENT, JSBind_WEBGL20.RENDERBUFFER, _jsHandle_depthRB);
                    renderTarget._jsHandle_depthBuffer = _jsHandle_depthRB;
                    renderTarget._jsHandle_stencilBuffer = depthFormat == DepthFormat.Depth24Stencil8 ? _jsHandle_depthRB : 0;
                }

                int st = JSBind_WEBGL20.CheckFramebufferStatus(JSBind_WEBGL20.FRAMEBUFFER);
                if (st != JSBind_WEBGL20.FRAMEBUFFER_COMPLETE)
                {
                    throw new Exception($"[KFramework.MonoGame] MSAA 帧缓冲不完整: 0x{st:X4}");
                }
                renderTarget._jsHandle_multiSampleFramebuffer = _jsHandle_msFbo;

                // 解析 FBO：把可采样纹理挂上，resolve 时 blit 进来
                int _jsHandle_resolveFbo = JSBind_WEBGL20.CreateFramebuffer();
                JSBind_WEBGL20.BindFramebuffer(JSBind_WEBGL20.FRAMEBUFFER, _jsHandle_resolveFbo);
                JSBind_WEBGL20.FramebufferTexture2D(
                    JSBind_WEBGL20.FRAMEBUFFER, 
                    JSBind_WEBGL20.COLOR_ATTACHMENT0,
                    JSBind_WEBGL20.TEXTURE_2D, 
                    renderTarget._jsHandle_texture, 
                    0);

                int st2 = JSBind_WEBGL20.CheckFramebufferStatus(JSBind_WEBGL20.FRAMEBUFFER);
                if (st2 != JSBind_WEBGL20.FRAMEBUFFER_COMPLETE)
                {
                    throw new Exception($"[KFramework.MonoGame] 解析帧缓冲不完整: 0x{st2:X4}");
                }

                renderTarget._jsHandle_resolveFramebuffer = _jsHandle_resolveFbo;
                JSBind_WEBGL20.BindFramebuffer(JSBind_WEBGL20.FRAMEBUFFER, 0);
                return;
            }

            if (internalFormat == 0)
            {
                renderTarget._jsHandle_depthBuffer = 0;
                renderTarget._jsHandle_stencilBuffer = 0;
                return;
            }

            int _jsHandle_depth = JSBind_WEBGL20.CreateRenderbuffer();
            JSBind_WEBGL20.BindRenderbuffer(JSBind_WEBGL20.RENDERBUFFER, _jsHandle_depth);
            JSBind_WEBGL20.RenderbufferStorage(JSBind_WEBGL20.RENDERBUFFER, internalFormat, width, height);

            renderTarget._jsHandle_depthBuffer = _jsHandle_depth;
            renderTarget._jsHandle_stencilBuffer = depthFormat == DepthFormat.Depth24Stencil8 ? _jsHandle_depth : 0;
        }

        public void DeleteRenderTarget(IRenderTarget renderTarget)
        {
            if (renderTarget._jsHandle_colorRenderbuffer != 0)
            {
                JSBind_WEBGL20.DeleteRenderbuffer(renderTarget._jsHandle_colorRenderbuffer);
                renderTarget._jsHandle_colorRenderbuffer = 0;
            }
            if (renderTarget._jsHandle_multiSampleFramebuffer != 0)
            {
                JSBind_WEBGL20.DeleteFramebuffer(renderTarget._jsHandle_multiSampleFramebuffer);
                renderTarget._jsHandle_multiSampleFramebuffer = 0;
            }
            if (renderTarget._jsHandle_resolveFramebuffer != 0)
            {
                JSBind_WEBGL20.DeleteFramebuffer(renderTarget._jsHandle_resolveFramebuffer);
                renderTarget._jsHandle_resolveFramebuffer = 0;
            }

            if (renderTarget._jsHandle_depthBuffer != 0)
            {
                JSBind_WEBGL20.DeleteRenderbuffer(renderTarget._jsHandle_depthBuffer);
            }

            renderTarget._jsHandle_depthBuffer = 0;
            renderTarget._jsHandle_stencilBuffer = 0;

            List<RenderTargetBinding[]>? dead = null;
            foreach (KeyValuePair<RenderTargetBinding[], int> pair in _glFramebuffers)
            {
                foreach (RenderTargetBinding binding in pair.Key)
                {
                    if (ReferenceEquals(binding.RenderTarget, renderTarget))
                    {
                        (dead ??= new List<RenderTargetBinding[]>()).Add(pair.Key);
                        break;
                    }
                }
            }

            if (dead is null) return;
            foreach (RenderTargetBinding[] key in dead)
            {
                if (_glFramebuffers.TryGetValue(key, out int _jsHandle_framebuffer) && _glFramebuffers.Remove(key))
                    JSBind_WEBGL20.DeleteFramebuffer(_jsHandle_framebuffer);
            }
        }

        /// <summary>建 / 复用并绑定当前渲染目标组合的 FBO（照 MonoGame 的 PlatformApplyRenderTargets）。</summary>
        public IRenderTarget ApplyRenderTargets(RenderTargetBinding[] bindings, int count)
        {
            ApplyFrontFace(true);

            var first = (IRenderTarget)bindings[0].RenderTarget!;

            // 多重采样：颜色是 multisample renderbuffer，渲染时直接绑 MSAA FBO，不走组合缓存，
            // 解析后才通过 _jsHandle_resolveFramebuffer 写入 _jsHandle_texture。
            int _jsHandle_msFbo = first._jsHandle_multiSampleFramebuffer;
            if (first.MultiSampleCount > 0 && _jsHandle_msFbo != 0)
            {
                JSBind_WEBGL20.BindFramebuffer(JSBind_WEBGL20.FRAMEBUFFER, _jsHandle_msFbo);
                return first;
            }

            if (!_glFramebuffers.TryGetValue(bindings, out int _jsHandle_framebuffer))
            {
                _jsHandle_framebuffer = JSBind_WEBGL20.CreateFramebuffer();
                JSBind_WEBGL20.BindFramebuffer(JSBind_WEBGL20.FRAMEBUFFER, _jsHandle_framebuffer);

                // 深度 / 模板附件（照 MonoGame：Depth24Stencil8 时二者共用同一个 renderbuffer）。
                if (first._jsHandle_depthBuffer != 0)
                    JSBind_WEBGL20.FramebufferRenderbuffer(JSBind_WEBGL20.FRAMEBUFFER, JSBind_WEBGL20.DEPTH_ATTACHMENT,
                        JSBind_WEBGL20.RENDERBUFFER, first._jsHandle_depthBuffer);
                if (first._jsHandle_stencilBuffer != 0)
                    JSBind_WEBGL20.FramebufferRenderbuffer(JSBind_WEBGL20.FRAMEBUFFER, JSBind_WEBGL20.STENCIL_ATTACHMENT,
                        JSBind_WEBGL20.RENDERBUFFER, first._jsHandle_stencilBuffer);

                for (int i = 0; i < count; i++)
                {
                    var target = (IRenderTarget)bindings[i].RenderTarget!;
                    JSBind_WEBGL20.FramebufferTexture2D(JSBind_WEBGL20.FRAMEBUFFER, JSBind_WEBGL20.COLOR_ATTACHMENT0 + i,
                        JSBind_WEBGL20.TEXTURE_2D, target._jsHandle_texture, 0);
                }

                int status = JSBind_WEBGL20.CheckFramebufferStatus(JSBind_WEBGL20.FRAMEBUFFER);
                if (status != JSBind_WEBGL20.FRAMEBUFFER_COMPLETE)
                    PrintTool.LogError($"[KFramework.MonoGame] Framebuffer 不完整: 0x{status:X4}");

                _glFramebuffers.Add((RenderTargetBinding[])bindings.Clone(), _jsHandle_framebuffer);
            }
            else
            {
                JSBind_WEBGL20.BindFramebuffer(JSBind_WEBGL20.FRAMEBUFFER, _jsHandle_framebuffer);
            }

            return first;
        }

        public void ApplyDefaultRenderTarget()
        {
            ApplyFrontFace(false);
            JSBind_WEBGL20.BindFramebuffer(JSBind_WEBGL20.FRAMEBUFFER, 0);
        }

        /// <summary>把多重采样帧缓冲解析到可采样纹理（照 MonoGame 的 PlatformResolveRenderTargets）。</summary>
        public void ResolveRenderTarget(IRenderTarget rt)
        {
            if (rt.MultiSampleCount <= 0) return;
            int _jsHandle_ms = rt._jsHandle_multiSampleFramebuffer;
            int _jsHandle_resolve = rt._jsHandle_resolveFramebuffer;
            if (_jsHandle_ms == 0 || _jsHandle_resolve == 0) return;

            JSBind_WEBGL20.BindFramebuffer(JSBind_WEBGL20.READ_FRAMEBUFFER, _jsHandle_ms);
            JSBind_WEBGL20.BindFramebuffer(JSBind_WEBGL20.DRAW_FRAMEBUFFER, _jsHandle_resolve);
            JSBind_WEBGL20.BlitFramebuffer(
                0, 0, rt.Width, rt.Height, 0, 0, rt.Width, rt.Height,
                JSBind_WEBGL20.COLOR_BUFFER_BIT, JSBind_WEBGL20.LINEAR);
            JSBind_WEBGL20.BindFramebuffer(JSBind_WEBGL20.READ_FRAMEBUFFER, 0);
            JSBind_WEBGL20.BindFramebuffer(JSBind_WEBGL20.DRAW_FRAMEBUFFER, 0);
        }

        /// <summary>渲染目标绑定组合的比较器（照 MonoGame 的 RenderTargetBindingArrayComparer）。</summary>
        private sealed class RenderTargetBindingArrayComparer : IEqualityComparer<RenderTargetBinding[]>
        {
            public bool Equals(RenderTargetBinding[]? first, RenderTargetBinding[]? second)
            {
                if (ReferenceEquals(first, second)) return true;
                if (first is null || second is null) return false;
                if (first.Length != second.Length) return false;

                for (int i = 0; i < first.Length; i++)
                {
                    // 照 MonoGame：只比渲染目标本身与切片，槽位为 null 的两项也算相等。
                    if (!ReferenceEquals(first[i].RenderTarget, second[i].RenderTarget)) return false;
                    if (first[i].ArraySlice != second[i].ArraySlice) return false;
                }
                return true;
            }

            public int GetHashCode(RenderTargetBinding[] array)
            {
                var hashCode = new HashCode();
                foreach (RenderTargetBinding binding in array)
                {
                    hashCode.Add(binding.RenderTarget?.GetHashCode() ?? 0);
                    hashCode.Add(binding.ArraySlice);
                }
                return hashCode.ToHashCode();
            }
        }
    }
}
