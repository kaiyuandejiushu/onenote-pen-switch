// OneNotePenSwitch v3 - 系统底层 (P/Invoke): 钩子/注入/窗口/进程名/分层窗口
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace OneNotePenSwitch
{
    internal static class Native
    {
        public const int WH_KEYBOARD_LL = 13;
        public const int WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_SYSKEYDOWN = 0x0104, WM_SYSKEYUP = 0x0105;
        public const int WM_APP = 0x8000;

        public const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        public const uint KEYEVENTF_KEYUP = 0x0002;
        public const uint MOUSEEVENTF_WHEEL = 0x0800;

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT { public int vkCode, scanCode, flags, time; public IntPtr dwExtraInfo; }

        public delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int max);
        [DllImport("user32.dll")] public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
        [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint uCode, uint uMapType);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] public static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, UIntPtr dwExtraInfo);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);

        // ---- 进程名 (QueryFullProcessImageName, 比 Process.GetProcessById 轻; 前台窗不变时走缓存) ----
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool QueryFullProcessImageName(IntPtr hProcess, uint flags, StringBuilder sb, ref int size);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);

        private static IntPtr _fgHandle;
        private static string _fgName;

        public static IntPtr ForegroundWindow() { return GetForegroundWindow(); }

        public static string ForegroundProcessName()
        {
            IntPtr h = GetForegroundWindow();
            if (h == _fgHandle && _fgName != null) return _fgName;
            string name = QueryProcessName(h);
            _fgHandle = h; _fgName = name;
            return name;
        }

        private static string QueryProcessName(IntPtr h)
        {
            try
            {
                uint pid; GetWindowThreadProcessId(h, out pid);
                if (pid == 0) return "";
                IntPtr hp = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
                if (hp == IntPtr.Zero) return Process.GetProcessById((int)pid).ProcessName;   // 极少数进程打不开时退回旧方式
                try
                {
                    var sb = new StringBuilder(512); int size = sb.Capacity;
                    if (QueryFullProcessImageName(hp, 0, sb, ref size)) return Path.GetFileNameWithoutExtension(sb.ToString());
                }
                finally { CloseHandle(hp); }
                return "";
            }
            catch { return ""; }
        }

        public static bool IsOneNoteForeground()
        {
            string p = ForegroundProcessName();
            return p.Equals("ONENOTE", StringComparison.OrdinalIgnoreCase)
                || p.Equals("onenotem", StringComparison.OrdinalIgnoreCase);
        }

        public static string WindowText(IntPtr h) { var sb = new StringBuilder(512); GetWindowText(h, sb, sb.Capacity); return sb.ToString(); }

        // ---- 分层窗口 (拖动时的"浮起胶囊"用: 逐像素 alpha + 阴影) ----
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; public SIZE(int w, int h) { cx = w; cy = h; } }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
        [DllImport("user32.dll", SetLastError = true)] public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

        // 32bpp 顶向下 DIB: Graphics.GetHdc 得到的 DIB 在 ULW 下 alpha 不可靠, 手动建 DIB 并整块拷像素
        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFOHEADER
        {
            public int biSize, biWidth, biHeight;
            public short biPlanes, biBitCount;
            public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
        }
        [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hdc);

        // ---- 键盘注入 (扫描码必须正确, 否则新版记事本/Chromium 可能不响应 Ctrl+C 这类组合键) ----
        public static void Down(byte vk) { keybd_event(vk, ScanOf(vk), FlagsOf(vk), UIntPtr.Zero); }
        public static void Up(byte vk) { keybd_event(vk, ScanOf(vk), FlagsOf(vk) | KEYEVENTF_KEYUP, UIntPtr.Zero); }

        private static byte ScanOf(byte vk) { return (byte)(MapVirtualKey(vk, 0) & 0xFF); }

        // 方向键/Home/End/Insert/Delete 等需要 EXTENDEDKEY 标志
        private static uint FlagsOf(byte vk)
        {
            switch (vk)
            {
                case 0x21: case 0x22: case 0x23: case 0x24: case 0x25: case 0x26:
                case 0x27: case 0x28: case 0x2D: case 0x2E: case 0x90: case 0x91:
                    return KEYEVENTF_EXTENDEDKEY;
                default: return 0;
            }
        }
    }
}
