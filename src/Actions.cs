// OneNotePenSwitch v3 - 按键表与动作执行
using System;

namespace OneNotePenSwitch
{
    internal enum ActionId { None, Esc, CyclePen, TogglePenMouse, Voice, Undo, Redo, Screenshot, Copy, Paste, ZoomIn, ZoomOut, CtrlDown, CtrlUp }
    internal enum KeyMode { Tap, TapHold, TapHoldRepeat, Momentary }

    // 一个可分配的"功能位"模板: 8 个板键各自绑定一个模板 (settings.json 的 bindings 数组)
    internal sealed class BindingTemplate
    {
        public string Id;        // settings.json 中使用的 id
        public string Name;      // 选择面板里显示的名字
        public string Label;     // 键位卡上的文字
        public string Note;      // 键位卡上的长按说明 (可为空)
        public string Scope;     // "全局" / "OneNote" / ""
        public KeyMode Mode;
        public ActionId A, B;
        public bool AOneNote;    // A 动作是否只在 OneNote 生效

        public BindingTemplate(string id, string name, string label, string note, string scope, KeyMode mode, ActionId a, ActionId b = ActionId.None, bool aOneNote = false)
        {
            Id = id; Name = name; Label = label; Note = note; Scope = scope; Mode = mode; A = a; B = b; AOneNote = aOneNote;
        }
    }

    internal static class KeyTable
    {
        public const int FirstVk = 0x7C;   // F13
        public const int KeyCount = 8;     // F13..F20
        public const string NoneId = "none";

        // 功能位目录 (选择面板的显示顺序)
        public static readonly BindingTemplate[] Catalog =
        {
            new BindingTemplate("esc",        "Esc",            "Esc",        "",         "全局",   KeyMode.Tap,          ActionId.Esc),
            new BindingTemplate("cycle",      "循环画笔",       "循环画笔",   "",         "OneNote", KeyMode.Tap,          ActionId.CyclePen,        ActionId.None,   true),
            new BindingTemplate("penmouse",   "笔 ↔ 鼠标",      "笔 ↔ 鼠标",  "长按语音", "OneNote", KeyMode.TapHold,      ActionId.TogglePenMouse,  ActionId.Voice,  true),
            new BindingTemplate("undo",       "撤销",           "撤销",       "长按重做", "全局",   KeyMode.TapHold,      ActionId.Undo,            ActionId.Redo),
            new BindingTemplate("screenshot", "截屏",           "截图",       "",         "全局",   KeyMode.Tap,          ActionId.Screenshot),
            new BindingTemplate("copy",       "复制",           "复制",       "长按放大", "全局",   KeyMode.TapHoldRepeat, ActionId.Copy,           ActionId.ZoomIn),
            new BindingTemplate("paste",      "粘贴",           "粘贴",       "长按缩小", "全局",   KeyMode.TapHoldRepeat, ActionId.Paste,          ActionId.ZoomOut),
            new BindingTemplate("ctrl",       "按住 Ctrl",      "按住 = Ctrl", "",        "全局",   KeyMode.Momentary,    ActionId.CtrlDown,        ActionId.CtrlUp),
            new BindingTemplate(NoneId,       "无（停用这个键）", "—",         "",         "",       KeyMode.Tap,          ActionId.None),
        };

        // 默认分配: F13..F20
        public static readonly string[] DefaultIds = { "esc", "cycle", "penmouse", "screenshot", "undo", "copy", "paste", "ctrl" };

        private static readonly BindingTemplate[] _byVk = new BindingTemplate[256];

        public static BindingTemplate Find(string id)
        {
            if (id == null) return null;
            foreach (var t in Catalog) if (t.Id == id) return t;
            return null;
        }

        public static bool IsValid(string id) { return Find(id) != null; }

        // 按 settings.Bindings 重建 VK -> 功能位 映射 (钩子回调里 O(1) 查表)
        public static void Apply(string[] bindings)
        {
            for (int i = 0; i < 256; i++) _byVk[i] = null;
            for (int i = 0; i < KeyCount; i++)
            {
                string id = (bindings != null && i < bindings.Length) ? bindings[i] : null;
                _byVk[FirstVk + i] = Find(id) ?? Find(DefaultIds[i]);
            }
        }

        public static BindingTemplate Get(byte vk) { return _byVk[vk]; }
    }

    internal static class Actions
    {
        // 组合键的修饰键数组是常量, 静态缓存避免每次按键分配
        private static readonly byte[] ModWin = { 0x5B };
        private static readonly byte[] ModCtrl = { 0x11 };
        private static readonly byte[] ModWinShift = { 0x5B, 0x10 };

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
                case ActionId.Voice: SendCombo(ModWin, 0x48); break;            // Win+H
                case ActionId.Undo: SendCombo(ModCtrl, 0x5A); break;            // Ctrl+Z
                case ActionId.Redo: SendCombo(ModCtrl, 0x59); break;            // Ctrl+Y
                case ActionId.Screenshot: Screenshot(); break;
                case ActionId.Copy: SendCombo(ModCtrl, 0x43); break;            // Ctrl+C
                case ActionId.Paste: SendCombo(ModCtrl, 0x56); break;           // Ctrl+V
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
            else { SendCombo(ModWinShift, 0x53); Log.Write("发送 Win+Shift+S 截屏"); }
        }
    }
}
