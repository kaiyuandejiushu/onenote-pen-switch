// OneNotePenSwitch v3 - 拖动时跟随光标的"浮起胶囊" (分层窗口: 逐像素 alpha, 圆角 + 阴影; 不抢焦点/不拦截鼠标)
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OneNotePenSwitch
{
    internal sealed class DragGhost : Form
    {
        private const int ShadowPad = 14;   // 位图四周留白 (阴影)
        private const int ChipY = 12;       // 胶囊在位图中的 y
        private IntPtr _memDc, _dib, _oldDib;
        private int _w, _h;

        private DragGhost(Bitmap bmp)
        {
            _w = bmp.Width; _h = bmp.Height;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Size = bmp.Size;
            Location = new Point(-3000, -3000);

            // 建 32bpp 顶向下 DIB, 把预乘 alpha 的像素整块拷进去, 供 UpdateLayeredWindow 使用
            _memDc = Native.CreateCompatibleDC(IntPtr.Zero);
            var bi = new Native.BITMAPINFOHEADER { biSize = 40, biWidth = _w, biHeight = -_h, biPlanes = 1, biBitCount = 32, biCompression = 0 };
            IntPtr bits;
            _dib = Native.CreateDIBSection(IntPtr.Zero, ref bi, 0, out bits, IntPtr.Zero, 0);
            _oldDib = Native.SelectObject(_memDc, _dib);
            var bd = bmp.LockBits(new Rectangle(0, 0, _w, _h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            var row = new byte[_w * 4];
            for (int y = 0; y < _h; y++)
            {
                Marshal.Copy(new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), row, 0, row.Length);
                Marshal.Copy(row, 0, new IntPtr(bits.ToInt64() + (long)y * row.Length), row.Length);
            }
            bmp.UnlockBits(bd);
            bmp.Dispose();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _memDc != IntPtr.Zero)
            {
                Native.SelectObject(_memDc, _oldDib);
                Native.DeleteObject(_dib);
                Native.DeleteDC(_memDc);
                _memDc = IntPtr.Zero;
            }
            base.Dispose(disposing);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.Style = unchecked((int)0x80000000);   // WS_POPUP
                cp.ExStyle |= 0x00000080 | 0x08000000 | 0x00000020 | 0x00080000;   // TOOLWINDOW | NOACTIVATE | TRANSPARENT | LAYERED
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e) { }

        public static DragGhost ForKey(BindingTemplate t)
        {
            var bmp = NewBitmap(KeyCard.ChipW, KeyCard.ChipH);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                DrawShadow(g, KeyCard.ChipW, KeyCard.ChipH);
                DrawChip(g, KeyCard.ChipW, KeyCard.ChipH);
                KeyCard.DrawChipText(g, new RectangleF(ShadowPad, ChipY, KeyCard.ChipW, KeyCard.ChipH), t, Theme.ChevRest, false);
            }
            return new DragGhost(bmp);
        }

        public static DragGhost ForCycle(string label)
        {
            var bmp = NewBitmap(CycleChip.ChipW, CycleChip.ChipH);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                DrawShadow(g, CycleChip.ChipW, CycleChip.ChipH);
                DrawChip(g, CycleChip.ChipW, CycleChip.ChipH);
                CycleChip.DrawChipText(g, new RectangleF(ShadowPad, ChipY, CycleChip.ChipW, CycleChip.ChipH), label, false, true);
            }
            return new DragGhost(bmp);
        }

        private static Bitmap NewBitmap(int w, int h)
        {
            return new Bitmap(w + ShadowPad * 2, h + ChipY + ShadowPad, PixelFormat.Format32bppPArgb);
        }

        private static void DrawShadow(Graphics g, int w, int h)
        {
            for (int i = 7; i >= 0; i--)
            {
                int a = i < 2 ? 22 : (i < 4 ? 14 : 8);
                using (var p = Theme.RoundedRect(new RectangleF(ShadowPad - i, ChipY - i + 3, w + 2 * i, h + 2 * i), 10 + i))
                    g.FillPath(Theme.B(Color.FromArgb(a, 0, 0, 0)), p);
            }
        }

        private static void DrawChip(Graphics g, int w, int h)
        {
            using (var p = Theme.RoundedRect(new RectangleF(ShadowPad, ChipY, w, h), 10))
            {
                g.FillPath(Theme.B(Color.White), p);
                g.DrawPath(Theme.P(Theme.GhostBorder), p);
            }
        }

        // 让胶囊左上角对准 cursor - grab
        public void ShowAt(Point cursor, Point grab)
        {
            int x = cursor.X - grab.X - ShadowPad;
            int y = cursor.Y - grab.Y - ChipY;
            if (!Visible) Show();
            var dst = new Native.POINT(x, y);
            var size = new Native.SIZE(_w, _h);
            var src = new Native.POINT(0, 0);
            var blend = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
            Native.UpdateLayeredWindow(Handle, IntPtr.Zero, ref dst, ref size, _memDc, ref src, 0, ref blend, 2);
        }
    }
}
