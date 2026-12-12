// OneNotePenSwitch v3 - 自检模式 (诊断用: 直接调用动作, 不经钩子)
using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace OneNotePenSwitch
{
    internal static class SelfTest
    {
        public static void Run(string action)
        {
            string exeDir = Path.GetDirectoryName(Application.ExecutablePath);
            Log.Init(Path.Combine(exeDir, "log.txt"));
            var settings = SettingsStore.Load(SettingsStore.PathFor(exeDir));

            Log.Write("selftest: " + action);
            Thread.Sleep(300);
            BringOneNote();
            Thread.Sleep(700); // 等待 OneNote 前台
            Log.Write("selftest foreground=" + Native.ForegroundProcessName());

            switch (action.ToLowerInvariant())
            {
                case "cycle": OneNoteBridge.CyclePen(settings.CyclePens); break;
                case "toggle": OneNoteBridge.ToggleSelect(); break;
                case "esc": Actions.Run(ActionId.Esc); break;
                case "voice": Actions.Run(ActionId.Voice); break;
                case "undo": Actions.Run(ActionId.Undo); break;
                case "redo": Actions.Run(ActionId.Redo); break;
                case "copy": Actions.Run(ActionId.Copy); break;
                case "paste": Actions.Run(ActionId.Paste); break;
                case "screenshot": Actions.Run(ActionId.Screenshot); break;
                case "zoomin": Native.Down(0x11); Actions.Wheel(true); Native.Up(0x11); Log.Write("zoom-in done"); break;
                case "zoomout": Native.Down(0x11); Actions.Wheel(false); Native.Up(0x11); Log.Write("zoom-out done"); break;
                default: Log.Write("selftest: unknown action " + action); break;
            }
            Log.Write("selftest done");
        }

        private static void BringOneNote()
        {
            try
            {
                IntPtr target = IntPtr.Zero;
                foreach (var pr in System.Diagnostics.Process.GetProcessesByName("ONENOTE"))
                    if (pr.MainWindowHandle != IntPtr.Zero) { target = pr.MainWindowHandle; break; }
                if (target == IntPtr.Zero) return;

                Native.ShowWindow(target, 9); // SW_RESTORE

                IntPtr fg = Native.GetForegroundWindow();
                uint fgThread, targetThread;
                Native.GetWindowThreadProcessId(fg, out fgThread);
                Native.GetWindowThreadProcessId(target, out targetThread);
                if (fgThread != 0 && fgThread != targetThread)
                {
                    Native.AttachThreadInput(fgThread, targetThread, true);
                    Native.SetForegroundWindow(target);
                    Native.AttachThreadInput(fgThread, targetThread, false);
                }
                else
                {
                    Native.SetForegroundWindow(target);
                }
            }
            catch { }
        }
    }
}
