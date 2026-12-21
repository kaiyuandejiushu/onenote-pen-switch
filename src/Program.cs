// OneNotePenSwitch v3 - 入口 + 后台引擎 (钩子/路由/托盘)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace OneNotePenSwitch
{
    internal sealed class Engine : Form
    {
        private const int WM_KEY = Native.WM_APP + 1;

        private readonly string _exeDir;
        private readonly string _settingsPath;
        private readonly string _logPath;
        private Settings _settings;

        private IntPtr _hook = IntPtr.Zero;
        private Native.HookProc _hookProc;

        private readonly bool[] _down = new bool[256];
        private readonly Dictionary<int, DateTime> _pressTime = new Dictionary<int, DateTime>();
        private readonly HashSet<int> _holdFired = new HashSet<int>();

        private NotifyIcon _tray;
        private Icon _trayIcon;
        private ToolStripMenuItem _miPause;
        private ToolStripMenuItem _miAutoStart;
        private System.Windows.Forms.Timer _tick;

        private SettingsWindow _win;
        private bool _paused;
        private int _zoomKey;
        private bool _zoomUp;
        private DateTime _lastZoom;
        private bool _ctrlMomentary;
        private readonly bool _openSettingsOnStart;

        public Engine(bool openSettings = false)
        {
            _openSettingsOnStart = openSettings;

            _exeDir = Path.GetDirectoryName(Application.ExecutablePath);
            _settingsPath = SettingsStore.PathFor(_exeDir);
            _logPath = Path.Combine(_exeDir, "log.txt");
            Log.Init(_logPath);

            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-3000, -3000);
            Size = new Size(1, 1);
            ShowIcon = false;
            Text = "OneNotePenSwitch";

            _settings = SettingsStore.Load(_settingsPath);
            KeyTable.Apply(_settings.Bindings);
            OneNoteBridge.SetCycle(_settings.CyclePens);
            SetupTray();

            _tick = new System.Windows.Forms.Timer { Interval = 20 };
            _tick.Tick += OnTick;
            _tick.Start();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            _hookProc = HookCallback;
            _hook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, _hookProc, Native.GetModuleHandle(null), 0);
            if (_hook == IntPtr.Zero) Log.Write("安装键盘钩子失败, 错误码=" + Marshal.GetLastWin32Error());
            Log.Write("started v3, hook=" + (_hook != IntPtr.Zero) + ", holdMs=" + _settings.HoldMs
                + ", zoomMs=" + _settings.ZoomIntervalMs + ", cycle=" + string.Join(" / ", _settings.CyclePens)
                + ", keys=" + string.Join(",", _settings.Bindings));
            if (_openSettingsOnStart) BeginInvoke((MethodInvoker)delegate { OpenSettings(); });
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                var k = Marshal.PtrToStructure<Native.KBDLLHOOKSTRUCT>(lParam);
                int vk = k.vkCode;
                // 注意: 低级键盘钩子回调里禁止任何阻塞操作(文件/网络/同步UI), 否则系统会跳过钩子
                if (KeyTable.Get((byte)vk) != null)
                {
                    int msg = wParam.ToInt32();
                    bool down = msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN;
                    bool up = msg == Native.WM_KEYUP || msg == Native.WM_SYSKEYUP;
                    if (down)
                    {
                        if (!_down[vk]) { _down[vk] = true; Native.PostMessage(Handle, WM_KEY, (IntPtr)vk, (IntPtr)1); }
                    }
                    else if (up)
                    {
                        _down[vk] = false;
                        Native.PostMessage(Handle, WM_KEY, (IntPtr)vk, IntPtr.Zero);
                    }
                    return (IntPtr)1;
                }
            }
            return Native.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_KEY)
            {
                int vk = (int)m.WParam;
                bool down = m.LParam != IntPtr.Zero;
                try { if (down) OnKeyDown(vk); else OnKeyUp(vk); }
                catch (Exception ex) { Log.Write("处理按键出错: " + ex.Message); }
                return;
            }
            base.WndProc(ref m);
        }

        private void OnKeyDown(int vk)
        {
            if (_paused) return;
            var b = KeyTable.Get((byte)vk); if (b == null) return;
            switch (b.Mode)
            {
                case KeyMode.Momentary:
                    if (_zoomKey == 0) { Actions.Run(b.A); _ctrlMomentary = true; Log.Write(Fx(vk) + " Ctrl 按下"); }   // 缩放已占用 Ctrl 时不重复按下
                    return;
                case KeyMode.Tap:
                    if (!Allowed(b, b.A)) { Log.Write(Fx(vk) + " 跳过(非OneNote)"); return; }
                    Run(b.A);
                    Log.Write(Fx(vk) + " -> " + b.A);
                    return;
                case KeyMode.TapHold:
                case KeyMode.TapHoldRepeat:
                    _pressTime[vk] = DateTime.UtcNow;
                    _holdFired.Remove(vk);
                    return;
            }
        }

        private void OnKeyUp(int vk)
        {
            var b = KeyTable.Get((byte)vk); if (b == null) return;
            if (_paused && b.Mode != KeyMode.Momentary) { Cleanup(vk); return; }   // 暂停期间按下、恢复后松开，不触发动作
            switch (b.Mode)
            {
                case KeyMode.Momentary:
                    if (_ctrlMomentary)
                    {
                        if (_zoomKey == 0) Actions.Run(b.B); _ctrlMomentary = false;   // 缩放仍占用 Ctrl 时交给 StopZoom 释放
                        Log.Write(Fx(vk) + " Ctrl 松开");
                    }
                    return;
                case KeyMode.Tap:
                    return;
                case KeyMode.TapHold:
                    {
                        if (!_pressTime.ContainsKey(vk)) return; // 按下时被暂停/忽略
                        int ms = Elapsed(vk);
                        var act = ms >= _settings.HoldMs ? b.B : b.A;
                        if (!Allowed(b, act)) { Log.Write(Fx(vk) + " 跳过(非OneNote)"); Cleanup(vk); return; }
                        Run(act);
                        Log.Write(Fx(vk) + (ms >= _settings.HoldMs ? " 长按" : " 短按") + " -> " + act);
                        Cleanup(vk);
                    }
                    return;
                case KeyMode.TapHoldRepeat:
                    if (!_pressTime.ContainsKey(vk)) return; // 按下时被暂停/忽略
                    if (_holdFired.Contains(vk)) { StopZoom(); Cleanup(vk); return; }
                    Run(b.A);
                    Log.Write(Fx(vk) + " 短按 -> " + b.A);
                    Cleanup(vk);
                    return;
            }
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (_paused) { if (_zoomKey != 0) StopZoom(); return; }
            DateTime now = DateTime.UtcNow;

            foreach (var kv in new List<KeyValuePair<int, DateTime>>(_pressTime))
            {
                int vk = kv.Key;
                var b = KeyTable.Get((byte)vk);
                if (b == null || b.Mode != KeyMode.TapHoldRepeat || _holdFired.Contains(vk)) continue;
                if ((now - kv.Value).TotalMilliseconds >= _settings.HoldMs)
                {
                    _holdFired.Add(vk);
                    if (_zoomKey == 0)
                    {
                        _zoomKey = vk;
                        _zoomUp = b.B == ActionId.ZoomIn;
                        Native.Down(0x11);
                        _lastZoom = now;
                        Log.Write(Fx(vk) + " 长按开始缩放");
                    }
                }
            }

            if (_zoomKey != 0 && (now - _lastZoom).TotalMilliseconds >= _settings.ZoomIntervalMs)
            {
                Actions.Wheel(_zoomUp);
                _lastZoom = now;
            }
        }

        private void StopZoom()
        {
            if (_zoomKey == 0) return;
            Native.Up(0x11);
            _zoomKey = 0;
            Log.Write("缩放结束");
        }

        private void Run(ActionId a)
        {
            if (a == ActionId.CyclePen) OneNoteBridge.CyclePen(_settings.CyclePens);
            else if (a == ActionId.TogglePenMouse) OneNoteBridge.ToggleSelect();
            else Actions.Run(a);
        }

        private bool Allowed(BindingTemplate b, ActionId act)
        {
            if (act == b.A && b.AOneNote && !Native.IsOneNoteForeground()) return false;
            return true;
        }

        private int Elapsed(int vk)
        {
            DateTime t;
            return _pressTime.TryGetValue(vk, out t) ? (int)(DateTime.UtcNow - t).TotalMilliseconds : 0;
        }

        private void Cleanup(int vk) { _pressTime.Remove(vk); _holdFired.Remove(vk); }

        private static string Fx(int vk) { return "F" + (13 + (vk - 0x7C)); }

        // ---- 托盘 ----
        private void SetupTray()
        {
            _trayIcon = TrayIcon();
            _tray = new NotifyIcon { Icon = _trayIcon, Text = "OneNote 数位板快捷键", Visible = true };
            _tray.DoubleClick += delegate { OpenSettings(); };

            var menu = new ContextMenuStrip();
            menu.Items.Add("设置…", null, delegate { OpenSettings(); });
            _miPause = new ToolStripMenuItem("暂停");
            _miPause.CheckOnClick = true;
            _miPause.CheckedChanged += delegate { _paused = _miPause.Checked; UpdateTrayText(); };
            menu.Items.Add(_miPause);
            menu.Items.Add(new ToolStripSeparator());
            _miAutoStart = new ToolStripMenuItem("开机自启");
            _miAutoStart.CheckOnClick = true;
            _miAutoStart.Checked = AutoStart.IsEnabled();
            _miAutoStart.CheckedChanged += delegate { AutoStart.SetEnabled(_miAutoStart.Checked); };
            menu.Items.Add(_miAutoStart);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出", null, delegate { ExitApp(); });
            _tray.ContextMenuStrip = menu;
        }

        private void UpdateTrayText()
        {
            _tray.Text = _paused ? "OneNote 数位板快捷键（已暂停）" : "OneNote 数位板快捷键";
        }

        private void OpenSettings()
        {
            if (_win != null && !_win.IsDisposed) { _win.Activate(); return; }
            _win = new SettingsWindow(_settings, SaveSettings, ResetSettings);
            _win.FormClosed += delegate { _win = null; _miAutoStart.Checked = AutoStart.IsEnabled(); };
            _win.Show();
        }

        private void SaveSettings()
        {
            KeyTable.Apply(_settings.Bindings);
            // 按键分配变化时丢弃进行中的按压/缩放状态, 避免按住旧键时释放错动作
            if (_zoomKey != 0) StopZoom();
            if (_ctrlMomentary) { Native.Up(0x11); _ctrlMomentary = false; }
            _pressTime.Clear(); _holdFired.Clear();
            SettingsStore.Save(_settingsPath, _settings);
            OneNoteBridge.SetCycle(_settings.CyclePens);
            _miAutoStart.Checked = AutoStart.IsEnabled();
        }

        private void ResetSettings()
        {
            _settings.HoldMs = 400;
            _settings.ZoomIntervalMs = 250;
            _settings.CyclePens = new[] { "笔划橡皮擦", "笔: 红色", "文本笔", "笔: 黑色" };
            _settings.Bindings = (string[])KeyTable.DefaultIds.Clone();
            KeyTable.Apply(_settings.Bindings);
            OneNoteBridge.SetCycle(_settings.CyclePens);
            SettingsStore.Save(_settingsPath, _settings);
        }

        private static Icon TrayIcon()
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var p = Theme.RoundedRect(new RectangleF(1, 1, 30, 30), 8))
                using (var b = new SolidBrush(Theme.Accent)) g.FillPath(b, p);
                using (var pen = new Pen(Color.White, 4) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLine(pen, 11, 21, 21, 11);
                using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, 21, 8, 5, 5);
                IntPtr h = bmp.GetHicon();
                try { return (Icon)Icon.FromHandle(h).Clone(); }
                finally { DestroyIcon(h); }
            }
        }

        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr h);

        private void ExitApp()
        {
            try { if (_zoomKey != 0) Native.Up(0x11); if (_ctrlMomentary) Native.Up(0x11); } catch { }
            try { if (_hook != IntPtr.Zero) Native.UnhookWindowsHookEx(_hook); } catch { }
            try { if (_win != null && !_win.IsDisposed) _win.Close(); } catch { }
            try { _tray.Visible = false; _tray.Dispose(); } catch { }
            try { if (_trayIcon != null) _trayIcon.Dispose(); } catch { }
            Log.Write("退出");
            Application.Exit();
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            try { Environment.CurrentDirectory = Path.GetDirectoryName(Application.ExecutablePath); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string testAction = null;
            bool openSettings = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i].Equals("--settings", StringComparison.OrdinalIgnoreCase)) openSettings = true;
                else if (args[i].Equals("--test", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) testAction = args[i + 1];
            }
            if (testAction != null) { SelfTest.Run(testAction); return; }

            bool created;
            using (var mutex = new Mutex(true, "OneNotePenSwitch.SingleInstance", out created))
            {
                if (!created) return;
                Application.Run(new Engine(openSettings));
            }
        }
    }
}
