namespace KFramework.MonoGameExtend
{
    public class KUIBase : KWidget
    {
        /// <summary>是否已完成初始化，保证 Init() 只执行一次。</summary>
        protected bool bInit = false;

        /// <summary>
        /// 内部初始化：页面布局、子控件创建与事件订阅都写在这里。
        /// 只能由派生类构造函数（依赖赋值完成后）或 <see cref="Show"/> 在内部调用，不对任意外部代码开放。
        /// </summary>
        protected virtual void Init()
        {
            if (bInit) return;
            bInit = true;
        }

        /// <summary>显示界面：首次显示时自动初始化（Init 只会执行一次）。</summary>
        public virtual void Show()
        {
            Init();
            this.Visible = true;
        }

        public virtual void Hide()
        {
            this.Visible = false;
        }

        public override void Update()
        {

        }
    }
}
