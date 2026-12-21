// OneNotePenSwitch v3 - 版本信息与程序入口
using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace OneNotePenSwitch
{
    internal static class AppInfo
    {
        public const string Name = "OneNotePenSwitch";
        public const string Version = "3.2.1";
        public const string RepoUrl = "github.com/kaiyuandejiushu/onenote-pen-switch";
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
