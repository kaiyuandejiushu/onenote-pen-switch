// OneNotePenSwitch v3 - 苹果风设置窗口 (自绘 WinForms)
using System;
using System.Drawing;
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

            // ---- 按键速查 ----
            y = AddSection("按键", y);
            string[,] keys = new string[,]
            {
                { "F13", "Esc", "", "全局" },
                { "F14", "循环画笔", "", "OneNote" },
                { "F15", "笔 ↔ 鼠标", "长按语音", "OneNote" },
                { "F16", "截图", "", "全局" },
                { "F17", "撤销", "长按重做", "全局" },
                { "F18", "复制", "长按放大", "全局" },
                { "F19", "粘贴", "长按缩小", "全局" },
                { "F20", "按住 = Ctrl", "", "全局" },
            };
            int cw = 328, ch = 58, gx = 16, gy = 14;
            for (int i = 0; i < 8; i++)
            {
                int col = i % 2, row = i / 2;
                AddKeyCard(24 + col * (cw + gx), y + row * (ch + gy), cw, ch, keys[i, 0], keys[i, 1], keys[i, 2], keys[i, 3]);
            }
            y = y + 4 * (ch + gy);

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

            var ver = MakeLabel("v3.0.1 · github.com/kaiyuandejiushu/onenote-pen-switch", Theme.F(9f), Theme.TextDim, Theme.Bg);
            ver.Location = new Point(24, y + 26);
            Controls.Add(ver);
        }

        private void AddKeyCard(int x, int y, int w, int h, string key, string act, string note, string scope)
        {
            var card = new Card { Bounds = new Rectangle(x, y, w, h) };

            var k = MakeLabel(key, Theme.F(13f, FontStyle.Bold), Theme.Text, Color.White);
            k.AutoSize = false; k.Size = new Size(52, h); k.Location = new Point(14, 0);
            k.TextAlign = ContentAlignment.MiddleLeft;
            card.Controls.Add(k);

            var a = MakeLabel(act, Theme.F(11f, FontStyle.Bold), Theme.Text, Color.White);
            a.Location = new Point(66, 21);
            card.Controls.Add(a);

            if (!string.IsNullOrEmpty(note))
            {
                var sz = TextRenderer.MeasureText(act, a.Font);
                var n = MakeLabel("· " + note, Theme.F(10f), Theme.TextDim, Color.White);
                n.Location = new Point(66 + sz.Width + 8, 23);
                card.Controls.Add(n);
            }

            var tag = MakeLabel(scope, Theme.F(9f), scope == "OneNote" ? Theme.Accent : Theme.TextDim, Color.White);
            tag.AutoSize = false; tag.Size = new Size(56, 20);
            tag.Location = new Point(w - 66, (h - 20) / 2);
            tag.TextAlign = ContentAlignment.MiddleRight;
            card.Controls.Add(tag);

            Controls.Add(card);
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
            RenderCycle();
        }
    }
}
