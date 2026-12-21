// OneNotePenSwitch v3 - 键位卡片: 键帽 F13 固定, 右侧功能胶囊可点按(选择面板) / 按住拖动(互换)
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace OneNotePenSwitch
{
    internal sealed class KeyCard : Control
    {
        public const int ChipX = 64, ChipY = 6, ChipW = 252, ChipH = 46;

        public readonly int Index;
        public readonly BindingTemplate Template;
        private bool _hover, _dragSource, _dropTarget;

        public bool DragSource { get { return _dragSource; } set { if (_dragSource != value) { _dragSource = value; Invalidate(); } } }
        public bool DropTarget { get { return _dropTarget; } set { if (_dropTarget != value) { _dropTarget = value; Invalidate(); } } }

        public KeyCard(int index, BindingTemplate t)
        {
            Index = index; Template = t;
            Text = "F" + (13 + index) + " " + t.Name;   // 供 UI Automation / 读屏识别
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

            // 卡片: 永远白底细灰边; 拖动落点才加蓝框
            using (var p = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 12))
            {
                g.FillPath(Theme.B(Theme.Card), p);
                g.DrawPath(Theme.P(Theme.CardBorder), p);
            }
            if (_dropTarget)
            {
                using (var p = Theme.RoundedRect(new RectangleF(1.5f, 1.5f, Width - 3, Height - 3), 11))
                    g.DrawPath(Theme.P(Theme.Accent, 2f), p);
            }

            // 键帽 (固定不动)
            using (var p = Theme.RoundedRect(new RectangleF(13.5f, 16.5f, 43, 25), 6))
            {
                g.FillPath(Theme.B(Theme.KeyCapFill), p);
                g.DrawPath(Theme.P(Theme.KeyCapBorder), p);
            }
            TextRenderer.DrawText(g, "F" + (13 + Index), Theme.F(10.5f, FontStyle.Bold), new Rectangle(14, 17, 42, 24),
                _dragSource ? Theme.TextFaint : Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            // 功能胶囊: 悬停只出浅灰底, 不整卡变色
            var chip = new RectangleF(ChipX, ChipY, ChipW, ChipH);
            if (_dragSource)
            {
                using (var p = Theme.RoundedRect(chip, 10))
                {
                    g.FillPath(Theme.B(Theme.SlotFill), p);
                    g.DrawPath(Theme.P(Theme.SlotBorder), p);
                }
                return;
            }
            if (_dropTarget)
            {
                using (var p = Theme.RoundedRect(chip, 10))
                    g.FillPath(Theme.B(Theme.DropFill), p);
            }
            else if (_hover)
            {
                using (var p = Theme.RoundedRect(chip, 10))
                    g.FillPath(Theme.B(Theme.HoverFill), p);
            }

            DrawChipText(g, chip, Template, _hover ? Theme.Accent : Theme.ChevRest, true);
        }

        // 胶囊里的文字 (卡片与拖动浮起块共用)
        public static void DrawChipText(Graphics g, RectangleF chip, BindingTemplate t, Color chevron, bool showChevron)
        {
            bool none = t.Id == KeyTable.NoneId;
            var nameFont = Theme.F(11f, FontStyle.Bold);
            int nx = (int)chip.X + 12;
            var ns = TextRenderer.MeasureText(g, t.Label, nameFont, new Size(1000, 100), TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, t.Label, nameFont, new Rectangle(nx, (int)chip.Y, 220, (int)chip.Height), none ? Theme.TextDim : Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            if (!string.IsNullOrEmpty(t.Note))
            {
                TextRenderer.DrawText(g, "· " + t.Note, Theme.F(10f), new Rectangle(nx + ns.Width + 8, (int)chip.Y, 150, (int)chip.Height), Theme.TextDim,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            if (!string.IsNullOrEmpty(t.Scope))
            {
                TextRenderer.DrawText(g, t.Scope, Theme.F(9f), new Rectangle((int)chip.Right - 97, (int)chip.Y, 60, (int)chip.Height),
                    t.Scope == "OneNote" ? Theme.Accent : Theme.TextDim,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            if (showChevron)
            {
                TextRenderer.DrawText(g, "›", Theme.F(14f), new Rectangle((int)chip.Right - 24, (int)chip.Y, 24, (int)chip.Height), chevron,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }
}
