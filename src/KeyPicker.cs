// OneNotePenSwitch v3 - 功能选择面板 (点按键卡片的功能块弹出, 9 选 1)
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace OneNotePenSwitch
{
    internal sealed class KeyPickerForm : Form
    {
        private bool _activated;

        public KeyPickerForm(string keyName, string current, Action<string> onPick)
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            BackColor = Color.White;
            ClientSize = new Size(300, 44 + KeyTable.Catalog.Length * 38 + 10);
            KeyPreview = true;
            Region = new Region(Theme.RoundedRect(new RectangleF(0, 0, Width, Height), 12));

            var head = new Label
            {
                Text = "更换 " + keyName + " 的功能", Font = Theme.F(10f, FontStyle.Bold),
                ForeColor = Theme.TextDim, BackColor = Color.White, AutoSize = true, Location = new Point(16, 13)
            };
            Controls.Add(head);

            int y = 44;
            foreach (var t in KeyTable.Catalog)
            {
                string id = t.Id;
                var row = new PickerRow(t.Name, t.Id == current) { Bounds = new Rectangle(8, y, ClientSize.Width - 16, 36) };
                row.Click += delegate { onPick(id); Close(); };
                Controls.Add(row);
                y += 38;
            }

            Activated += delegate { _activated = true; };
            Deactivate += delegate { if (_activated) Close(); };
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };
            Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 12))
                    e.Graphics.DrawPath(Theme.P(Theme.CardBorder), path);
            };
        }
    }

    // 选择面板里的一行 (悬停高亮 + 选中对勾)
    internal sealed class PickerRow : Control
    {
        private readonly string _text;
        private readonly bool _checked;
        private bool _hover;

        public PickerRow(string text, bool isChecked)
        {
            _text = text; _checked = isChecked;
            Text = text;   // 供 UI Automation / 读屏识别
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            MouseEnter += delegate { _hover = true; Invalidate(); };
            MouseLeave += delegate { _hover = false; Invalidate(); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.White);
            if (_hover)
            {
                using (var p = Theme.RoundedRect(new RectangleF(0, 0, Width, Height), 8))
                    g.FillPath(Theme.B(Theme.RowHover), p);
            }
            TextRenderer.DrawText(g, _text, Theme.F(11f), new Rectangle(10, 0, Width - 44, Height), Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            if (_checked)
            {
                int cx = Width - 24, cy = Height / 2;
                g.DrawLines(Theme.P(Theme.Accent, 2f), new[] { new PointF(cx - 4, cy), new PointF(cx - 1, cy + 4), new PointF(cx + 6, cy - 5) });
            }
        }
    }
}
