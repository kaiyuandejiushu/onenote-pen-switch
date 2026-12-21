// OneNotePenSwitch v3 - 苹果风设置窗口 (自绘 WinForms)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OneNotePenSwitch
{
    internal sealed class SettingsWindow : Form
    {
        private readonly Settings _settings;
        private readonly Action _onSave;
        private readonly Action _onReset;

        private Slider _holdSlider, _zoomSlider;
        private Label _holdVal, _zoomVal;
        private ToggleSwitch _autoStartToggle;
        private Panel _cycleRow;
        private int _keysY;
        private readonly List<Card> _keyCards = new List<Card>();

        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        public SettingsWindow(Settings settings, Action onSave, Action onReset)
        {
            _settings = settings;
            _onSave = onSave;
            _onReset = onReset;

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(720, 722);
            MinimumSize = new Size(720, 722);
            MaximumSize = new Size(720, 722);
            BackColor = Theme.Bg;
            ShowInTaskbar = true;
            KeyPreview = true;
            Region = new Region(Theme.RoundedRect(new RectangleF(0, 0, Width, Height), 16));

            MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); }
            };
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };

            BuildUi();
        }

        private Label MakeLabel(string text, Font f, Color fg, Color bg)
        {
            return new Label { Text = text, Font = f, ForeColor = fg, BackColor = bg, AutoSize = true };
        }

        private void MakeDraggable(Control c)
        {
            c.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); }
            };
        }

        private int AddSection(string text, int y)
        {
            var l = MakeLabel(text, Theme.F(12f, FontStyle.Bold), Theme.Text, Theme.Bg);
            l.Location = new Point(24, y);
            Controls.Add(l);
            return y + 34;
        }

        private void BuildUi()
        {
            // 顶部标题
            var title = MakeLabel("OneNote 快捷键", Theme.F(15f, FontStyle.Bold), Theme.Text, Theme.Bg);
            title.Location = new Point(24, 15);
            Controls.Add(title);
            MakeDraggable(title);

            var done = new FlatButton("完成", Theme.Accent) { Location = new Point(ClientSize.Width - 24 - 80, 12) };
            done.Size = new Size(80, 32);
            done.Click += delegate { Close(); };
            Controls.Add(done);

            int y = 58;

            // ---- 按键速查 (点击键位可更换功能) ----
            int secY = y;
            y = AddSection("按键", y);
            var hint = MakeLabel("点击键位更换功能，重复的功能自动对调", Theme.F(10f), Theme.TextDim, Theme.Bg);
            hint.Location = new Point(84, secY + 4);
            Controls.Add(hint);

            _keysY = y;
            RenderKeyCards();
            y = y + 4 * (58 + 14);

            // ---- 画笔循环 ----
            y = AddSection("画笔循环", y + 6);
            _cycleRow = new Panel { Location = new Point(24, y), Size = new Size(672, 46), BackColor = Theme.Bg };
            Controls.Add(_cycleRow);
            RenderCycle();
            y = y + 52;

            // ---- 偏好 ----
            y = AddSection("偏好", y + 6);
            _holdSlider = MakeSlider(200, 800, _settings.HoldMs);
            _holdVal = MakeLabel(_settings.HoldMs + " ms", Theme.F(11f), Theme.TextDim, Theme.Bg);
            AddPrefRow(y, "长按阈值", _holdSlider, _holdVal, delegate { _settings.HoldMs = _holdSlider.Value; _holdVal.Text = _holdSlider.Value + " ms"; _onSave(); });
            y += 52;

            _zoomSlider = MakeSlider(150, 500, _settings.ZoomIntervalMs);
            _zoomVal = MakeLabel(_settings.ZoomIntervalMs + " ms", Theme.F(11f), Theme.TextDim, Theme.Bg);
            AddPrefRow(y, "缩放速度", _zoomSlider, _zoomVal, delegate { _settings.ZoomIntervalMs = _zoomSlider.Value; _zoomVal.Text = _zoomSlider.Value + " ms"; _onSave(); });
            y += 52;

            var autoLbl = MakeLabel("开机自动启动", Theme.F(12f), Theme.Text, Theme.Bg);
            autoLbl.Location = new Point(24, y + 6);
            Controls.Add(autoLbl);
            _autoStartToggle = new ToggleSwitch { Location = new Point(24 + 170, y) };
            _autoStartToggle.Checked = AutoStart.IsEnabled();
            _autoStartToggle.CheckedChanged += delegate { AutoStart.SetEnabled(_autoStartToggle.Checked); };
            Controls.Add(_autoStartToggle);
            y += 46;

            // ---- 底部 ----
            var reset = MakeLabel("恢复默认设置", Theme.F(10f), Theme.Accent, Theme.Bg);
            reset.Cursor = Cursors.Hand;
            reset.Location = new Point(24, y + 4);
            reset.Click += delegate { _onReset(); RefreshUi(); };
            Controls.Add(reset);

            var ver = MakeLabel("v3.1.0 · github.com/kaiyuandejiushu/onenote-pen-switch", Theme.F(9f), Theme.TextDim, Theme.Bg);
            ver.Location = new Point(24, y + 26);
            Controls.Add(ver);
        }

        // ---- 键位卡片 (可点击更换功能) ----
        private void RenderKeyCards()
        {
            foreach (var c in _keyCards) { Controls.Remove(c); c.Dispose(); }
            _keyCards.Clear();

            const int cw = 328, ch = 58, gx = 16, gy = 14;
            for (int i = 0; i < KeyTable.KeyCount; i++)
            {
                int col = i % 2, row = i / 2;
                var t = KeyTable.Find(_settings.Bindings[i]) ?? KeyTable.Find(KeyTable.DefaultIds[i]);
                AddKeyCard(i, 24 + col * (cw + gx), _keysY + row * (ch + gy), cw, ch, t);
            }
        }

        private void AddKeyCard(int i, int x, int y, int w, int h, BindingTemplate t)
        {
            var card = new Card { Bounds = new Rectangle(x, y, w, h), Cursor = Cursors.Hand };
            var kids = new List<Control>();
            bool none = t.Id == KeyTable.NoneId;

            var k = MakeLabel("F" + (13 + i), Theme.F(13f, FontStyle.Bold), Theme.Text, Color.White);
            k.AutoSize = false; k.Size = new Size(52, h); k.Location = new Point(14, 0);
            k.TextAlign = ContentAlignment.MiddleLeft; k.Cursor = Cursors.Hand;
            card.Controls.Add(k); kids.Add(k);

            var a = MakeLabel(t.Label, Theme.F(11f, FontStyle.Bold), none ? Theme.TextDim : Theme.Text, Color.White);
            a.Location = new Point(66, 21); a.Cursor = Cursors.Hand;
            card.Controls.Add(a); kids.Add(a);

            if (!string.IsNullOrEmpty(t.Note))
            {
                var sz = TextRenderer.MeasureText(t.Label, a.Font);
                var n = MakeLabel("· " + t.Note, Theme.F(10f), Theme.TextDim, Color.White);
                n.Location = new Point(66 + sz.Width + 8, 23); n.Cursor = Cursors.Hand;
                card.Controls.Add(n); kids.Add(n);
            }

            if (!string.IsNullOrEmpty(t.Scope))
            {
                var tag = MakeLabel(t.Scope, Theme.F(9f), t.Scope == "OneNote" ? Theme.Accent : Theme.TextDim, Color.White);
                tag.AutoSize = false; tag.Size = new Size(60, 20);
                tag.Location = new Point(w - 96, (h - 20) / 2);
                tag.TextAlign = ContentAlignment.MiddleRight;
                card.Controls.Add(tag); kids.Add(tag);
            }

            var chev = MakeLabel("›", Theme.F(14f), Theme.TextDim, Color.White);
            chev.AutoSize = false; chev.Size = new Size(18, h); chev.Location = new Point(w - 26, 0);
            chev.TextAlign = ContentAlignment.MiddleCenter; chev.Cursor = Cursors.Hand;
            card.Controls.Add(chev); kids.Add(chev);

            EventHandler click = delegate { OpenPicker(i); };
            card.Click += click;
            card.MouseEnter += delegate { card.Hover = true; };
            card.MouseLeave += delegate { card.Hover = false; };
            foreach (var c in kids)
            {
                c.Click += click;
                c.MouseEnter += delegate { card.Hover = true; };
                c.MouseLeave += delegate { card.Hover = false; };
            }

            Controls.Add(card);
            _keyCards.Add(card);
        }

        private void OpenPicker(int keyIndex)
        {
            var card = keyIndex < _keyCards.Count ? _keyCards[keyIndex] : null;
            int pw = 300, ph = 44 + KeyTable.Catalog.Length * 38 + 10;
            int x = 0, y = 0;
            if (card != null)
            {
                var p = PointToScreen(new Point(card.Left, card.Top));
                bool onRight = card.Left > ClientSize.Width / 2;
                x = onRight ? p.X - pw - 8 : p.X + card.Width + 8;
                y = p.Y;
            }
            var area = Screen.FromPoint(new Point(x, y)).WorkingArea;
            if (x + pw > area.Right) x = Math.Max(area.Left, area.Right - pw);
            if (y + ph > area.Bottom) y = Math.Max(area.Top, area.Bottom - ph);

            var picker = new KeyPickerForm("F" + (13 + keyIndex), _settings.Bindings[keyIndex],
                delegate(string id) { AssignKey(keyIndex, id); });
            picker.StartPosition = FormStartPosition.Manual;
            picker.Location = new Point(x, y);
            picker.ShowDialog(this);
        }

        // 把功能 id 分配给某个键; 若该功能已被别的键占用, 两个键自动对调
        private void AssignKey(int keyIndex, string templateId)
        {
            string[] b = _settings.Bindings;
            if (b[keyIndex] == templateId) return;
            if (templateId != KeyTable.NoneId)
            {
                int other = Array.IndexOf(b, templateId);
                if (other >= 0 && other != keyIndex) b[other] = b[keyIndex];
            }
            b[keyIndex] = templateId;
            _onSave();
            RenderKeyCards();
        }

        private Slider MakeSlider(int min, int max, int value)
        {
            var s = new Slider { Width = 320 };
            s.SetRange(min, max);
            s.Value = value;
            return s;
        }

        private void AddPrefRow(int y, string name, Slider slider, Label valLbl, EventHandler onChange)
        {
            var lbl = MakeLabel(name, Theme.F(12f), Theme.Text, Theme.Bg);
            lbl.Location = new Point(24, y + 3);
            Controls.Add(lbl);
            slider.SetBounds(24 + 150, y, 320, 28);
            valLbl.Location = new Point(24 + 150 + 320 + 16, y + 6);
            slider.ValueChanged += onChange;
            Controls.Add(slider);
            Controls.Add(valLbl);
        }

        private Label Glyph(string text, Action onClick)
        {
            var l = new Label
            {
                Text = text, Font = Theme.F(13f), ForeColor = Theme.TextDim, BackColor = Color.White,
                TextAlign = ContentAlignment.MiddleCenter, Cursor = Cursors.Hand
            };
            l.MouseEnter += delegate { l.ForeColor = Theme.Accent; };
            l.MouseLeave += delegate { l.ForeColor = Theme.TextDim; };
            l.Click += delegate { onClick(); };
            return l;
        }

        private static string Friendly(string uia)
        {
            if (uia.IndexOf("笔划橡皮擦", StringComparison.Ordinal) >= 0) return "橡皮";
            if (uia.IndexOf("文本笔", StringComparison.Ordinal) >= 0) return "AI 笔";
            if (uia.IndexOf("笔: 红色", StringComparison.Ordinal) >= 0) return "红笔";
            if (uia.IndexOf("笔: 黑色", StringComparison.Ordinal) >= 0) return "黑笔";
            if (uia.IndexOf("笔: 银河", StringComparison.Ordinal) >= 0) return "银河笔";
            if (uia.IndexOf("荧光笔", StringComparison.Ordinal) >= 0) return "荧光笔";
            if (uia.IndexOf("画笔: 绿色", StringComparison.Ordinal) >= 0) return "绿色";
            if (uia.IndexOf("钢笔: 深蓝", StringComparison.Ordinal) >= 0) return "深蓝";
            return uia;
        }

        private void RenderCycle()
        {
            _cycleRow.Controls.Clear();
            string[] pens = _settings.CyclePens;
            for (int i = 0; i < pens.Length; i++)
            {
                int idx = i;
                var chip = new Card { Bounds = new Rectangle(i * 156, 0, 148, 46) };
                var lbl = MakeLabel(Friendly(pens[i]), Theme.F(11f), Theme.Text, Color.White);
                lbl.AutoSize = false;
                lbl.Size = new Size(76, 46);
                lbl.Location = new Point(12, 0);
                lbl.TextAlign = ContentAlignment.MiddleLeft;
                chip.Controls.Add(lbl);

                var left = Glyph("‹", delegate { MoveCycle(idx, -1); });
                left.Size = new Size(28, 46); left.Location = new Point(90, 0);
                chip.Controls.Add(left);
                var right = Glyph("›", delegate { MoveCycle(idx, +1); });
                right.Size = new Size(28, 46); right.Location = new Point(118, 0);
                chip.Controls.Add(right);

                _cycleRow.Controls.Add(chip);
            }
        }

        private void MoveCycle(int i, int dir)
        {
            string[] a = _settings.CyclePens;
            int j = i + dir;
            if (j < 0 || j >= a.Length) return;
            string t = a[i]; a[i] = a[j]; a[j] = t;
            _onSave();
            RenderCycle();
        }

        private void RefreshUi()
        {
            _holdSlider.Value = _settings.HoldMs;
            _holdVal.Text = _settings.HoldMs + " ms";
            _zoomSlider.Value = _settings.ZoomIntervalMs;
            _zoomVal.Text = _settings.ZoomIntervalMs + " ms";
            _autoStartToggle.Checked = AutoStart.IsEnabled();
            RenderKeyCards();
            RenderCycle();
        }
    }

    // 功能选择面板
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
                using (var pen = new Pen(Theme.CardBorder))
                using (var path = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 12))
                    e.Graphics.DrawPath(pen, path);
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
                using (var b = new SolidBrush(Color.FromArgb(240, 246, 255))) g.FillPath(b, p);
            }
            TextRenderer.DrawText(g, _text, Theme.F(11f), new Rectangle(10, 0, Width - 44, Height), Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            if (_checked)
            {
                using (var pen = new Pen(Theme.Accent, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    int cx = Width - 24, cy = Height / 2;
                    g.DrawLines(pen, new[] { new PointF(cx - 4, cy), new PointF(cx - 1, cy + 4), new PointF(cx + 6, cy - 5) });
                }
            }
        }
    }
}
