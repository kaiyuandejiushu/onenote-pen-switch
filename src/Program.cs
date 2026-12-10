// OneNotePenSwitch v2
// 数位板快捷键 -> 全局按键 / OneNote 工具切换
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;

namespace OneNotePenSwitch
{
    internal class Binding
    {
        public string Tap;
        public string Hold;
    }

    internal static class Native
    {
        public const int WH_KEYBOARD_LL = 13;
        public const int WM_KEYDOWN = 0x0100;
        public const int WM_KEYUP = 0x0101;
        public const int WM_SYSKEYDOWN = 0x0104;
        public const int WM_SYSKEYUP = 0x0105;
        public const int WM_APP = 0x8000;

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT
        {
            public int vkCode;
            public int scanCode;
            public int flags;
            public int time;
            public IntPtr dwExtraInfo;
        }

        public delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int max);
        [DllImport("user32.dll")]
        public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
        [DllImport("user32.dll")]
        public static extern uint MapVirtualKey(uint uCode, uint uMapType);
        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr GetModuleHandle(string name);

        public static void Down(byte vk)
        {
            keybd_event(vk, ScanOf(vk), FlagsOf(vk), UIntPtr.Zero);
            Thread.Sleep(8);
        }

        public static void Up(byte vk)
        {
            keybd_event(vk, ScanOf(vk), FlagsOf(vk) | 2u, UIntPtr.Zero);
            Thread.Sleep(8);
        }

        // 扫描码必须正确, 否则新版记事本/Chromium 等应用可能不响应 Ctrl+C 这类组合键
        private static byte ScanOf(byte vk)
        {
            uint sc = MapVirtualKey(vk, 0);
            return (byte)(sc & 0xFF);
        }

        // 方向键/Home/End/PageUp/PageDown/Insert/Delete 等需要 EXTENDEDKEY 标志
        private static uint FlagsOf(byte vk)
        {
            switch (vk)
            {
                case 0x21: case 0x22: case 0x23: case 0x24: case 0x25: case 0x26:
                case 0x27: case 0x28: case 0x2D: case 0x2E: case 0x90: case 0x91:
                    return 1u;
                default:
                    return 0u;
            }
        }

        public static IntPtr ForegroundWindow() { return GetForegroundWindow(); }

        public static string ForegroundProcessName()
        {
            try
            {
                IntPtr h = GetForegroundWindow();
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                if (pid == 0) return "";
                return Process.GetProcessById((int)pid).ProcessName;
            }
            catch { return ""; }
        }

        public static string WindowText(IntPtr h)
        {
            var sb = new StringBuilder(512);
            GetWindowText(h, sb, sb.Capacity);
            return sb.ToString();
        }

        public static string WindowClass(IntPtr h)
        {
            var sb = new StringBuilder(256);
            GetClassName(h, sb, sb.Capacity);
            return sb.ToString();
        }
    }

    internal static class Log
    {
        private static string _path;
        private static readonly object _lock = new object();

        public static void Init(string path)
        {
            _path = path;
            try
            {
                if (File.Exists(_path) && new FileInfo(_path).Length > 300 * 1024) File.Delete(_path);
            }
            catch { }
        }

        public static void Write(string msg)
        {
            try
            {
                lock (_lock) File.AppendAllText(_path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + msg + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }
    }

    internal class KeyName
    {
        private static readonly Dictionary<string, byte> Map = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase);

        static KeyName()
        {
            for (int i = 0; i < 26; i++) Map[((char)('a' + i)).ToString()] = (byte)(0x41 + i);
            for (int i = 0; i < 10; i++) Map[i.ToString()] = (byte)(0x30 + i);
            Map["esc"] = 0x1B; Map["escape"] = 0x1B;
            Map["tab"] = 0x09; Map["space"] = 0x20; Map["enter"] = 0x0D; Map["return"] = 0x0D;
            Map["backspace"] = 0x08; Map["bs"] = 0x08; Map["delete"] = 0x2E; Map["del"] = 0x2E;
            Map["insert"] = 0x2D; Map["ins"] = 0x2D;
            Map["home"] = 0x24; Map["end"] = 0x23; Map["pageup"] = 0x21; Map["pgup"] = 0x21;
            Map["pagedown"] = 0x22; Map["pgdn"] = 0x22; Map["pgdown"] = 0x22;
            Map["up"] = 0x26; Map["down"] = 0x28; Map["left"] = 0x25; Map["right"] = 0x27;
            Map["equal"] = 0xBB; Map["plus"] = 0xBB; Map["minus"] = 0xBD; Map["dash"] = 0xBD;
            Map["comma"] = 0xBC; Map["period"] = 0xBE; Map["dot"] = 0xBE;
            Map["semicolon"] = 0xBA; Map["quote"] = 0xDE;
            Map["slash"] = 0xBF; Map["backslash"] = 0xDC; Map["bslash"] = 0xDC;
            Map["lbracket"] = 0xDB; Map["rbracket"] = 0xDD; Map["grave"] = 0xC0; Map["tilde"] = 0xC0;
            for (int i = 1; i <= 24; i++) Map["f" + i] = (byte)(0x70 + i - 1);
        }

        public static bool TryGet(string name, out byte vk)
        {
            return Map.TryGetValue(name.Trim(), out vk);
        }

        public static bool IsF13ToF24(byte vk)
        {
            return vk >= 0x7C && vk <= 0x87;
        }

        public static string FxName(byte vk)
        {
            if (IsF13ToF24(vk)) return "F" + (13 + (vk - 0x7C));
            return "0x" + vk.ToString("X2");
        }
    }

    internal class Config
    {
        public Dictionary<int, Binding> Default = new Dictionary<int, Binding>();
        public Dictionary<int, Binding> OneNote = new Dictionary<int, Binding>();
        public Dictionary<int, string> KeyNames = new Dictionary<int, string>();

        public Binding Get(byte vk, bool oneNote)
        {
            Binding b;
            if (oneNote && OneNote.TryGetValue(vk, out b) && !string.IsNullOrEmpty(b.Tap)) return b;
            if (Default.TryGetValue(vk, out b)) return b;
            return null;
        }

        public static Config Load(string path)
        {
            var cfg = new Config();
            if (!File.Exists(path)) return cfg;
            string section = "keys";
            foreach (string rawLine in File.ReadAllLines(path, Encoding.UTF8))
            {
                string line = rawLine.Trim();
                if (line.Length == 0) continue;
                if (line[0] == ';' || line[0] == '#') continue;
                if (line.StartsWith("["))
                {
                    int end = line.IndexOf(']');
                    if (end > 1) section = line.Substring(1, end - 1).Trim().ToLowerInvariant();
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string keySpec = line.Substring(0, eq).Trim();
                string action = line.Substring(eq + 1).Trim();
                bool hold = false;
                if (keySpec.EndsWith(".hold", StringComparison.OrdinalIgnoreCase))
                {
                    hold = true;
                    keySpec = keySpec.Substring(0, keySpec.Length - 5).Trim();
                }
                byte vk;
                if (!KeyName.TryGet(keySpec, out vk))
                {
                    Log.Write("配置里有不认识的键: " + keySpec);
                    continue;
                }
                if (!KeyName.IsF13ToF24(vk))
                {
                    Log.Write("只支持 F13..F24 (平板快捷键), 忽略: " + keySpec);
                    continue;
                }
                var target = section == "onenote" ? cfg.OneNote : cfg.Default;
                Binding b;
                if (!target.TryGetValue(vk, out b)) { b = new Binding(); target[vk] = b; }
                if (hold) b.Hold = action; else b.Tap = action;
                cfg.KeyNames[vk] = "F" + (13 + (vk - 0x7C));
            }
            return cfg;
        }
    }

    internal class MainForm : Form
    {
        private const int WM_HOTKEYMSG = Native.WM_APP + 1;

        private readonly string _exeDir;
        private readonly string _configPath;
        private readonly string _logPath;

        private Config _config;
        private IntPtr _hook = IntPtr.Zero;
        private Native.HookProc _hookProc;
        private readonly bool[] _down = new bool[256];
        private readonly Dictionary<int, DateTime> _pressTime = new Dictionary<int, DateTime>();

        private NotifyIcon _tray;
        private ToolStripMenuItem _miPause;
        private ToolStripMenuItem _miAutoStart;
        private System.Windows.Forms.Timer _timer;

        private bool _paused;
        private bool _latchCtrl;
        private DateTime _latchTime;
        private string _latchProcess = "";

        private string _lastPen = "笔: 黑色";
        private const int HoldMs = 400;

        public MainForm()
        {
            _exeDir = Path.GetDirectoryName(Application.ExecutablePath);
            _configPath = Path.Combine(_exeDir, "pens.ini");
            _logPath = Path.Combine(_exeDir, "log.txt");
            Log.Init(_logPath);

            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-3000, -3000);
            Size = new Size(1, 1);
            ShowIcon = false;
            Text = "OneNotePenSwitch";

            _config = Config.Load(_configPath);
            SetupTray();
            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 1000;
            _timer.Tick += OnTimer;
            _timer.Start();
        }

        private void SetupTray()
        {
            _tray = new NotifyIcon();
            _tray.Icon = SystemIcons.Application;
            _tray.Text = "OneNote 数位板快捷键";
            var menu = new ContextMenuStrip();

            _miPause = new ToolStripMenuItem("暂停（不响应平板键）");
            _miPause.CheckOnClick = true;
            _miPause.CheckedChanged += delegate { _paused = _miPause.Checked; UpdateTrayText(); };
            menu.Items.Add(_miPause);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("编辑配置文件", null, delegate { EditConfig(); });
            menu.Items.Add("重新加载配置", null, delegate { Reload(true); });
            menu.Items.Add(new ToolStripSeparator());
            _miAutoStart = new ToolStripMenuItem("开机自动启动");
            _miAutoStart.CheckOnClick = true;
            _miAutoStart.Checked = AutoStart.IsEnabled();
            _miAutoStart.CheckedChanged += delegate { AutoStart.SetEnabled(_miAutoStart.Checked); };
            menu.Items.Add(_miAutoStart);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出", null, delegate { ExitApp(); });

            _tray.ContextMenuStrip = menu;
            _tray.Visible = true;
            UpdateTrayText();
        }

        private void UpdateTrayText()
        {
            string s = "OneNote 数位板快捷键";
            if (_paused) s += "（已暂停）";
            if (_latchCtrl) s += "（Ctrl锁定）";
            if (s.Length > 62) s = s.Substring(0, 62);
            _tray.Text = s;
        }

        private void Notify(string title, string text)
        {
            try { _tray.ShowBalloonTip(2000, title, text, ToolTipIcon.Info); }
            catch { }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            InstallHook();
            Log.Write("started, hook=" + (_hook != IntPtr.Zero) + " keys=" + _config.KeyNames.Count
                + " default=" + _config.Default.Count + " onenote=" + _config.OneNote.Count);
        }

        private void InstallHook()
        {
            if (_hook != IntPtr.Zero) return;
            _hookProc = HookCallback;
            _hook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, _hookProc, Native.GetModuleHandle(null), 0);
            if (_hook == IntPtr.Zero)
                Log.Write("安装键盘钩子失败, 错误码=" + Marshal.GetLastWin32Error());
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int vk = Marshal.PtrToStructure<Native.KBDLLHOOKSTRUCT>(lParam).vkCode;
                if (KeyName.IsF13ToF24((byte)vk) && _config.KeyNames.ContainsKey(vk))
                {
                    int msg = wParam.ToInt32();
                    bool isDown = msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN;
                    bool isUp = msg == Native.WM_KEYUP || msg == Native.WM_SYSKEYUP;
                    if (isDown)
                    {
                        if (_down[vk]) return (IntPtr)1;
                        _down[vk] = true;
                        Native.PostMessage(Handle, WM_HOTKEYMSG, (IntPtr)vk, (IntPtr)1);
                        return (IntPtr)1;
                    }
                    if (isUp)
                    {
                        _down[vk] = false;
                        Native.PostMessage(Handle, WM_HOTKEYMSG, (IntPtr)vk, (IntPtr)0);
                        return (IntPtr)1;
                    }
                }
            }
            return Native.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEYMSG)
            {
                int vk = (int)m.WParam;
                bool isDown = m.LParam != IntPtr.Zero;
                try
                {
                    if (isDown) OnKeyDown(vk); else OnKeyUp(vk);
                }
                catch (Exception ex) { Log.Write("处理按键出错: " + ex.Message); }
                return;
            }
            base.WndProc(ref m);
        }

        private void OnKeyDown(int vk)
        {
            if (_paused) return;
            var b = _config.Get((byte)vk, IsOneNoteForeground());
            if (b == null) return;
            _pressTime[vk] = DateTime.UtcNow;
            if (string.IsNullOrEmpty(b.Hold) && !string.IsNullOrEmpty(b.Tap))
            {
                Execute(b.Tap);
                Log.Write(KeyName.FxName((byte)vk) + " -> " + b.Tap);
            }
        }

        private void OnKeyUp(int vk)
        {
            if (_paused) return;
            var b = _config.Get((byte)vk, IsOneNoteForeground());
            if (b == null) return;
            if (string.IsNullOrEmpty(b.Hold)) return;
            DateTime t;
            int ms = 0;
            if (_pressTime.TryGetValue(vk, out t)) ms = (int)(DateTime.UtcNow - t).TotalMilliseconds;
            string action = ms >= HoldMs ? b.Hold : b.Tap;
            if (!string.IsNullOrEmpty(action))
            {
                Execute(action);
                Log.Write(KeyName.FxName((byte)vk) + " (" + (ms >= HoldMs ? "长按" : "短按") + ") -> " + action);
            }
        }

        private bool IsOneNoteForeground()
        {
            string p = Native.ForegroundProcessName();
            return p.Equals("ONENOTE", StringComparison.OrdinalIgnoreCase) || p.Equals("onenotem", StringComparison.OrdinalIgnoreCase);
        }

        private void Execute(string action)
        {
            if (string.IsNullOrEmpty(action)) return;
            int colon = action.IndexOf(':');
            string verb = (colon < 0 ? action : action.Substring(0, colon)).Trim().ToLowerInvariant();
            string arg = colon < 0 ? "" : action.Substring(colon + 1).Trim();
            try
            {
                switch (verb)
                {
                    case "none": return;
                    case "hotkey": SendHotkey(arg); return;
                    case "tool": OneNoteBridge.ActivateTool(arg, ref _lastPen); return;
                    case "toggle":
                        if (arg.ToLowerInvariant() == "select" || arg.ToLowerInvariant() == "mouse")
                            OneNoteBridge.ToggleSelect(ref _lastPen);
                        else SendHotkey(arg);
                        return;
                    case "screenshot": DoScreenshot(); return;
                    case "latch":
                        if (arg.ToLowerInvariant() == "ctrl") ToggleLatchCtrl();
                        return;
                    case "wheel": SendWheel(arg); return;
                    default:
                        Log.Write("未知动作: " + action);
                        return;
                }
            }
            catch (Exception ex) { Log.Write("执行动作失败 [" + action + "]: " + ex.Message); }
        }

        private void DoScreenshot()
        {
            IntPtr fg = Native.ForegroundWindow();
            string title = Native.WindowText(fg);
            string proc = Native.ForegroundProcessName();
            bool snipping = title.IndexOf("截图", StringComparison.Ordinal) >= 0
                            || title.IndexOf("Snip", StringComparison.OrdinalIgnoreCase) >= 0
                            || proc.Equals("ScreenClippingHost", StringComparison.OrdinalIgnoreCase)
                            || proc.Equals("SnippingTool", StringComparison.OrdinalIgnoreCase);
            if (snipping)
            {
                SendHotkey("esc");
                Log.Write("截屏界面已在, 发送 Esc 取消");
            }
            else
            {
                SendHotkey("win+shift+s");
                Log.Write("发送 Win+Shift+S 截屏");
            }
        }

        private void ToggleLatchCtrl()
        {
            if (_latchCtrl) ReleaseLatchCtrl("手动解锁");
            else
            {
                Native.Down(0x11);
                _latchCtrl = true;
                _latchTime = DateTime.UtcNow;
                _latchProcess = Native.ForegroundProcessName();
                Notify("Ctrl 已锁定", "现在用笔上按键滚轮 = 缩放；再按一次解锁（10 秒后自动解锁）");
                UpdateTrayText();
                Log.Write("Ctrl 锁定");
            }
        }

        private void ReleaseLatchCtrl(string reason)
        {
            if (!_latchCtrl) return;
            Native.Up(0x11);
            _latchCtrl = false;
            UpdateTrayText();
            Log.Write("Ctrl 解锁: " + reason);
        }

        private void OnTimer(object sender, EventArgs e)
        {
            if (!_latchCtrl) return;
            if ((DateTime.UtcNow - _latchTime).TotalSeconds > 10) ReleaseLatchCtrl("超时自动解锁");
            else if (!Native.ForegroundProcessName().Equals(_latchProcess, StringComparison.OrdinalIgnoreCase)) ReleaseLatchCtrl("切换了程序");
        }

        private static readonly Dictionary<string, byte> Modifiers = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
        {
            { "ctrl", 0x11 }, { "control", 0x11 },
            { "alt", 0x12 }, { "menu", 0x12 },
            { "shift", 0x10 },
            { "win", 0x5B }, { "windows", 0x5B }, { "lwin", 0x5B }
        };

        private void SendHotkey(string combo)
        {
            if (string.IsNullOrEmpty(combo)) return;
            string[] parts = combo.Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            var mods = new List<byte>();
            byte key = 0;
            bool hasKey = false;
            foreach (string raw in parts)
            {
                string p = raw.Trim();
                byte mv;
                if (Modifiers.TryGetValue(p, out mv)) { mods.Add(mv); continue; }
                byte kv;
                if (KeyName.TryGet(p, out kv)) { key = kv; hasKey = true; }
                else Log.Write("不认识的热键部分: " + p + " (组合 " + combo + ")");
            }
            if (!hasKey) return;
            for (int i = 0; i < mods.Count; i++) Native.Down(mods[i]);
            Native.Down(key);
            Native.Up(key);
            for (int i = mods.Count - 1; i >= 0; i--) Native.Up(mods[i]);
        }

        private void SendWheel(string dir)
        {
            const uint MOUSEEVENTF_WHEEL = 0x0800;
            int delta = dir.Trim().ToLowerInvariant() == "down" ? -120 : 120;
            mouse_event(MOUSEEVENTF_WHEEL, 0, 0, (uint)delta, UIntPtr.Zero);
        }

        [DllImport("user32.dll")]
        private static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, UIntPtr dwExtraInfo);

        private void Reload(bool notify)
        {
            try
            {
                _config = Config.Load(_configPath);
                Log.Write("配置已重新加载, 键数=" + _config.KeyNames.Count);
                if (notify) Notify("配置已重新加载", "键数: " + _config.KeyNames.Count);
            }
            catch (Exception ex) { Log.Write("重新加载配置失败: " + ex.Message); }
        }

        private void EditConfig()
        {
            try
            {
                if (!File.Exists(_configPath))
                    File.WriteAllText(_configPath, "", new UTF8Encoding(true));
                string text = File.ReadAllText(_configPath, Encoding.UTF8);
                using (var f = new ConfigEditorForm(_configPath, text, delegate { Reload(true); }))
                {
                    f.ShowDialog();
                }
            }
            catch (Exception ex)
            {
                Log.Write("编辑配置失败: " + ex.Message);
                Notify("编辑配置失败", ex.Message);
            }
        }

        private void OpenConfig()
        {
            try { if (!File.Exists(_configPath)) File.WriteAllText(_configPath, "", Encoding.UTF8); } catch { }
            try
            {
                Process.Start(new ProcessStartInfo(_configPath) { UseShellExecute = true, WorkingDirectory = _exeDir });
                Log.Write("打开配置(关联程序)");
                return;
            }
            catch (Exception ex) { Log.Write("打开配置(关联)失败: " + ex.Message); }
            try
            {
                Process.Start(new ProcessStartInfo("notepad.exe", "\"" + _configPath + "\"") { UseShellExecute = true, WorkingDirectory = _exeDir });
                Log.Write("打开配置(notepad)");
                return;
            }
            catch (Exception ex) { Log.Write("打开配置(notepad)失败: " + ex.Message); }
            try { Clipboard.SetText(_configPath); Notify("打开失败", "配置路径已复制到剪贴板"); }
            catch { }
        }

        private void ExitApp()
        {
            try { if (_hook != IntPtr.Zero) Native.UnhookWindowsHookEx(_hook); } catch { }
            try { ReleaseLatchCtrl("程序退出"); } catch { }
            try { _tray.Visible = false; _tray.Dispose(); } catch { }
            Log.Write("退出");
            Application.Exit();
        }
    }

    internal sealed class ConfigEditorForm : Form
    {
        private readonly TextBox _tb;
        private readonly string _path;
        private readonly Action _onSaved;

        public ConfigEditorForm(string path, string text, Action onSaved)
        {
            _path = path;
            _onSaved = onSaved;

            Text = "编辑配置 - OneNotePenSwitch (pens.ini)";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1000, 760);
            MinimizeBox = false;
            ShowInTaskbar = true;
            TopMost = true;
            Icon = SystemIcons.Application;

            _tb = new TextBox();
            _tb.Multiline = true;
            _tb.AcceptsReturn = true;
            _tb.AcceptsTab = true;
            _tb.WordWrap = false;
            _tb.ScrollBars = ScrollBars.Both;
            _tb.Dock = DockStyle.Fill;
            _tb.Font = new Font("Consolas", 12f);
            _tb.Text = NormalizeNewlines(text);

            var panel = new Panel();
            panel.Dock = DockStyle.Bottom;
            panel.Height = 48;

            var btnSaveReload = new Button();
            btnSaveReload.Text = "保存并重新加载";
            btnSaveReload.SetBounds(12, 9, 140, 30);
            btnSaveReload.Click += delegate { if (SaveConfig()) { _onSaved(); Close(); } };

            var btnSave = new Button();
            btnSave.Text = "保存";
            btnSave.SetBounds(162, 9, 90, 30);
            btnSave.Click += delegate { if (SaveConfig()) Close(); };

            var btnCancel = new Button();
            btnCancel.Text = "取消";
            btnCancel.SetBounds(262, 9, 90, 30);
            btnCancel.Click += delegate { Close(); };

            var tip = new Label();
            tip.Text = "改完点“保存并重新加载”即可生效；格式：F13=动作   F13.hold=长按动作";
            tip.AutoSize = true;
            tip.SetBounds(366, 16, 0, 0);

            panel.Controls.Add(btnSaveReload);
            panel.Controls.Add(btnSave);
            panel.Controls.Add(btnCancel);
            panel.Controls.Add(tip);

            Controls.Add(_tb);
            Controls.Add(panel);
        }

        private static string NormalizeNewlines(string s)
        {
            if (s == null) return "";
            s = s.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", "\r\n");
            return s;
        }

        private bool SaveConfig()
        {
            try
            {
                File.WriteAllText(_path, _tb.Text, new UTF8Encoding(true));
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("保存失败: " + ex.Message, "OneNotePenSwitch",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }
    }

    internal static class AutoStart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "OneNotePenSwitch";

        public static bool IsEnabled()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey))
                {
                    if (k == null) return false;
                    return k.GetValue(ValueName) != null;
                }
            }
            catch { return false; }
        }

        public static void SetEnabled(bool on)
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k == null) return;
                    if (on) k.SetValue(ValueName, "\"" + Application.ExecutablePath + "\"");
                    else k.DeleteValue(ValueName, false);
                }
            }
            catch (Exception ex) { Log.Write("设置开机启动失败: " + ex.Message); }
        }
    }

    internal static class OneNoteBridge
    {
        private static readonly string[] PenHints = new string[] { "笔:", "荧光笔", "画笔", "钢笔" };

        public static void ActivateTool(string name, ref string lastPen)
        {
            try
            {
                if (string.IsNullOrEmpty(name)) return;
                IntPtr h = OneNoteWindow();
                if (h == IntPtr.Zero) { Log.Write("skip: OneNote 不在前台"); return; }
                AutomationElement root = AutomationElement.FromHandle(h);
                if (root == null) return;
                AutomationElement target = FindByName(root, name, false);
                if (target == null)
                {
                    if (SelectTab(root, "绘图")) { Thread.Sleep(280); target = FindByName(root, name, false); }
                }
                if (target == null) { Log.Write("notfound: " + name); return; }
                if (!DoInvoke(target)) { Log.Write("invoke-failed: " + name); return; }
                if (IsPenName(name)) lastPen = name;
                Log.Write("ok: " + target.Current.Name);
            }
            catch (Exception ex) { Log.Write("ActivateTool 异常: " + ex.Message); }
        }

        public static void ToggleSelect(ref string lastPen)
        {
            try
            {
                IntPtr h = OneNoteWindow();
                if (h == IntPtr.Zero) { Log.Write("skip: OneNote 不在前台"); return; }
                AutomationElement root = AutomationElement.FromHandle(h);
                if (root == null) return;
                string currentPen = FindSelectedPen(root);
                if (!string.IsNullOrEmpty(currentPen)) lastPen = currentPen;
                AutomationElement sel = FindByName(root, "选择", true);
                if (sel == null)
                {
                    if (SelectTab(root, "绘图")) { Thread.Sleep(280); sel = FindByName(root, "选择", true); }
                }
                if (sel == null) { Log.Write("notfound: 选择"); return; }
                bool isOn = false;
                try
                {
                    object tp;
                    if (sel.TryGetCurrentPattern(TogglePattern.Pattern, out tp))
                        isOn = ((TogglePattern)tp).Current.ToggleState == ToggleState.On;
                }
                catch { }
                if (isOn)
                {
                    ActivateTool(lastPen, ref lastPen);
                    Log.Write("toggle: 鼠标 -> " + lastPen);
                }
                else
                {
                    DoInvoke(sel);
                    Log.Write("toggle: 笔 -> 选择(鼠标)");
                }
            }
            catch (Exception ex) { Log.Write("ToggleSelect 异常: " + ex.Message); }
        }

        private static bool IsPenName(string name)
        {
            foreach (string p in PenHints) if (name.IndexOf(p, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        private static string FindSelectedPen(AutomationElement root)
        {
            try
            {
                var all = root.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition);
                foreach (AutomationElement e in all)
                {
                    string n = e.Current.Name;
                    if (string.IsNullOrEmpty(n) || !IsPenName(n)) continue;
                    try
                    {
                        object sp;
                        if (e.TryGetCurrentPattern(SelectionItemPattern.Pattern, out sp) && ((SelectionItemPattern)sp).Current.IsSelected)
                            return n;
                    }
                    catch { }
                }
            }
            catch { }
            return null;
        }

        private static IntPtr OneNoteWindow()
        {
            IntPtr fg = Native.ForegroundWindow();
            uint pid;
            Native.GetWindowThreadProcessId(fg, out pid);
            if (pid == 0) return IntPtr.Zero;
            string name;
            try { name = Process.GetProcessById((int)pid).ProcessName; }
            catch { return IntPtr.Zero; }
            if (!name.Equals("ONENOTE", StringComparison.OrdinalIgnoreCase) && !name.Equals("onenotem", StringComparison.OrdinalIgnoreCase))
                return IntPtr.Zero;
            try
            {
                Process p = Process.GetProcessById((int)pid);
                if (p.MainWindowHandle != IntPtr.Zero) return p.MainWindowHandle;
            }
            catch { }
            return fg;
        }

        private static bool SelectTab(AutomationElement root, string tabName)
        {
            try
            {
                var all = root.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition);
                foreach (AutomationElement e in all)
                {
                    try
                    {
                        if (!e.Current.ControlType.Equals(ControlType.TabItem)) continue;
                        if (e.Current.Name.IndexOf(tabName, StringComparison.Ordinal) < 0) continue;
                        object sp;
                        if (e.TryGetCurrentPattern(SelectionItemPattern.Pattern, out sp))
                        {
                            ((SelectionItemPattern)sp).Select();
                            return true;
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return false;
        }

        private static AutomationElement FindByName(AutomationElement root, string name, bool exact)
        {
            try
            {
                var all = root.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition);
                AutomationElement best = null;
                foreach (AutomationElement e in all)
                {
                    try
                    {
                        string n = e.Current.Name;
                        if (string.IsNullOrEmpty(n)) continue;
                        ControlType t = e.Current.ControlType;
                        if (!t.Equals(ControlType.Button) && !t.Equals(ControlType.SplitButton) && !t.Equals(ControlType.MenuItem) && !t.Equals(ControlType.ListItem)) continue;
                        bool hit = exact ? n.Equals(name, StringComparison.Ordinal) : n.IndexOf(name, StringComparison.Ordinal) >= 0;
                        if (!hit) continue;
                        if (exact) return e;
                        if (n.Length <= name.Length + 12) return e;
                        if (best == null) best = e;
                    }
                    catch { }
                }
                return best;
            }
            catch { return null; }
        }

        private static bool DoInvoke(AutomationElement e)
        {
            try
            {
                object pattern;
                if (e.TryGetCurrentPattern(InvokePattern.Pattern, out pattern)) { ((InvokePattern)pattern).Invoke(); return true; }
                if (e.TryGetCurrentPattern(SelectionItemPattern.Pattern, out pattern)) { ((SelectionItemPattern)pattern).Select(); return true; }
                if (e.TryGetCurrentPattern(TogglePattern.Pattern, out pattern))
                {
                    var tp = (TogglePattern)pattern;
                    if (tp.Current.ToggleState != ToggleState.On) tp.Toggle();
                    return true;
                }
                if (e.TryGetCurrentPattern(ExpandCollapsePattern.Pattern, out pattern)) { ((ExpandCollapsePattern)pattern).Expand(); return true; }
            }
            catch (Exception ex) { Log.Write("DoInvoke: " + ex.Message); }
            return false;
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            try { Environment.CurrentDirectory = Path.GetDirectoryName(Application.ExecutablePath); } catch { }
            Application.EnableVisualStyles();

            if (args.Length >= 2 && args[0].Equals("--act", StringComparison.OrdinalIgnoreCase))
            {
                string dir = Path.GetDirectoryName(Application.ExecutablePath);
                Log.Init(Path.Combine(dir, "log.txt"));
                string act = args[1];
                int colon = act.IndexOf(':');
                string verb = colon < 0 ? act : act.Substring(0, colon).Trim().ToLowerInvariant();
                string arg = colon < 0 ? "" : act.Substring(colon + 1).Trim();
                if (verb == "tool")
                {
                    string last = "笔: 黑色";
                    OneNoteBridge.ActivateTool(arg, ref last);
                }
                else if (verb == "toggle")
                {
                    string last = "笔: 黑色";
                    OneNoteBridge.ToggleSelect(ref last);
                }
                else if (verb == "screenshot")
                {
                    IntPtr fg = Native.ForegroundWindow();
                    string title = Native.WindowText(fg);
                    if (title.IndexOf("截图", StringComparison.Ordinal) >= 0)
                    {
                        Native.Down(0x1B); Native.Up(0x1B);
                    }
                    else
                    {
                        Native.Down(0x5B); Native.Down(0x10); Native.Down(0x53);
                        Native.Up(0x53); Native.Up(0x10); Native.Up(0x5B);
                    }
                }
                return;
            }

            if (args.Length >= 1 && args[0].Equals("--edit-config", StringComparison.OrdinalIgnoreCase))
            {
                string pc = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "pens.ini");
                string txt = File.Exists(pc) ? File.ReadAllText(pc, Encoding.UTF8) : "";
                Application.Run(new ConfigEditorForm(pc, txt, delegate { }));
                return;
            }

            if (args.Length >= 1 && args[0].Equals("--open-config", StringComparison.OrdinalIgnoreCase))
            {
                string p = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "pens.ini");
                try { Process.Start(new ProcessStartInfo(p) { UseShellExecute = true }); }
                catch
                {
                    try { Process.Start(new ProcessStartInfo("notepad.exe", "\"" + p + "\"") { UseShellExecute = true }); } catch { }
                }
                return;
            }

            bool created;
            using (var mutex = new Mutex(true, "OneNotePenSwitch.SingleInstance", out created))
            {
                if (!created) return;
                Application.Run(new MainForm());
            }
        }
    }
}
