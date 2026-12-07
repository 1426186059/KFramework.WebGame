using System;
using Client.MirGraphics;
using KFramework.MonoGame;

/// <summary>
/// 独立的椭圆阴影贴图（对齐原版 Shadow.setType(false) 用的 RES.getRes("shadow")）。
/// 一张全局共用的径向渐变黑色椭圆，画在角色脚底；与普通精灵走同一条绘制通道，零切批、性能最好。
/// 原版那张 shadow.png 在 CDN 运行时配置里、本地参考资源未注册，故用程序生成等价的软边椭圆代替。
/// </summary>
public static class IndependentShadowTexture
{
    private const int W = 64, H = 48;   // 原 64×32（2:1 扁椭圆），改 64×48 让椭圆稍圆一点
    private static Texture2D _texture;
    private static readonly object _lock = new();

    /// <summary>取（按需生成）椭圆阴影纹理。中心 alpha≈0.75、边缘渐隐到 0。</summary>
    public static Texture2D Get()
    {
        if (_texture != null && !_texture.IsDisposed) return _texture;
        lock (_lock)
        {
            if (_texture != null && !_texture.IsDisposed) return _texture;
            if (DXManager.GDevice == null) return null;

            byte[] rgba = new byte[W * H * 4];
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    // 归一化到 [-1,1]，椭圆距离平方
                    float nx = (x + 0.5f) / W * 2f - 1f;
                    float ny = (y + 0.5f) / H * 2f - 1f;
                    float d = nx * nx + ny * ny;
                    // 中心 0.75 alpha（原 0.5 太浅），边缘平滑渐隐
                    float a = d >= 1f ? 0f : (1f - d) * (1f - d) * 0.75f;
                    int i = (y * W + x) * 4;
                    rgba[i] = 0; rgba[i + 1] = 0; rgba[i + 2] = 0;
                    rgba[i + 3] = (byte)Math.Clamp(a * 255f, 0f, 255f);
                }
            }
            _texture = DXManager.GDevice.CreateTexture(W, H, rgba, MirTextureSettings.Default);
            return _texture;
        }
    }

    /// <summary>阴影在世界坐标里的宽高（像素）：原 48×24 太小太扁，放大到 72×56、比例约 1.3:1。</summary>
    public const int ShadowWidth = 72;
    public const int ShadowHeight = 56;

    /// <summary>在脚底画独立椭圆阴影。screenX/screenY 是角色脚底点，scale 为角色缩放。</summary>
    public static void Draw(int screenX, int screenY, float scale = 1f)
    {
        var tex = Get();
        if (tex == null) return;
        int w = (int)(ShadowWidth * scale);
        int h = (int)(ShadowHeight * scale);
        // 椭圆中心对齐脚底：原来 +h*0.15 下压，放大到 h=56 后偏移 ~8px 显得偏下，去掉下压
        var dst = new RectangleF(screenX - w / 2f, screenY - h / 2f, w, h);
        DXManager.Draw(tex, new Rectangle(0, 0, W, H), dst, CommonColor.White,
                       KFramework.MonoGame.BlendState.NonPremultiplied);
    }
}
