namespace KFramework.MonoGame.Setting
{
    /// <summary>
    /// 引擎浏览器侧全局设置：C# 与 TS(KFramework.TSEngine/src/JSEngineSetting.ts) 的桥接。
    /// 游戏启动时由 <see cref="Apply"/> 把默认值写入 TS；运行时切换设置后也调用 <see cref="Apply"/> 重新下发。
    /// 这样纹理解码等模块从 TS 全局读取设置，不必在每个 API 调用里透传参数。
    /// </summary>
    public static partial class JSEngineSetting
    {
        /// <summary>
        /// createImageBitmap 解码选项位标志（对应 TS 侧同名值）。
        /// 默认 0 = 浏览器默认解码（不传任何 ImageBitmapOptions）。
        /// </summary>
        [System.Flags]
        public enum BitmapDecodeFlags
        {
            None = 0,
            ColorSpaceNone = 1 << 0,    // colorSpaceConversion: 'none'（跳过浏览器色彩空间转换）
            PremultiplyNone = 1 << 1,   // premultiplyAlpha: 'none'
            Premultiply = 1 << 2,       // premultiplyAlpha: 'premultiply'
        }

        /// <summary>图片解码方案（int 枚举，与 TS 侧相同）：0 = createImageBitmap（Worker）；1 = &lt;img&gt; 标签解码（主线程）。</summary>
        public enum ImageDecodeMethod
        {
            CreateImageBitmap = 0,
            ImgElement = 1,
        }

        /// <summary>当前设置值（C# 侧权威副本）；改动后调 <see cref="Apply"/> 下发到 TS。</summary>
        public static BitmapDecodeFlags ImageBitmapOptionsFlags { get; set; }

        /// <summary>当前图片解码方案；改动后调 <see cref="Apply"/> 下发到 TS。</summary>
        public static ImageDecodeMethod ImageDecode { get; set; }

        /// <summary>把当前设置写入 TS 全局。游戏启动时调用一次；运行时切换后也调用以更新全局值。</summary>
        public static void Apply()
        {
            JSBind_JSEngineSetting.SetSettings((int)ImageBitmapOptionsFlags, (int)ImageDecode);
        }
    }
}
