using System;
using SlimDX;

namespace Client.MirControls
{
    /// <summary>
    /// 原始传奇 HSliderSkin3 同款横向滑条：底图 set_jdtBg + 高亮 set_jdt + 滑块 set_jdtBtn(26x26)。
    /// 与 MirSlider 的区别：无两端箭头；高亮条随进度从 0 拉伸到滑块位置；点轨道直接跳转。
    /// 只负责视觉 + 交互，宿主用 SetValue(0..100) 喂入，拖动后收 ValueChanged(0..100)。
    /// </summary>
    public class MirSlider2 : MirControl
    {
        private readonly MirImageControl _track;
        private readonly MirImageControl _highlight;
        private readonly MirImageControl _thumb;

        public MirImageControl Track { get { return _track; } }
        public MirImageControl Highlight { get { return _highlight; } }
        public MirImageControl Thumb { get { return _thumb; } }

        private bool _captured;
        private int _grabOffset;
        private int _value;

        public event Action<MirSlider2, int> ValueChanged;

        public int Value
        {
            get { return _value; }
            set { SetValue(value); }
        }

        public MirSlider2()
        {
            _track = new MirImageControl
            {
                Parent = this,
                NotControl = true,
                AtlasNameKey = "y_common-sheet#set_jdtBg",
                AutoSize = false,
                DrawMode = MirImageDrawMode.NineGrid,
                BorderLeft = 12, BorderTop = 11, BorderRight = 1, BorderBottom = 1,
            };
            _highlight = new MirImageControl
            {
                Parent = this,
                NotControl = true,
                AtlasNameKey = "y_common-sheet#set_jdt",
                AutoSize = false,
            };
            _thumb = new MirImageControl
            {
                Parent = this,
                AtlasNameKey = "y_common-sheet#set_jdtBtn",
                AutoSize = true,
            };
            _thumb.MouseDown += OnThumbMouseDown;
            _thumb.MouseUp += OnThumbMouseUp;
            MouseDown += OnTrackMouseDown;
        }

        public void SetValue(int value)
        {
            int v = Math.Max(0, Math.Min(100, value));
            if (_value == v)
            {
                ApplyLayout();
                return;
            }

            _value = v;
            ApplyLayout();
        }

        protected override void OnSizeChanged()
        {
            base.OnSizeChanged();
            ApplyLayout();
        }

        private void ApplyLayout()
        {
            int w = Size.Width, h = Size.Height;
            if (w <= 0 || h <= 0)
            {
                return;
            }

            _track.Location = new Point(0, 0);
            _track.Size = new Size(w, h);

            int thumbW = _thumb.TrueSize.Width > 0 ? _thumb.TrueSize.Width : 26;
            int thumbH = _thumb.TrueSize.Height > 0 ? _thumb.TrueSize.Height : 26;
            if (thumbW > w)
            {
                thumbW = w;
            }

            int travel = w - thumbW;
            int thumbX = (int)Math.Round(travel * (_value / 100f));
            int thumbY = (h - thumbH) / 2;

            _highlight.Location = new Point(0, Math.Max(0, (h - 11) / 2));
            _highlight.Size = new Size(thumbX + thumbW / 2, 11);

            _thumb.Size = new Size(thumbW, thumbH);
            _thumb.Location = new Point(thumbX, thumbY);
        }

        public override bool IsMouseOver(Point p) => _captured || base.IsMouseOver(p);

        public override void OnMouseMove(MouseEventArgs e)
        {
            if (_captured)
            {
                ApplyValueFromMouse(e.X);
                return;
            }

            base.OnMouseMove(e);
        }

        public override void OnMouseUp(MouseEventArgs e)
        {
            if (_captured)
            {
                _captured = false;
            }

            base.OnMouseUp(e);
        }

        private void OnThumbMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            _captured = true;
            _grabOffset = e.X - _thumb.DisplayLocation.X;
        }

        private void OnThumbMouseUp(object sender, MouseEventArgs e)
        {
            _captured = false;
        }

        private void OnTrackMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || _captured)
            {
                return;
            }

            // 点在轨道上：滑块中心跳到鼠标处。
            int thumbW = _thumb.Size.Width > 0 ? _thumb.Size.Width : 26;
            _grabOffset = thumbW / 2;
            ApplyValueFromMouse(e.X);
        }

        private void ApplyValueFromMouse(int mouseX)
        {
            int w = Size.Width;
            int thumbW = _thumb.Size.Width > 0 ? _thumb.Size.Width : 26;
            int travel = w - thumbW;
            int desiredLeft = mouseX - _grabOffset - DisplayLocation.X;
            int newValue = travel > 0
                ? (int)Math.Round(desiredLeft / (float)travel * 100)
                : 0;
            newValue = Math.Max(0, Math.Min(100, newValue));
            if (newValue == _value)
            {
                return;
            }

            _value = newValue;
            ApplyLayout();
            ValueChanged?.Invoke(this, _value);
        }

        protected override void Deactivate()
        {
            _captured = false;
            base.Deactivate();
        }
    }
}
