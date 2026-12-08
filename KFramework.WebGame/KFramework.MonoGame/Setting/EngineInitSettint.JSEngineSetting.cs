namespace KFramework.MonoGame
{
    /// <summary>
    /// 引擎启动设置：只在构造 <see cref="Game"/> 时传入，一旦确定就不再变化（属性只用 init 赋值）。
    /// <para>
    /// 这里放"决定图形上下文怎么建、建完就改不了"的参数：后端、画布选择器，以及各后端专属的上下文设置（含抗锯齿）。
    /// 运行期可以改并重新生效的参数（呈现参数等）在 <see cref="EngineRuntimeSetting"/>。
    /// </para>
    /// </summary>
    public readonly partial struct EngineInitSetting
    {
        /// <summary>
        /// JS 引擎（浏览器侧）设置：纹理解码走哪条路（createImageBitmap / img 标签）、以及解码带哪些选项。
        /// <para>
        /// 这些值必须在加载任何纹理之前写进 TS 全局（纹理解码模块从 TS 全局读，不逐次透传参数），
        /// 所以属于"建好就定死"的启动期参数：<see cref="Game"/> 构造时自动 <see cref="JSEngineSetting.Apply"/> 一次，
        /// 游戏代码不必再手动调用。
        /// </para>
        /// <para>
        /// 运行期若要换解码组合（如对比不同解码结果），构造一个新的实例再 Apply 即可：
        /// <c>new EngineInitSetting.JSEngineSetting { ImageDecode = ... }.Apply();</c>
        /// </para>
        /// </summary>
        public readonly struct JSEngineSetting
        {
            public JSEngineSetting() { }

            /// <summary>
            /// createImageBitmap 解码选项位标志（对应 TS 侧同名值）。
            /// 默认 None = 浏览器默认解码（不传任何 ImageBitmapOptions）。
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

            /// <summary>createImageBitmap 解码选项位标志。</summary>
            public BitmapDecodeFlags ImageBitmapOptionsFlags { get; init; } = BitmapDecodeFlags.None;

            /// <summary>图片解码方案。</summary>
            public ImageDecodeMethod ImageDecode { get; init; } = ImageDecodeMethod.CreateImageBitmap;

            /// <summary>
            /// 把当前设置写入 TS 全局（JSEngineSetting.ts）。游戏启动时由 <see cref="Game"/> 自动调一次；
            /// 运行期切换解码组合后也需要再调一次。
            /// </summary>
            public void Apply()
            {
                JSBind_JSEngineSetting.SetSettings((int)ImageBitmapOptionsFlags, (int)ImageDecode);
            }
        }
    }
}
