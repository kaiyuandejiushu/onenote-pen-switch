// OneNotePenSwitch v3 - 循环画笔胶囊: 点箭头与相邻互换 / 按住拖动与任意胶囊互换
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace OneNotePenSwitch
{
    internal sealed class CycleChip : Control
    {
        public const int ChipW = 148, ChipH = 46;
        public const int ArrowL = 90, ArrowR = 118;   // 左/右箭头热区起点

        public readonly int Index;
        public readonly string Label;
        private bool _hover, _dragSource, _dropTarget;

        public bool DragSource { get { return _dragSource; } set { if (_dragSource != value) { _dragSource = value; Invalidate(); } } }
        public bool DropTarget { get { return _dropTarget; } set { if (_dropTarget != value) { _dropTarget = value; Invalidate(); } } }

        public CycleChip(int index, string label)
        {
            Index = index; Label = label; Text = label;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            MouseEnter += delegate { _hover = true; Invalidate(); };
            MouseLeave += delegate { _hover = false; Invalidate(); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Bg);

            if (_dropTarget)
            {
                using (var p = Theme.RoundedRect(new RectangleF(0, 0, Width, Height), 12))
                    g.FillPath(Theme.B(Theme.DropFill), p);
                using (var p = Theme.RoundedRect(new RectangleF(1.5f, 1.5f, Width - 3, Height - 3), 11))
                    g.DrawPath(Theme.P(Theme.Accent, 2f), p);
            }
            else if (_dragSource)
            {
                using (var p = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 12))
                {
                    g.FillPath(Theme.B(Theme.SlotFill), p);
                    g.DrawPath(Theme.P(Theme.SlotBorder), p);
                }
            }
            else
            {
                using (var p = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 12))
                {
                    g.FillPath(Theme.B(Theme.Card), p);
                    g.DrawPath(Theme.P(Theme.CardBorder), p);
                }
            }
            if (_dragSource) return;
            DrawChipText(g, new RectangleF(0, 0, Width, Height), Label, _hover, true);
        }

        public static void DrawChipText(Graphics g, RectangleF rect, string label, bool hover, bool arrows)
        {
            TextRenderer.DrawText(g, label, Theme.F(11f), new Rectangle((int)rect.X + 12, (int)rect.Y, 76, (int)rect.Height), Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            if (!arrows) return;
            Color c = hover ? Theme.Accent : Theme.TextDim;
            TextRenderer.DrawText(g, "‹", Theme.F(13f), new Rectangle((int)rect.X + ArrowL, (int)rect.Y, 28, (int)rect.Height), c, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, "›", Theme.F(13f), new Rectangle((int)rect.X + ArrowR, (int)rect.Y, 28, (int)rect.Height), c, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
