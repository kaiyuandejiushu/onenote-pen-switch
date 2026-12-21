// OneNotePenSwitch v3 - 按键表与动作执行
using System;

namespace OneNotePenSwitch
{
    internal enum ActionId { None, Esc, CyclePen, TogglePenMouse, Voice, Undo, Redo, Screenshot, Copy, Paste, ZoomIn, ZoomOut, CtrlDown, CtrlUp }
    internal enum KeyMode { Tap, TapHold, TapHoldRepeat, Momentary }

    internal sealed class KeyBinding
    {
        public byte Vk;
        public KeyMode Mode;
        public ActionId A, B;
        public bool AOneNote;   // A 动作是否只在 OneNote 生效

        public KeyBinding(byte vk, KeyMode mode, ActionId a, ActionId b = ActionId.None, bool aOneNote = false)
        { Vk = vk; Mode = mode; A = a; B = b; AOneNote = aOneNote; }
    }

    internal static class KeyTable
    {
        public static readonly KeyBinding[] All =
        {
            new KeyBinding(0x7C, KeyMode.Tap, ActionId.Esc),                                             // F13 Esc
            new KeyBinding(0x7D, KeyMode.Tap, ActionId.CyclePen, ActionId.None, true),                   // F14 循环画笔 (仅 OneNote)
            new KeyBinding(0x7E, KeyMode.TapHold, ActionId.TogglePenMouse, ActionId.Voice, true),        // F15 笔↔鼠标 / 长按语音
            new KeyBinding(0x7F, KeyMode.Tap, ActionId.Screenshot),                                      // F16 截图
            new KeyBinding(0x80, KeyMode.TapHold, ActionId.Undo, ActionId.Redo),                         // F17 撤销 / 重做
            new KeyBinding(0x81, KeyMode.TapHoldRepeat, ActionId.Copy, ActionId.ZoomIn),                 // F18 复制 / 长按放大
            new KeyBinding(0x82, KeyMode.TapHoldRepeat, ActionId.Paste, ActionId.ZoomOut),               // F19 粘贴 / 长按缩小
            new KeyBinding(0x83, KeyMode.Momentary, ActionId.CtrlDown, ActionId.CtrlUp),                 // F20 按住=Ctrl
        };

        public static KeyBinding Get(byte vk)
        {
            foreach (var b in All) if (b.Vk == vk) return b;
            return null;
        }
    }

    internal static class Actions
    {
        private static void SendCombo(byte[] mods, byte key)
        {
            foreach (var m in mods) Native.Down(m);
            Native.Down(key); Native.Up(key);
            for (int i = mods.Length - 1; i >= 0; i--) Native.Up(mods[i]);
        }

        private static void SendKey(byte vk) { Native.Down(vk); Native.Up(vk); }

        public static void Wheel(bool up)
        {
            Native.mouse_event(Native.MOUSEEVENTF_WHEEL, 0, 0, (uint)(up ? 120 : -120), UIntPtr.Zero);
        }

        public static void Run(ActionId a)
        {
            switch (a)
            {
                case ActionId.Esc: SendKey(0x1B); break;
                case ActionId.Voice: SendCombo(new byte[] { 0x5B }, 0x48); break;            // Win+H
                case ActionId.Undo: SendCombo(new byte[] { 0x11 }, 0x5A); break;             // Ctrl+Z
                case ActionId.Redo: SendCombo(new byte[] { 0x11 }, 0x59); break;             // Ctrl+Y
                case ActionId.Screenshot: Screenshot(); break;
                case ActionId.Copy: SendCombo(new byte[] { 0x11 }, 0x43); break;             // Ctrl+C
                case ActionId.Paste: SendCombo(new byte[] { 0x11 }, 0x56); break;            // Ctrl+V
                case ActionId.CtrlDown: Native.Down(0x11); break;
                case ActionId.CtrlUp: Native.Up(0x11); break;
                // CyclePen / TogglePenMouse 由 Engine 调用(需要 settings.CyclePens)
            }
        }

        private static void Screenshot()
        {
            IntPtr fg = Native.ForegroundWindow();
            string title = Native.WindowText(fg);
            string proc = Native.ForegroundProcessName();
            bool open = title.IndexOf("截图", StringComparison.Ordinal) >= 0
                || title.IndexOf("Snip", StringComparison.OrdinalIgnoreCase) >= 0
                || proc.Equals("ScreenClippingHost", StringComparison.OrdinalIgnoreCase)
                || proc.Equals("SnippingTool", StringComparison.OrdinalIgnoreCase);
            if (open) { SendKey(0x1B); Log.Write("截屏界面已打开, 发送 Esc 取消"); }
            else { SendCombo(new byte[] { 0x5B, 0x10 }, 0x53); Log.Write("发送 Win+Shift+S 截屏"); }
        }
    }
}
