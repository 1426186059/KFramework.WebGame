using System.Runtime.InteropServices.JavaScript;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL2 后端 —— 渲染目标（FBO / renderbuffer / MSAA 解析）。
    /// </summary>
    internal sealed partial class WebGl20Backend
    {
        /// <summary>FBO 缓存：一组渲染目标绑定组合对应一个 FBO（照 MonoGame 的 glFramebuffers）。</summary>
        private readonly Dictionary<RenderTargetBinding[], JSObject> _glFramebuffers =
            new Dictionary<RenderTargetBinding[], JSObject>(new RenderTargetBindingArrayComparer());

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
                int max = JSBind_WEBGL20.GetParameterInt(JSBind_WEBGL20.MAX_SAMPLES);
                if (samples > max) samples = max;
                if (samples < 1) samples = 1;

                // MSAA 颜色 renderbuffer（RGBA8）
                JSObject colorRB = JSBind_WEBGL20.CreateRenderbuffer();
                JSBind_WEBGL20.BindRenderbuffer(JSBind_WEBGL20.RENDERBUFFER, colorRB);
                JSBind_WEBGL20.RenderbufferStorageMultisample(JSBind_WEBGL20.RENDERBUFFER, samples, JSBind_WEBGL20.RGBA8, width, height);
                renderTarget.GLColorRenderbuffer = colorRB;

                // MSAA FBO：颜色挂 multisample renderbuffer
                JSObject msFbo = JSBind_WEBGL20.CreateFramebuffer();
                JSBind_WEBGL20.BindFramebuffer(JSBind_WEBGL20.FRAMEBUFFER, msFbo);
                JSBind_WEBGL20.FramebufferRenderbuffer(JSBind_WEBGL20.FRAMEBUFFER, JSBind_WEBGL20.COLOR_ATTACHMENT0, JSBind_WEBGL20.RENDERBUFFER, colorRB);

                if (internalFormat != 0)
                {
                    JSObject depthRB = JSBind_WEBGL20.CreateRenderbuffer();
                    JSBind_WEBGL20.BindRenderbuffer(JSBind_WEBGL20.RENDERBUFFER, depthRB);
                    JSBind_WEBGL20.RenderbufferStorageMultisample(JSBind_WEBGL20.RENDERBUFFER, samples, internalFormat, width, height);
                    JSBind_WEBGL20.FramebufferRenderbuffer(JSBind_WEBGL20.FRAMEBUFFER, JSBind_WEBGL20.DEPTH_ATTACHMENT, JSBind_WEBGL20.RENDERBUFFER, depthRB);
                    renderTarget.GLDepthBuffer = depthRB;
                    // 照 MonoGame：Depth24Stencil8 时 stencil 与 depth 是同一个 renderbuffer。
                    renderTarget.GLStencilBuffer = depthFormat == DepthFormat.Depth24Stencil8 ? depthRB : null;
                }

                int st = JSBind_WEBGL20.CheckFramebufferStatus(JSBind_WEBGL20.FRAMEBUFFER);
                if (st != JSBind_WEBGL20.FRAMEBUFFER_COMPLETE)
                    Console.Error.WriteLine($"[KFramework.MonoGame] MSAA 帧缓冲不完整: 0x{st:X4}");
                renderTarget.GLMultiSampleFramebuffer = msFbo;

                // 解析 FBO：把可采样纹理挂上，resolve 时 blit 进来
                JSObject resolveFbo = JSBind_WEBGL20.CreateFramebuffer();
                JSBind_WEBGL20.BindFramebuffer(JSBind_WEBGL20.FRAMEBUFFER, resolveFbo);
                JSBind_WEBGL20.FramebufferTexture2D(JSBind_WEBGL20.FRAMEBUFFER, JSBind_WEBGL20.COLOR_ATTACHMENT0,
                    JSBind_WEBGL20.TEXTURE_2D, renderTarget.GLTexture, 0);
                int st2 = JSBind_WEBGL20.CheckFramebufferStatus(JSBind_WEBGL20.FRAMEBUFFER);
                if (st2 != JSBind_WEBGL20.FRAMEBUFFER_COMPLETE)
                    Console.Error.WriteLine($"[KFramework.MonoGame] 解析帧缓冲不完整: 0x{st2:X4}");
                renderTarget.GLResolveFramebuffer = resolveFbo;

                JSBind_WEBGL20.BindFramebuffer(JSBind_WEBGL20.FRAMEBUFFER, null);
                return;
            }

            if (internalFormat == 0)
            {
                renderTarget.GLDepthBuffer = null;
                renderTarget.GLStencilBuffer = null;
                return;
            }

            JSObject depth = JSBind_WEBGL20.CreateRenderbuffer();
            JSBind_WEBGL20.BindRenderbuffer(JSBind_WEBGL20.RENDERBUFFER, depth);
            JSBind_WEBGL20.RenderbufferStorage(JSBind_WEBGL20.RENDERBUFFER, internalFormat, width, height);

            renderTarget.GLDepthBuffer = depth;
            // 照 MonoGame：Depth24Stencil8 时 stencil 与 depth 是同一个 renderbuffer（GLES 无独立 stencil 格式）。
            renderTarget.GLStencilBuffer = depthFormat == DepthFormat.Depth24Stencil8 ? depth : null;
        }

        public void DeleteRenderTarget(IRenderTarget renderTarget)
        {
            if (renderTarget.GLColorRenderbuffer is { } colorRB)
            {
                JSBind_WEBGL20.DeleteRenderbuffer(colorRB);
                renderTarget.GLColorRenderbuffer = null;
            }
            if (renderTarget.GLMultiSampleFramebuffer is { } msFbo)
            {
                JSBind_WEBGL20.DeleteFramebuffer(msFbo);
                renderTarget.GLMultiSampleFramebuffer = null;
            }
            if (renderTarget.GLResolveFramebuffer is { } resolveFbo)
            {
                JSBind_WEBGL20.DeleteFramebuffer(resolveFbo);
                renderTarget.GLResolveFramebuffer = null;
            }

            if (renderTarget.GLDepthBuffer is { } depth)
                JSBind_WEBGL20.DeleteRenderbuffer(depth);
            renderTarget.GLDepthBuffer = null;
            renderTarget.GLStencilBuffer = null;

            List<RenderTargetBinding[]>? dead = null;
            foreach (KeyValuePair<RenderTargetBinding[], JSObject> pair in _glFramebuffers)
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
                if (_glFramebuffers.TryGetValue(key, out JSObject? framebuffer) && _glFramebuffers.Remove(key))
                    JSBind_WEBGL20.DeleteFramebuffer(framebuffer);
            }
        }

        /// <summary>建 / 复用并绑定当前渲染目标组合的 FBO（照 MonoGame 的 PlatformApplyRenderTargets）。</summary>
        public IRenderTarget ApplyRenderTargets(RenderTargetBinding[] bindings, int count)
        {
            var first = (IRenderTarget)bindings[0].RenderTarget!;

            // 多重采样：颜色是 multisample renderbuffer，渲染时直接绑 MSAA FBO，不走组合缓存，
            // 解析后才通过 GLResolveFramebuffer 写入 GLTexture。
            if (first.MultiSampleCount > 0 && first.GLMultiSampleFramebuffer is { } msFbo)
            {
                JSBind_WEBGL20.BindFramebuffer(JSBind_WEBGL20.FRAMEBUFFER, msFbo);
                return first;
            }

            if (!_glFramebuffers.TryGetValue(bindings, out JSObject? framebuffer))
            {
                framebuffer = JSBind_WEBGL20.CreateFramebuffer();
                JSBind_WEBGL20.BindFramebuffer(JSBind_WEBGL20.FRAMEBUFFER, framebuffer);

                // 深度 / 模板附件（照 MonoGame：Depth24Stencil8 时二者共用同一个 renderbuffer）。
                if (first.GLDepthBuffer is { } depth)
                    JSBind_WEBGL20.FramebufferRenderbuffer(JSBind_WEBGL20.FRAMEBUFFER, JSBind_WEBGL20.DEPTH_ATTACHMENT,
                        JSBind_WEBGL20.RENDERBUFFER, depth);
                if (first.GLStencilBuffer is { } stencil)
                    JSBind_WEBGL20.FramebufferRenderbuffer(JSBind_WEBGL20.FRAMEBUFFER, JSBind_WEBGL20.STENCIL_ATTACHMENT,
                        JSBind_WEBGL20.RENDERBUFFER, stencil);

                for (int i = 0; i < count; i++)
                {
                    var target = (IRenderTarget)bindings[i].RenderTarget!;
                    JSBind_WEBGL20.FramebufferTexture2D(JSBind_WEBGL20.FRAMEBUFFER, JSBind_WEBGL20.COLOR_ATTACHMENT0 + i,
                        JSBind_WEBGL20.TEXTURE_2D, target.GLTexture, 0);
                }

                int status = JSBind_WEBGL20.CheckFramebufferStatus(JSBind_WEBGL20.FRAMEBUFFER);
                if (status != JSBind_WEBGL20.FRAMEBUFFER_COMPLETE)
                    Console.Error.WriteLine($"[KFramework.MonoGame] Framebuffer 不完整: 0x{status:X4}");

                _glFramebuffers.Add((RenderTargetBinding[])bindings.Clone(), framebuffer);
            }
            else
            {
                JSBind_WEBGL20.BindFramebuffer(JSBind_WEBGL20.FRAMEBUFFER, framebuffer);
            }

            return first;
        }

        public void ApplyDefaultRenderTarget()
        {
            JSBind_WEBGL20.BindFramebuffer(JSBind_WEBGL20.FRAMEBUFFER, null);
        }

        /// <summary>把多重采样帧缓冲解析到可采样纹理（照 MonoGame 的 PlatformResolveRenderTargets）。</summary>
        public void ResolveRenderTarget(IRenderTarget rt)
        {
            if (rt.MultiSampleCount <= 0) return;
            if (rt.GLMultiSampleFramebuffer is not { } ms || rt.GLResolveFramebuffer is not { } resolve) return;

            JSBind_WEBGL20.BindFramebuffer(JSBind_WEBGL20.READ_FRAMEBUFFER, ms);
            JSBind_WEBGL20.BindFramebuffer(JSBind_WEBGL20.DRAW_FRAMEBUFFER, resolve);
            JSBind_WEBGL20.BlitFramebuffer(
                0, 0, rt.Width, rt.Height, 0, 0, rt.Width, rt.Height,
                JSBind_WEBGL20.COLOR_BUFFER_BIT, JSBind_WEBGL20.LINEAR);
            JSBind_WEBGL20.BindFramebuffer(JSBind_WEBGL20.READ_FRAMEBUFFER, null);
            JSBind_WEBGL20.BindFramebuffer(JSBind_WEBGL20.DRAW_FRAMEBUFFER, null);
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
