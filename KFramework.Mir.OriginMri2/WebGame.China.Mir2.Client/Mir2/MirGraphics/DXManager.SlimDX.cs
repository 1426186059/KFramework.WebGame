using KFramework.MonoGame;

namespace Client.MirGraphics
{
    /// <summary>
    /// 旧 D3D9 兼容层（原 Shims/SlimDX.cs）收拢为 DXManager 的嵌套类型。
    /// 这些类型只是把 Texture/Surface/Device/Line 映射到引擎的 RenderTarget2D/Texture2D，
    /// 没有真实 SlimDX 依赖；上层统一写 DXManager.Texture / DXManager.Surface 等。
    /// </summary>
    public partial class DXManager
    {
        /// <summary>离屏渲染目标 / 普通纹理的轻量包装（原 SlimDX.Direct3D9.Texture）。</summary>
        public class Texture
        {
            public int Width, Height;
            public bool Disposed;

            internal RenderTarget2D? RenderTarget;
            internal Texture2D? PlainTexture;

            public Texture(DeviceShim device, int width, int height, int levels, Usage usage, Format format, Pool pool)
            {
                Width = width; Height = height; Disposed = false;
                if (usage == Usage.RenderTarget && width > 0 && height > 0)
                {
                    var g = GDevice;
                    if (g != null)
                    {
                        RenderTarget = new RenderTarget2D(
                            g, width, height, MirTextureSettings.Default,
                            DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
                    }
                }
            }

            public Surface GetSurfaceLevel(int level) => new Surface(this);

            public void Dispose()
            {
                if (Disposed) return;
                if (RenderTarget != null) { RenderTarget.Dispose(); RenderTarget = null; }
                if (PlainTexture != null) { PlainTexture.Dispose(); PlainTexture = null; }
                Disposed = true;
            }
        }

        /// <summary>离屏渲染目标表面：持有其所属 Texture，SetSurface 据此取出底层 RenderTarget2D。</summary>
        public class Surface
        {
            public Texture? Owner;
            public Surface(Texture owner) { Owner = owner; }
            public void Dispose() { Owner = null; }
        }

        public enum Format { A8R8G8B8 }
        public enum Usage { None, RenderTarget }
        public enum Pool { Managed, Default }
        public enum ClearFlags { Target }

        /// <summary>空壳设备：仅保留旧调用签名，实际转调 DXManager / GDevice。</summary>
        public class DeviceShim
        {
            public void BeginScene() { }
            public void EndScene() { }
            public void Present() { }
            public void Clear(ClearFlags f, Color c, float z, int s)
            {
                GDevice?.Clear(c);
            }

            public void SetRenderTarget(int i, Surface sf)
            {
                SetSurface(sf);
            }
        }

        /// <summary>线段绘制：转调 DXManager.DrawLines。</summary>
        public class LineShim
        {
            public float Width = 1F;
            public void Draw(Vector2[] points, Color color)
            {
                DrawLines(points, Width, color);
            }
        }
    }
}
