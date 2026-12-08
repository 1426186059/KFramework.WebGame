namespace Client.MirGraphics
{
    /// <summary>
    /// 传奇用到的混合模式枚举（游戏层统一抽象）。
    /// 引擎 BlendState 的转换只在 DXManager 内部进行，上层绘制代码一律只引用本枚举，
    /// 不再出现 ToBlendState() 调用，也不直接写引擎 BlendState。
    /// <para>各值 → 引擎对应关系（见 DXManager.ToBlendState）：</para>
    /// <list type="bullet">
    ///   <item><term>Normal</term><description>正常 alpha 合成 = 引擎 AlphaBlend（预乘混合：纹理上传时 RGB 已乘 alpha，源因子=One）。</description></item>
    ///   <item><term>Additive</term><description>加法发光 / 叠加 = 引擎 Additive（预乘下用 AdditiveFull）。</description></item>
    ///   <item><term>Multiply</term><description>乘法压暗 = 引擎 Multiply。</description></item>
    ///   <item><term>AlphaBlend</term><description>颜色源因子=One 的覆盖混合 = 引擎 AlphaBlend。</description></item>
    ///   <item><term>Opaque</term><description>整像素覆盖不混合 = 引擎 Opaque（ControlTexture 上屏，防止半透明像素被二次混合）。</description></item>
    /// </list>
    /// </summary>
    public enum MirBlend
    {
        /// <summary>正常 alpha 合成（引擎 AlphaBlend，纹理预乘 alpha，源因子 One）。</summary>
        Normal,
        /// <summary>加法发光 / 叠加特效（引擎 Additive）。</summary>
        Additive,
        /// <summary>乘法压暗（引擎 Multiply）。</summary>
        Multiply,
        /// <summary>颜色源因子=One 的覆盖混合（引擎 AlphaBlend）。</summary>
        AlphaBlend,
        /// <summary>整像素覆盖，不做颜色混合（引擎 Opaque；离屏 RT 上屏用）。</summary>
        Opaque,
    }
}
