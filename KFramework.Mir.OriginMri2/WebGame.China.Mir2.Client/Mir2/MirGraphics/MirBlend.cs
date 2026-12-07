using KFramework.MonoGame;

namespace Client.MirGraphics
{
    /// <summary>
    /// 传奇用到的混合模式枚举（游戏层统一抽象）。引擎实际混合态是 <see cref="BlendState"/>，
    /// 通过 <see cref="MirBlendExtensions.ToBlendState"/> 转换。游戏代码一律引用本枚举，不要再直接写 BlendState。
    /// <para>各值 → 引擎对应关系：</para>
    /// <list type="bullet">
    ///   <item><term>Normal</term><description>正常 alpha 合成 = 引擎 AlphaBlend（预乘混合：纹理上传时 RGB 已乘 alpha，源因子=One）。</description></item>
    ///   <item><term>Additive</term><description>加法发光 / 叠加 = 引擎 Additive（等价原版 SetBlend(true)）。</description></item>
    ///   <item><term>Multiply</term><description>乘法压暗 = 引擎 Multiply（传奇昼夜 / 光照系统把光照图乘回主画面）。</description></item>
    ///   <item><term>AlphaBlend</term><description>颜色源因子=One 的覆盖混合 = 引擎 AlphaBlend（源 rgb 须已由 shader 乘过 alpha，否则用 Normal）。</description></item>
    /// </list>
    /// </summary>
    public enum MirBlend
    {
        /// <summary>正常 alpha 合成（引擎 AlphaBlend，纹理预乘 alpha，源因子 One）。</summary>
        Normal,
        /// <summary>加法发光 / 叠加特效（引擎 Additive）。</summary>
        Additive,
        /// <summary>乘法压暗（引擎 Multiply；昼夜 / 光照）。</summary>
        Multiply,
        /// <summary>颜色源因子=One 的覆盖混合（引擎 AlphaBlend）。</summary>
        AlphaBlend,
    }

    /// <summary>
    /// MirBlend → 引擎 BlendState 的转换，集中在此一处；换引擎混合只改这里。
    /// </summary>
    public static class MirBlendExtensions
    {
        public static BlendState ToBlendState(this MirBlend blend) => blend switch
        {
            MirBlend.Normal => BlendState.AlphaBlend,
            // 预乘下 Additive(SrcAlpha,One) 会二次乘 alpha 导致发光偏暗 → 用 AdditiveFull(One,One)。
            MirBlend.Additive => Game.Current?.EngineRuntimeSetting.PremultiplyAlpha == true
                ? BlendState.AdditiveFull : BlendState.Additive,
            MirBlend.Multiply => BlendState.Multiply,
            MirBlend.AlphaBlend => BlendState.AlphaBlend,
            _ => BlendState.AlphaBlend,
        };
    }
}
