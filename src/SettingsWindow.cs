// OneNotePenSwitch v3 - 苹果风设置窗口 (自绘 WinForms)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OneNotePenSwitch
{
    internal sealed class SettingsWindow : Form
    {
        private const int KindKey = 0, KindCycle = 1;   // 可拖动项类型
        private const int DragSlop = 6;                 // 位移超过该值才算拖动

        private readonly Settings _settings;
        private readonly Action _onSave;
        private readonly Action _onReset;

        private Slider _holdSlider, _zoomSlider;
        private Label _holdVal, _zoomVal;
        private ToggleSwitch _autoStartToggle;
        private Panel _cycleRow;
        private int _keysY;
        private readonly List<KeyCard> _keyCards = new List<KeyCard>();
        private readonly List<CycleChip> _cycleChips = new List<CycleChip>();

        // 拖动状态 (键位卡与循环胶囊共用同一套手势)
        private Control _pressItem;
        private int _pressKind, _pressIndex;
        private Point _pressScreen, _pressLocal;
        private int _pressArrow;        // 循环胶囊: -1 左箭头, +1 右箭头, 0 其他
        private bool _dragActive;
        private DragGhost _ghost;
        private Point _grab;            // 按下点在"浮起胶囊"内的偏移
        private Control _dropItem;      // 当前悬停的落点项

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

            // ---- 按键 (键帽固定, 功能块可点按/拖动) ----
            int secY = y;
            y = AddSection("按键", y);
            var hint = MakeLabel("点按换功能 · 按住拖动互换", Theme.F(10f), Theme.TextDim, Theme.Bg);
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

            var ver = MakeLabel("v3.2.1 · github.com/kaiyuandejiushu/onenote-pen-switch", Theme.F(9f), Theme.TextDim, Theme.Bg);
            ver.Location = new Point(24, y + 26);
            Controls.Add(ver);
        }

        // ---- 键位卡片 ----
        private void RenderKeyCards()
        {
            foreach (var c in _keyCards) { Controls.Remove(c); c.Dispose(); }
            _keyCards.Clear();

            const int cw = 328, ch = 58, gx = 16, gy = 14;
            for (int i = 0; i < KeyTable.KeyCount; i++)
            {
                int col = i % 2, row = i / 2;
                var t = KeyTable.Find(_settings.Bindings[i]) ?? KeyTable.Find(KeyTable.DefaultIds[i]);
                var card = new KeyCard(i, t) { Bounds = new Rectangle(24 + col * (cw + gx), _keysY + row * (ch + gy), cw, ch) };
                AttachItem(card, KindKey, i);
                Controls.Add(card);
                _keyCards.Add(card);
            }
        }

        // ---- 循环画笔胶囊 ----
        private void RenderCycle()
        {
            foreach (var c in _cycleChips) { _cycleRow.Controls.Remove(c); c.Dispose(); }
            _cycleChips.Clear();
            string[] pens = _settings.CyclePens;
            for (int i = 0; i < pens.Length; i++)
            {
                var chip = new CycleChip(i, Friendly(pens[i])) { Bounds = new Rectangle(i * 156, 0, CycleChip.ChipW, CycleChip.ChipH) };
                AttachItem(chip, KindCycle, i);
                _cycleRow.Controls.Add(chip);
                _cycleChips.Add(chip);
            }
        }

        // ---- 手势: 点按 = 换功能 / 切换; 按住拖动 = 与任意项互换 ----
        private void AttachItem(Control item, int kind, int index)
        {
            item.MouseDown += delegate(object s, MouseEventArgs e) { OnItemDown(item, kind, index, e); };
            item.MouseMove += delegate { OnItemMove(item); };
            item.MouseUp += delegate { OnItemUp(item, kind, index); };
            // 拖动途中被抢焦点(如切换窗口): 取消本次拖动
            item.MouseCaptureChanged += delegate { if (_pressItem == item && !item.Capture) CancelDrag(); };
        }

        private void OnItemDown(Control item, int kind, int index, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            _pressItem = item; _pressKind = kind; _pressIndex = index;
            _pressScreen = Cursor.Position;
            _pressLocal = e.Location;
            _pressArrow = 0;
            if (kind == KindCycle) _pressArrow = e.X >= CycleChip.ArrowL ? (e.X < CycleChip.ArrowR ? -1 : 1) : 0;
            _dragActive = false;
            item.Capture = true;
        }

        private void OnItemMove(Control item)
        {
            if (_pressItem != item) return;
            if (!_dragActive)
            {
                if (_pressKind == KindKey && _pressLocal.X < KeyCard.ChipX - 4) return;    // 键帽(标题)不拖
                if (_pressKind == KindCycle && _pressArrow != 0) return;                   // 箭头不拖
                Point p = Cursor.Position;
                if (Math.Abs(p.X - _pressScreen.X) + Math.Abs(p.Y - _pressScreen.Y) < DragSlop) return;
                StartDrag();
            }
            Point cur = Cursor.Position;
            if (_ghost != null) _ghost.ShowAt(cur, _grab);
            UpdateDropTarget(cur);
        }

        private void StartDrag()
        {
            _dragActive = true;
            if (_pressKind == KindKey)
            {
                var card = (KeyCard)_pressItem;
                _ghost = DragGhost.ForKey(card.Template);
                _grab = new Point(Clamp(_pressLocal.X - KeyCard.ChipX, 0, KeyCard.ChipW), Clamp(_pressLocal.Y - KeyCard.ChipY, 0, KeyCard.ChipH));
                card.DragSource = true;
            }
            else
            {
                var chip = (CycleChip)_pressItem;
                _ghost = DragGhost.ForCycle(chip.Label);
                _grab = new Point(Clamp(_pressLocal.X, 0, CycleChip.ChipW), Clamp(_pressLocal.Y, 0, CycleChip.ChipH));
                chip.DragSource = true;
            }
        }

        private void UpdateDropTarget(Point screen)
        {
            Control hit = null;
            if (_pressKind == KindKey)
            {
                foreach (var c in _keyCards)
                    if (c != _pressItem && c.RectangleToScreen(c.ClientRectangle).Contains(screen)) { hit = c; break; }
            }
            else
            {
                foreach (var c in _cycleChips)
                    if (c != _pressItem && c.RectangleToScreen(c.ClientRectangle).Contains(screen)) { hit = c; break; }
            }
            if (hit == _dropItem) return;
            SetDrop(_dropItem, false);
            _dropItem = hit;
            SetDrop(_dropItem, true);
        }

        private static void SetDrop(Control item, bool on)
        {
            if (item == null) return;
            if (item is KeyCard) ((KeyCard)item).DropTarget = on;
            else if (item is CycleChip) ((CycleChip)item).DropTarget = on;
        }

        private void OnItemUp(Control item, int kind, int index)
        {
            if (_pressItem != item) return;
            bool wasDrag = _dragActive;
            Control target = wasDrag ? _dropItem : null;
            int arrow = _pressArrow;
            CleanupDrag();   // 先释放捕获/浮起块, 再触发后续动作 (避免在自身鼠标事件里销毁控件)

            if (wasDrag)
            {
                if (target == null) return;   // 拖到空白处: 取消
                int to = (kind == KindKey) ? ((KeyCard)target).Index : ((CycleChip)target).Index;
                if (to == index) return;
                BeginInvoke((MethodInvoker)delegate
                {
                    if (IsDisposed) return;
                    if (kind == KindKey) AssignKey(to, _settings.Bindings[index]);          // 自动对调
                    else { SwapCycle(index, to); }
                });
            }
            else if (kind == KindKey)
            {
                OpenPicker(index);   // 点按: 弹出功能选择面板
            }
            else if (arrow != 0)
            {
                BeginInvoke((MethodInvoker)delegate { if (!IsDisposed) MoveCycle(index, arrow); });
            }
        }

        private void CancelDrag()
        {
            if (_pressItem == null && !_dragActive) return;
            CleanupDrag();
        }

        private void CleanupDrag()
        {
            Control item = _pressItem;
            _pressItem = null;
            if (item != null) { try { if (item.Capture) item.Capture = false; } catch { } }
            if (_ghost != null) { try { _ghost.Close(); _ghost.Dispose(); } catch { } _ghost = null; }
            SetDrop(_dropItem, false);
            _dropItem = null;
            foreach (var k in _keyCards) k.DragSource = false;
            foreach (var c in _cycleChips) c.DragSource = false;
            _dragActive = false;
            _pressArrow = 0;
        }

        private static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }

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

        private void MoveCycle(int i, int dir)
        {
            int j = i + dir;
            if (j < 0 || j >= _settings.CyclePens.Length) return;
            SwapCycle(i, j);
        }

        private void SwapCycle(int i, int j)
        {
            string[] a = _settings.CyclePens;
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

    // 键位卡片: 键帽 F13 固定, 右侧功能胶囊可点按(选择面板) / 按住拖动(互换)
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
            using (var b = new SolidBrush(Theme.Card))
            using (var pen = new Pen(Theme.CardBorder)) { g.FillPath(b, p); g.DrawPath(pen, p); }
            if (_dropTarget)
            {
                using (var p = Theme.RoundedRect(new RectangleF(1.5f, 1.5f, Width - 3, Height - 3), 11))
                using (var pen = new Pen(Theme.Accent, 2f)) g.DrawPath(pen, p);
            }

            // 键帽 (固定不动)
            using (var p = Theme.RoundedRect(new RectangleF(13.5f, 16.5f, 43, 25), 6))
            using (var b = new SolidBrush(Theme.KeyCapFill))
            using (var pen = new Pen(Theme.KeyCapBorder)) { g.FillPath(b, p); g.DrawPath(pen, p); }
            TextRenderer.DrawText(g, "F" + (13 + Index), Theme.F(10.5f, FontStyle.Bold), new Rectangle(14, 17, 42, 24),
                _dragSource ? Theme.TextFaint : Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            // 功能胶囊: 悬停只出浅灰底, 不整卡变色
            var chip = new RectangleF(ChipX, ChipY, ChipW, ChipH);
            if (_dragSource)
            {
                using (var p = Theme.RoundedRect(chip, 10))
                using (var b = new SolidBrush(Theme.SlotFill))
                using (var pen = new Pen(Theme.SlotBorder)) { g.FillPath(b, p); g.DrawPath(pen, p); }
                return;
            }
            if (_dropTarget)
            {
                using (var p = Theme.RoundedRect(chip, 10))
                using (var b = new SolidBrush(Theme.DropFill)) g.FillPath(b, p);
            }
            else if (_hover)
            {
                using (var p = Theme.RoundedRect(chip, 10))
                using (var b = new SolidBrush(Theme.HoverFill)) g.FillPath(b, p);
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

    // 循环画笔胶囊: 点箭头与相邻互换 / 按住拖动与任意胶囊互换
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
                using (var b = new SolidBrush(Theme.DropFill)) g.FillPath(b, p);
                using (var p = Theme.RoundedRect(new RectangleF(1.5f, 1.5f, Width - 3, Height - 3), 11))
                using (var pen = new Pen(Theme.Accent, 2f)) g.DrawPath(pen, p);
            }
            else if (_dragSource)
            {
                using (var p = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 12))
                using (var b = new SolidBrush(Theme.SlotFill))
                using (var pen = new Pen(Theme.SlotBorder)) { g.FillPath(b, p); g.DrawPath(pen, p); }
            }
            else
            {
                using (var p = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 12))
                using (var b = new SolidBrush(Theme.Card))
                using (var pen = new Pen(Theme.CardBorder)) { g.FillPath(b, p); g.DrawPath(pen, p); }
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

    // 拖动时跟随光标的"浮起胶囊" (分层窗口: 逐像素 alpha, 圆角 + 阴影, 不抢焦点/不拦截鼠标)
    internal sealed class DragGhost : Form
    {
        private const int ShadowPad = 14;   // 位图四周留白 (阴影)
        private const int ChipY = 12;    // 胶囊在位图中的 y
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
            return new Bitmap(w + ShadowPad * 2, h + ChipY + ShadowPad, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        }

        private static void DrawShadow(Graphics g, int w, int h)
        {
            for (int i = 7; i >= 0; i--)
            {
                int a = i < 2 ? 22 : (i < 4 ? 14 : 8);
                using (var p = Theme.RoundedRect(new RectangleF(ShadowPad - i, ChipY - i + 3, w + 2 * i, h + 2 * i), 10 + i))
                using (var b = new SolidBrush(Color.FromArgb(a, 0, 0, 0))) g.FillPath(b, p);
            }
        }

        private static void DrawChip(Graphics g, int w, int h)
        {
            using (var p = Theme.RoundedRect(new RectangleF(ShadowPad, ChipY, w, h), 10))
            using (var b = new SolidBrush(Color.White))
            using (var pen = new Pen(Theme.GhostBorder)) { g.FillPath(b, p); g.DrawPath(pen, p); }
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
