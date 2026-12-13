namespace KFramework.MonoGame
{
    public readonly partial struct EngineInitSetting
    {
        /// <summary>
        /// Canvas2D 后端专用上下文设置。仅 Backend=Canvas2D 时生效。
        /// <para>
        /// Canvas2D 没有 WebGL/WebGPU 那样的上下文属性集合：浏览器自动处理几何抗锯齿，
        /// <c>getContext('2d', { alpha: false })</c> 与 <c>imageSmoothingEnabled = false</c> 目前是 TS 侧写死的。
        /// 这里只保留 <see cref="Antialias"/> 与另两个后端设置对称，供启动期统一读取；
        /// 若以后要把 alpha / imageSmoothing 暴露成可配项，需同步改 render_canvas2d.ts 的 init 签名。
        /// </para>
        /// </summary>
        public readonly struct Canvas2DSetting
        {
            public Canvas2DSetting() { }

            /// <summary>
            /// 画布抗锯齿开关：Canvas2D 没有对应的上下文开关（浏览器自行处理几何边缘），
            /// TS 侧仅记录该值，不影响实际渲染。保留它只为与 WebGL / WebGPU 设置对称。
            /// </summary>
            public bool Antialias { get; init; } = false;
        }
    }
}
