using KFramework.MonoGame;

/// <summary>纹理用途：决定加载时是否保留 CPU 像素副本（readable），集中在此便于后续扩展判断。</summary>
public enum MirTextureReadableUsage
{
    /// <summary>普通纹理：不需要 CPU 副本。</summary>
    Normal,
    /// <summary>模型帧图集：仅当阴影方案需要扫描像素清除烘焙阴影点时才需要。</summary>
    ModelFrame,
    /// <summary>UI 图集页：alpha 命中检测（透明像素不触发点击）始终需要 CPU 副本。</summary>
    AtlasHitTest,
}

/// <summary>
/// 传奇客户端所有纹理导入设置（TextureImportSetting）的统一入口。
/// 游戏代码一律从这里取预设，不直接引用引擎 TextureImportSetting.Default / ReadableTexture 等，
/// 便于集中调整采样 / 可读 / 寻址等约定。
/// <para>alpha 预乘是全局约定（见 EngineRuntimeSetting.PremultiplyAlpha），不在逐贴图设置里体现。</para>
/// </summary>
public static class MirTextureSettings
{
    /// <summary>
    /// 默认：RGBA8 + 最近邻 Point 采样 + Clamp + 不可读写。
    /// 精灵 / 文字 / 地图瓦片 / UI / 程序化占位图 / 字体图集等绝大多数纹理用。
    /// 不显式设 Sampler，沿用 SpriteBatch 全局采样器（全局固定 Point，文字/字形清晰）。
    /// </summary>
    public static readonly TextureImportSetting Default = new();

    /// <summary>
    /// 可读：在默认基础上保留 CPU 像素副本（支持 GetData）。
    /// CDN 图集需要按 alpha 命中检测（readable=true）时用，内存成本更高。
    /// </summary>
    public static readonly TextureImportSetting Readable = new() { Readable = true };

    /// <summary>
    /// 线性 + Repeat 寻址（LinearWrap）。供离屏渲染目标（SlimDX RenderTarget2D）/ 需要 UV 重复的纹理用。
    /// 原定义在 SlimDX.Texture.DefaultTextureImportSetting，合并到此处统一管理。
    /// </summary>
    public static readonly TextureImportSetting LinearWrap = new() { Sampler = SamplerState.LinearWrap };

    /// <summary>
    /// 统一的 readable 判定：加载纹理时是否保留 CPU 像素副本（内存成本更高、支持 GetData）。
    /// 集中所有判断条件，新增条件只在此处扩展，避免各调用点散落硬编码 readable: true。
    /// </summary>
    public static bool ShouldUseReadable(MirTextureReadableUsage usage)
    {
        switch (usage)
        {
            case MirTextureReadableUsage.Normal:
                return false;

            case MirTextureReadableUsage.ModelFrame:
                // 仅当全局阴影方案需要清除烘焙阴影点（Mode != Normal）时，OriginShadowRemover.Remove
                // 才会 GetData 读回像素；Normal 档不读，无需 CPU 副本。
                return OriginShadowRemover.ShouldRemove;

            case MirTextureReadableUsage.AtlasHitTest:
                // UI 图集页要按 alpha 命中检测（透明像素不触发点击），CPU 副本常驻。
                return true;

            default:
                return false;
        }
    }
}
