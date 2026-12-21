// OneNotePenSwitch v3 - 配置模型与持久化 (settings.json) + 开机自启
using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Windows.Forms;

namespace OneNotePenSwitch
{
    [DataContract]
    internal sealed class Settings
    {
        [DataMember] public int Version = 4;
        [DataMember] public int HoldMs = 400;             // 长按判定阈值 (ms)
        [DataMember] public int ZoomIntervalMs = 250;     // 连续缩放间隔 (ms, 越小越快)
        [DataMember] public string[] CyclePens = (string[])SettingsStore.DefaultCyclePens.Clone();
        [DataMember] public string[] Bindings = (string[])KeyTable.DefaultIds.Clone();   // F13..F20 各自绑定的功能 id

        public void ResetDefaults()
        {
            HoldMs = 400;
            ZoomIntervalMs = 250;
            CyclePens = (string[])SettingsStore.DefaultCyclePens.Clone();
            Bindings = (string[])KeyTable.DefaultIds.Clone();
        }
    }

    internal static class SettingsStore
    {
        public static readonly string[] DefaultCyclePens = { "笔划橡皮擦", "笔: 红色", "文本笔", "笔: 黑色" };

        public static string PathFor(string exeDir) { return Path.Combine(exeDir, "settings.json"); }

        public static Settings Load(string path)
        {
            var s = new Settings();
            try
            {
                if (File.Exists(path))
                {
                    using (var fs = File.OpenRead(path))
                    {
                        var loaded = (Settings)new DataContractJsonSerializer(typeof(Settings)).ReadObject(fs);
                        if (loaded != null) s = loaded;
                    }
                }
            }
            catch (Exception ex) { Log.Write("读取配置失败: " + ex.Message); }

            if (s.CyclePens == null || s.CyclePens.Length == 0) s.CyclePens = (string[])DefaultCyclePens.Clone();
            if (s.HoldMs < 150 || s.HoldMs > 1200) s.HoldMs = 400;
            if (s.ZoomIntervalMs < 100 || s.ZoomIntervalMs > 1000) s.ZoomIntervalMs = 250;

            // 按键分配: 长度必须为 8, 未知 id 回退默认
            if (s.Bindings == null || s.Bindings.Length != KeyTable.KeyCount)
                s.Bindings = (string[])KeyTable.DefaultIds.Clone();
            else
                for (int i = 0; i < s.Bindings.Length; i++)
                    if (!KeyTable.IsValid(s.Bindings[i])) s.Bindings[i] = KeyTable.DefaultIds[i];
            s.Version = 4;

            if (!File.Exists(path)) Save(path, s);   // 首次运行生成默认配置，方便用户查看/编辑
            return s;
        }

        public static void Save(string path, Settings s)
        {
            try
            {
                s.Version = 4;
                using (var fs = File.Create(path))
                    new DataContractJsonSerializer(typeof(Settings)).WriteObject(fs, s);
            }
            catch (Exception ex) { Log.Write("保存配置失败: " + ex.Message); }
        }
    }

    internal static class AutoStart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "OneNotePenSwitch";

        public static bool IsEnabled()
        {
            try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey)) { if (k == null) return false; return k.GetValue(ValueName) != null; } }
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
}
