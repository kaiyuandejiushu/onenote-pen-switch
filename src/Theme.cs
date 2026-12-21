// OneNotePenSwitch v3 - 主题与自绘控件 (苹果风)
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace OneNotePenSwitch
{
    internal static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(245, 245, 247);          // #F5F5F7
        public static readonly Color Card = Color.White;
        public static readonly Color CardBorder = Color.FromArgb(229, 229, 234);  // #E5E5EA
        public static readonly Color Text = Color.FromArgb(29, 29, 31);           // #1D1D1F
        public static readonly Color TextDim = Color.FromArgb(134, 134, 139);     // #86868B
        public static readonly Color Accent = Color.FromArgb(0, 122, 255);        // #007AFF
        public static readonly Color Green = Color.FromArgb(52, 199, 89);         // #34C759
        public static readonly Color TrackOff = Color.FromArgb(233, 233, 235);    // #E9E9EB
        public static readonly Color CardHover = Color.FromArgb(245, 249, 255);   // 悬停浅蓝灰
        public static readonly Color AccentBorder = Color.FromArgb(150, 190, 255); // 悬停描边

        public static Font F(float size, FontStyle st = FontStyle.Regular)
        {
            try { return new Font("Segoe UI", size, st); }
            catch { return new Font("Microsoft YaHei UI", size, st); }
        }

        public static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            if (radius <= 0 || r.Width <= 0 || r.Height <= 0) { p.AddRectangle(r); return p; }
            float d = radius * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    internal sealed class Card : Panel
    {
        private bool _hover;
        public bool Hover { get { return _hover; } set { if (_hover != value) { _hover = value; Invalidate(); } } }

        public Card()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Bg);
            using (var path = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 12))
            using (var b = new SolidBrush(_hover ? Theme.CardHover : Theme.Card))
            using (var pen = new Pen(_hover ? Theme.AccentBorder : Theme.CardBorder))
            {
                g.FillPath(b, path);
                g.DrawPath(pen, path);
            }
            base.OnPaint(e);
        }
    }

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
            using (var b = new SolidBrush(_on ? Theme.Green : Theme.TrackOff))
                g.FillPath(b, p);
            int d = Height - 6;
            int x = _on ? Width - d - 3 : 3;
            using (var b = new SolidBrush(Color.White))
                g.FillEllipse(b, x, 3, d, d);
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
            using (var b = new SolidBrush(Theme.TrackOff)) g.FillPath(b, p);
            double t = (double)(_value - _min) / (_max - _min);
            int half = Height / 2;
            int cx = half + (int)(t * (Width - Height));
            using (var p = Theme.RoundedRect(new RectangleF(0, y, cx, h), h / 2f))
            using (var b = new SolidBrush(Theme.Accent)) g.FillPath(b, p);
            using (var b = new SolidBrush(Color.White))
            using (var pen = new Pen(Theme.CardBorder))
            {
                g.FillEllipse(b, cx - half, 0, Height, Height);
                g.DrawEllipse(pen, cx - half, 0, Height, Height);
            }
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
            using (var b = new SolidBrush(_bg)) g.FillPath(b, p);
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
