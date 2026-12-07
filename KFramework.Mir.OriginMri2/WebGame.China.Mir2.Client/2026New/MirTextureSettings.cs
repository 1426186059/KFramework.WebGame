using KFramework.MonoGame;

/// <summary>
/// 传奇项目自己的纹理导入预设（不动引擎默认预设）。
/// alpha 预乘不在这里逐贴图设置——由 EngineRuntimeSetting.PremultiplyAlpha 全局统一控制，
/// 配合 MirBlend.Normal → BlendState.AlphaBlend（源因子 One 的预乘混合）。
/// 这里只放与采样 / 可读 / 寻址相关的预设。
/// </summary>
public static class MirTextureSettings
{
    /// <summary>
    /// 线性 + Repeat 寻址（LinearWrap）。供离屏渲染目标 / 需要 UV 重复的纹理用
    /// （原定义在 SlimDX.Texture.DefaultTextureImportSetting，合并到此处统一管理）。
    /// </summary>
    public static readonly TextureImportSetting LinearWrap = new() { Sampler = SamplerState.LinearWrap };
}
