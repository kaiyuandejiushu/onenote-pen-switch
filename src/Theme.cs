// OneNotePenSwitch v3 - 主题: 颜色 + 字体/画刷/画笔缓存 + 圆角路径
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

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
        public static readonly Color HoverFill = Color.FromArgb(244, 244, 247);   // #F4F4F7 功能块悬停胶囊
        public static readonly Color DropFill = Color.FromArgb(234, 243, 255);    // #EAF3FF 拖动落点
        public static readonly Color SlotFill = Color.FromArgb(250, 250, 252);    // #FAFAFC 拖动后留下的空槽
        public static readonly Color SlotBorder = Color.FromArgb(230, 230, 235);  // #E6E6EB
        public static readonly Color KeyCapFill = Color.FromArgb(242, 242, 247);  // #F2F2F7 键帽
        public static readonly Color KeyCapBorder = Color.FromArgb(225, 225, 230); // #E1E1E6
        public static readonly Color TextFaint = Color.FromArgb(198, 198, 204);   // #C6C6CC 拖动中的标题
        public static readonly Color ChevRest = Color.FromArgb(176, 176, 184);    // #B0B0B8 静止状态箭头
        public static readonly Color GhostBorder = Color.FromArgb(210, 210, 216); // #D2D2D8 浮起胶囊描边
        public static readonly Color RowHover = Color.FromArgb(240, 246, 255);    // 选择面板悬停行

        // 字体/画刷/画笔是 GDI 资源, 控件释放不会释放它们; 全部按参数缓存复用, 避免每次绘制新建
        private static readonly Dictionary<int, Font> _fonts = new Dictionary<int, Font>();
        private static readonly Dictionary<int, SolidBrush> _brushes = new Dictionary<int, SolidBrush>();
        private static readonly Dictionary<int, Pen> _pens = new Dictionary<int, Pen>();
        private static readonly string _family = PickFamily();

        private static string PickFamily()
        {
            try { using (var f = new Font("Segoe UI", 9f)) { } return "Segoe UI"; }
            catch { return "Microsoft YaHei UI"; }
        }

        public static Font F(float size, FontStyle st = FontStyle.Regular)
        {
            int key = ((int)Math.Round(size * 100f) << 8) | (int)st;
            Font f;
            if (_fonts.TryGetValue(key, out f)) return f;
            f = new Font(_family, size, st);
            _fonts[key] = f;
            return f;
        }

        public static SolidBrush B(Color c)
        {
            int key = c.ToArgb();
            SolidBrush b;
            if (_brushes.TryGetValue(key, out b)) return b;
            b = new SolidBrush(c);
            _brushes[key] = b;
            return b;
        }

        // 统一圆头圆角, 线条边缘更柔和; 调用方不得 Dispose 返回的 Pen
        public static Pen P(Color c, float width = 1f)
        {
            int key = (c.ToArgb() << 8) | (int)Math.Round(width * 10f);
            Pen p;
            if (_pens.TryGetValue(key, out p)) return p;
            p = new Pen(c, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            _pens[key] = p;
            return p;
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
}
