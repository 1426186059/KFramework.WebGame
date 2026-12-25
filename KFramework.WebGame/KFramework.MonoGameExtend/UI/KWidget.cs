using KFramework.MonoGame;

namespace KFramework.MonoGameExtend
{
    /// <summary>
    /// UI 控件基类（锚点布局节点）。
    /// 重要约定：设置锚点相关属性时必须严格按以下顺序，否则布局计算结果不正确：
    ///     1. Pivot
    ///     2. MinMaxAnchor
    ///     3. AnchorOffset
    ///     4. AnchorPosition
    /// 原因：这些属性的 setter 相互依赖缓存状态——AnchorPosition 的 setter 会依据当前锚点矩形换算 LocalPosition
    /// 并回写 AnchorOffset；Pivot 的 setter 会按新旧中心点平移 LocalPosition；MinMaxAnchor / AnchorOffset
    /// 变化会触发布局重算，因此必须先固定 Pivot 与锚点范围，再修正偏移，最后指定位置。
    /// </summary>
    public class KWidget : KTransform
    {
        public KCamera Camera { get; set; } = KCamera.Main;

        /// <summary>
        /// 本控件绘制所用的批处理材质。非 null 会让 KCanvas 在绘制本节点及其子树（除非子树另有显式材质）时
        /// 切到一个独立的 SpriteBatch 段，从而支持多材质 / 遮罩（例如 KScrollView 用开启 ScissorTest 的材质做内容裁剪）。
        /// 默认 null = 继承当前批材质（沿用父节点的批）。
        /// </summary>
        public virtual Material BatchMaterial => null;

        private Vector2 _cacheSize;
        private Vector2 _cachePovit;
        private RectangleF _cacheMinMaxAnchor; //最小最大 锚点
        private AnchorRectOffset _cacheMinMaxAnchorOffset; //最小最大 锚点

        public KWidget()
        {
            Size = new Vector2(100, 100);
        }

        public Vector2 ScreenPosition
        {
            get
            {
                return Camera.WorldToScreen(WorldPosition);
            }
        }

        public Vector2 Size
        {
            get
            {
                return _cacheSize;
            }
            set
            {
                if (_cacheSize != value)
                {
                    _cacheSize = value;
                    UpdateAnchorOffset();
                    OnParentWidgetSizeChanged();
                }
            }
        }

        public Vector2 Anchor
        {
            set
            {
                MinMaxAnchor = RectangleF.MinMax(value, value);
            }
        }

        public RectangleF MinMaxAnchor
        {
            get { return _cacheMinMaxAnchor; }
            set
            {
                if (_cacheMinMaxAnchor != value)
                {
                    PrintTool.Assert(value.X >= 0 && value.X <= 1.0f);
                    PrintTool.Assert(value.Y >= 0 && value.Y <= 1.0f);
                    _cacheMinMaxAnchor = value;
                }
            }
        }

        public AnchorRectOffset AnchorOffset
        {
            get
            {
                return _cacheMinMaxAnchorOffset;
            }
            set
            {
                if (_cacheMinMaxAnchorOffset != value)
                {
                    _cacheMinMaxAnchorOffset = value;
                    this.UpdateRealRectangle();
                    this.OnParentWidgetSizeChanged();
                }
            }
        }

        public Vector2 AnchorPosition
        {
            get
            {
                RectangleF mAnchorRectangle = GetAnchorRectangle();
                return (Vector2)LocalPosition - mAnchorRectangle.Location;
            }
            set
            {
                RectangleF mAnchorRectangle = GetAnchorRectangle();
                LocalPosition = value + mAnchorRectangle.Location;
                UpdateAnchorOffset();
            }
        }
        
        public Vector2 Pivot
        {
            get
            {
                return _cachePovit;
            }
            set
            {
                if (value != _cachePovit)
                {
                    PrintTool.Assert(value.X >= 0 && value.X <= 1.0f);
                    PrintTool.Assert(value.Y >= 0 && value.Y <= 1.0f);

                    Vector2 lastPovit = _cachePovit;
                    _cachePovit = value;
                    LocalPosition += (Vector3)((_cachePovit - lastPovit) * Size);
                }
            }
        }

        private Vector2 GetParentWidgetSize()
        {
            if (GetParent<KWidget>() != null)
            {
                return GetParent<KWidget>().Size;
            }
            else
            {
                Viewport Screent = KSceneMgr.Game.GraphicsDevice.Viewport;
                return new Vector2(Screent.Width, Screent.Height);
            }
        }

        private Vector2 GetParentWidgetPivot()
        {
            if (GetParent<KWidget>() != null)
            {
                return GetParent<KWidget>().Pivot;
            }
            else
            {
                return Vector2.Zero;
            }
        }

        private RectangleF GetAnchorRectangle()
        {
            var mParentWidgetSize = GetParentWidgetSize();
            var mParentWidgetPivot = GetParentWidgetPivot();
            return new RectangleF(
                (MinMaxAnchor.Location - mParentWidgetPivot) * mParentWidgetSize,
                MinMaxAnchor.Size * mParentWidgetSize
                );
        }

        private RectangleF GetRealRectangle()
        {
            return new RectangleF((Vector2)LocalPosition - Pivot * Size, Size);
        }

        protected override void OnLocalPositionChanged()
        {
            UpdateAnchorOffset();
        }

        protected override void OnParentChanged()
        {
            UpdateRealRectangle();
            OnParentWidgetSizeChanged();
        }

        private void OnParentWidgetSizeChanged()
        {
            foreach (var v in ChildList)
            {
                if (v is KWidget)
                {
                    (v as KWidget).UpdateRealRectangle();
                }
            }
        }
        
        private void UpdateRealRectangle()
        {
            RectangleF mRealRectangle = new RectangleF();
            RectangleF mAnchorRectangle = GetAnchorRectangle();
            mRealRectangle.Left = mAnchorRectangle.Left + AnchorOffset.Left;
            mRealRectangle.Right = mAnchorRectangle.Right + AnchorOffset.Right;
            mRealRectangle.Top = mAnchorRectangle.Top + AnchorOffset.Top;
            mRealRectangle.Bottom = mAnchorRectangle.Bottom + AnchorOffset.Bottom;
            LocalPosition = mRealRectangle.Location + mRealRectangle.Size * Pivot;
            Size = mRealRectangle.Size;
        }

        private void UpdateAnchorOffset()
        {
            RectangleF mRealRectangle = GetRealRectangle();
            RectangleF mAnchorRectangle = GetAnchorRectangle();
            _cacheMinMaxAnchorOffset.Left = mRealRectangle.Left - mAnchorRectangle.Left;
            _cacheMinMaxAnchorOffset.Right = mRealRectangle.Right - mAnchorRectangle.Right;
            _cacheMinMaxAnchorOffset.Top = mRealRectangle.Top - mAnchorRectangle.Top;
            _cacheMinMaxAnchorOffset.Bottom = mRealRectangle.Bottom - mAnchorRectangle.Bottom;
        }

        public Vector2 LocalCenterPos
        {
            get { return (GetParentWidgetSize() - Size) / 2; }
        }

        public Vector2 LocalLeftPos
        {
            get { return new Vector2(0, (GetParentWidgetSize().Y - Size.Y) / 2); }
        }

        public Vector2 LocalTopPos
        {
            get { return new Vector2((GetParentWidgetSize().X - Size.X) / 2, 0); }
        }

        public Vector2 LocalRightPos
        {
            get { return new Vector2(GetParentWidgetSize().X - Size.X, (GetParentWidgetSize().Y - Size.Y) / 2); }
        }

        public Vector2 LocalBottomPos
        {
            get { return new Vector2((GetParentWidgetSize().X - Size.X) / 2, GetParentWidgetSize().Y - Size.Y); }
        }

        public Vector2 LocalTopLeftPos
        {
            get { return new Vector2(0, 0); }
        }

        public Vector2 LocalTopRightPos
        {
            get { return new Vector2(GetParentWidgetSize().X - Size.X, 0); }
        }

        public Vector2 LocalBottomRightPos
        {
            get { return GetParentWidgetSize() - Size; }
        }

        public Vector2 LocalBottomLeftPos
        {
            get { return new Vector2(0, GetParentWidgetSize().Y - Size.Y); }
        }

        public RectangleF GetWorldBound()
        {
            RectangleF target = new RectangleF(
                (WorldPosition - Size * Pivot * WorldScale),
                (Size * WorldScale));
            return target;
        }


        private const bool bDrawWidgetZone = false;

        private RectangleF GetWorldRectangle(RectangleF LocalRectangle)
        {
            var Location = Parent.LocalToWorld(LocalRectangle.Location);
            var Size = LocalRectangle.Size * WorldScale;
            return new RectangleF(Location, Size);
        }

        public void DrawWidgetZone(GameTime gameTime)
        {
            if (bDrawWidgetZone)
            {
                var batch = KSceneMgr.SpriteBatch;

                int nDrawType = 2;
                if (nDrawType == 1)
                {
                    Vector2 worldPos = WorldPosition;
                    Vector2 origin = Vector2.Zero;

                    RectangleF target = new RectangleF(
                        WorldPosition - Size * Pivot * WorldScale,
                        Size * WorldScale);

                    Color mColor = new Color(255, 255, 255, 200);
                    batch.DrawRect(
                        KDefaultRes.DefaultSprite.Texture,
                        target,
                        KDefaultRes.DefaultSprite.Rectangle,
                        mColor,
                        WorldRotation,
                        origin,
                        SpriteEffects.None,
                        0);
                }
                else if (nDrawType == 2)
                {
                    Vector2 worldPos = WorldPosition;
                    Vector2 origin = Vector2.Zero;

                    RectangleF target = GetWorldRectangle(GetAnchorRectangle());

                    Color mColor = new Color(0, 0, 0, 200);
                    batch.DrawRect(
                        KDefaultRes.DefaultSprite.Texture,
                        target,
                        KDefaultRes.DefaultSprite.Rectangle,
                        mColor,
                        WorldRotation,
                        origin,
                        SpriteEffects.None,
                        0);
                }

            }
        }
    }
}
