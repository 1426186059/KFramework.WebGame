namespace KFramework.MonoGame
{
    /// <summary>
    /// 颜色空间（后端无关）：决定纹理/颜色在“伽马空间”还是“线性空间”中参与光照与混合。
    /// <para>
    /// Gamma：贴图字节已是 sRGB（伽马编码），着色器直接采样、直接混合，不做转换 —— 当前引擎的默认行为。
    /// Linear：贴图按线性光处理；若后端支持 sRGB 纹理/帧缓冲，采样时自动 sRGB→线性解码，光照在线性空间计算后
    /// 输出到 sRGB 帧缓冲再编码回伽马。当前后端实现仅记录该意图供格式映射与构建期使用（见各后端格式表）。
    /// </para>
    /// </summary>
    public enum ColorSpace
    {
        /// <summary>伽马空间（sRGB 直通，默认）。</summary>
        Gamma = 0,

        /// <summary>线性空间（线性光计算）。</summary>
        Linear = 1,
    }
}
