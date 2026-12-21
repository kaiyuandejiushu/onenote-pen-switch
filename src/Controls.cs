// OneNotePenSwitch v3 - 通用自绘控件: 开关 / 滑杆 / 按钮
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace OneNotePenSwitch
{
    internal sealed class ToggleSwitch : Control
    {
        private bool _on;
        public event EventHandler CheckedChanged;

        public bool Checked { get { return _on; } set { if (_on != value) { _on = value; Invalidate(); } } }

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Size = new Size(46, 28);
            Cursor = Cursors.Hand;
        }

        protected override void OnClick(EventArgs e)
        {
            _on = !_on; Invalidate();
            base.OnClick(e);
            if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Theme.RoundedRect(new RectangleF(0, 0, Width, Height), Height / 2f))
                g.FillPath(Theme.B(_on ? Theme.Green : Theme.TrackOff), p);
            int d = Height - 6;
            int x = _on ? Width - d - 3 : 3;
            g.FillEllipse(Theme.B(Color.White), x, 3, d, d);
        }
    }

    internal sealed class Slider : Control
    {
        private int _min = 150, _max = 1000, _value = 400;
        private bool _drag;
        public event EventHandler ValueChanged;

        public int Value { get { return _value; } set { _value = Clamp(value); Invalidate(); } }

        public Slider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Height = 28;
        }

        public void SetRange(int min, int max) { _min = min; _max = max; _value = Clamp(_value); }
        private int Clamp(int v) { return v < _min ? _min : (v > _max ? _max : v); }

        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _drag = true; SetFromX(e.X); } }
        protected override void OnMouseMove(MouseEventArgs e) { if (_drag) SetFromX(e.X); }
        protected override void OnMouseUp(MouseEventArgs e) { _drag = false; }

        private void SetFromX(int x)
        {
            int half = Height / 2;
            double t = (double)(x - half) / Math.Max(1, Width - Height);
            if (t < 0) t = 0; if (t > 1) t = 1;
            int v = _min + (int)Math.Round(t * (_max - _min));
            if (v != _value) { _value = v; Invalidate(); if (ValueChanged != null) ValueChanged(this, EventArgs.Empty); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            int h = 6, y = (Height - h) / 2;
            using (var p = Theme.RoundedRect(new RectangleF(0, y, Width, h), h / 2f))
                g.FillPath(Theme.B(Theme.TrackOff), p);
            double t = (double)(_value - _min) / (_max - _min);
            int half = Height / 2;
            int cx = half + (int)(t * (Width - Height));
            using (var p = Theme.RoundedRect(new RectangleF(0, y, cx, h), h / 2f))
                g.FillPath(Theme.B(Theme.Accent), p);
            g.FillEllipse(Theme.B(Color.White), cx - half, 0, Height, Height);
            g.DrawEllipse(Theme.P(Theme.CardBorder), cx - half, 0, Height, Height);
        }
    }

    internal sealed class FlatButton : Control
    {
        private readonly Color _bg;
        public FlatButton(string text, Color bg)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Text = text; _bg = bg; ForeColor = Color.White; Cursor = Cursors.Hand;
            Font = Theme.F(11f);
            Size = new Size(120, 34);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Theme.RoundedRect(new RectangleF(0, 0, Width, Height), 8))
                g.FillPath(Theme.B(_bg), p);
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
