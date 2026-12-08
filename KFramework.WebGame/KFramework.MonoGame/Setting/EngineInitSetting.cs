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

        public static EngineInitSetting Default => new();

        public EngineInitSetting()
        {

        }

        /// <summary>
        /// 渲染后端。<see cref="GraphicsBackendKind.WebGPU"/> 的设备异步创建（requestAdapter / requestDevice），
        /// WebGL 2.0 / Canvas2D 同步创建。
        /// </summary>
        public GraphicsBackendKind Backend { get; init; } = GraphicsBackendKind.WebGL20;

        /// <summary>画布选择器或 DOM id（页面里没有时引擎自动建一块全屏画布）。</summary>
        public string CanvasSelector { get; init; } = "#game";

        /// <summary>
        /// 全局预乘 alpha：纹理上传（GPU 把 RGB×alpha）、顶点色（SpriteBatch premultiplyTint）、
        /// 清屏色（GraphicsDevice.Clear）统一按预乘处理，配套混合用 AlphaBlend（源因子 One）。
        /// 这是全局约定（不逐纹理设置），建上下文前定死、运行期不变；引擎默认 false（非预乘行为）。
        /// </summary>
        public bool PremultiplyAlpha { get; init; } = false;

        /// <summary>WebGL 2.0 后端专用上下文设置（getContext 的属性）。仅 Backend=WebGL20 时生效。</summary>
        public EngineInitSetting.WebGLSetting WebGL { get; init; } = new();

        /// <summary>WebGPU 后端专用上下文设置（context.configure / adapter 选项）。仅 Backend=WebGPU 时生效。</summary>
        public EngineInitSetting.WebGPUSetting WebGPU { get; init; } = new();

        /// <summary>Canvas2D 后端专用上下文设置（仅 Antialias，且 TS 侧无实际开关）。仅 Backend=Canvas2D 时生效。</summary>
        public EngineInitSetting.Canvas2DSetting Canvas2D { get; init; } = new();

        /// <summary>
        /// JS 引擎（浏览器侧）设置：纹理解码方案与解码选项。
        /// 构造 <see cref="Game"/> 时自动下发一次（必须早于任何纹理加载），之后运行期切换需自行再 Apply。
        /// </summary>
        public EngineInitSetting.JSEngineSetting JSEngine { get; init; } = new();
    }
}
