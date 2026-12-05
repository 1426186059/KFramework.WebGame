using System;

namespace KFramework.MonoGame
{
    /// <summary>
    /// 图形呈现参数（照 MonoGame 的 Microsoft.Xna.Framework.Graphics.PresentationParameters）。
    /// <para>
    /// Web 端后备缓冲宽高不在此处配置：真实尺寸始终来自画布，由 <see cref="GraphicsDevice.SyncCanvasSize"/> 同步。
    /// 构造函数里的 1×1 只是占位值，避免画布尚未同步时出现 0 尺寸。
    /// </para>
    /// </summary>
    public class PresentationParameters
    {

        /// <summary>默认呈现速率（照 MonoGame 的 DefaultPresentRate）。</summary>
        public const int DefaultPresentRate = 60;



        private DepthFormat depthStencilFormat;
        private SurfaceFormat backBufferFormat;
        private int backBufferHeight = 1;
        private int backBufferWidth = 1;
        private IntPtr deviceWindowHandle;
        private bool isFullScreen;
        private bool hardwareModeSwitch = true;



        /// <summary>创建一份全部为默认值的呈现参数（照 MonoGame 的构造函数会先 Clear）。</summary>
        public PresentationParameters()
        {
            Clear();
        }



        /// <summary>后备缓冲的像素格式。</summary>
        public SurfaceFormat BackBufferFormat
        {
            get { return backBufferFormat; }
            set { backBufferFormat = value; }
        }

        /// <summary>后备缓冲高度（像素）。</summary>
        public int BackBufferHeight
        {
            get { return backBufferHeight; }
            set { backBufferHeight = value; }
        }

        /// <summary>后备缓冲宽度（像素）。</summary>
        public int BackBufferWidth
        {
            get { return backBufferWidth; }
            set { backBufferWidth = value; }
        }

        /// <summary>后备缓冲的矩形范围（左上角恒为 0,0）。</summary>
        public Rectangle Bounds
        {
            get { return new Rectangle(0, 0, backBufferWidth, backBufferHeight); }
        }

        /// <summary>呈现后备缓冲的窗口句柄（Web 平台无意义，照 MonoGame 保留）。</summary>
        public IntPtr DeviceWindowHandle
        {
            get { return deviceWindowHandle; }
            set { deviceWindowHandle = value; }
        }

        /// <summary>后备缓冲的深度 / 模板格式。</summary>
        public DepthFormat DepthStencilFormat
        {
            get { return depthStencilFormat; }
            set { depthStencilFormat = value; }
        }

        /// <summary>是否全屏。</summary>
        public bool IsFullScreen
        {
            get { return isFullScreen; }
            set { isFullScreen = value; }
        }

        /// <summary>
        /// 为 true 时切全屏会做真正的显示模式切换；为 false 时改为「无边框最大化窗口」的软全屏。
        /// </summary>
        public bool HardwareModeSwitch
        {
            get { return hardwareModeSwitch; }
            set { hardwareModeSwitch = value; }
        }

        /// <summary>呈现间隔。</summary>
        public PresentInterval PresentationInterval { get; set; }

        /// <summary>屏幕方向。</summary>
        public DisplayOrientation DisplayOrientation { get; set; }

        /// <summary>
        /// 后备缓冲的内容保留策略：决定 <see cref="GraphicsDevice"/> 把画布设为渲染目标时是否清屏。
        /// 默认 <see cref="RenderTargetUsage.DiscardContents"/>（= 枚举 0），即切回画布会按
        /// <see cref="GraphicsDevice.DiscardColor"/> 清一次；设为
        /// <see cref="RenderTargetUsage.PreserveContents"/> 则保留已合成内容。
        /// </summary>
        public RenderTargetUsage RenderTargetUsage { get; set; }



        /// <summary>把所有属性重置为默认值（照 MonoGame 的 Clear）。</summary>
        public void Clear()
        {
            backBufferFormat = SurfaceFormat.Color;
            backBufferWidth = 1;
            backBufferHeight = 1;
            deviceWindowHandle = IntPtr.Zero;
            depthStencilFormat = DepthFormat.None;
            PresentationInterval = PresentInterval.Default;
            DisplayOrientation = DisplayOrientation.Default;
        }

        /// <summary>创建一份副本（照 MonoGame 的 Clone）。</summary>
        public PresentationParameters Clone()
        {
            PresentationParameters clone = new PresentationParameters();
            clone.backBufferFormat = this.backBufferFormat;
            clone.backBufferHeight = this.backBufferHeight;
            clone.backBufferWidth = this.backBufferWidth;
            clone.deviceWindowHandle = this.deviceWindowHandle;
            clone.depthStencilFormat = this.depthStencilFormat;
            clone.IsFullScreen = this.IsFullScreen;
            clone.HardwareModeSwitch = this.HardwareModeSwitch;
            clone.PresentationInterval = this.PresentationInterval;
            clone.DisplayOrientation = this.DisplayOrientation;
            clone.RenderTargetUsage = this.RenderTargetUsage;
            return clone;
        }

    }
}
