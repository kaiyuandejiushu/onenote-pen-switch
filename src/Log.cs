// OneNotePenSwitch v3 - 运行日志: 持久 StreamWriter 逐行 flush (替代每行重开文件), 启动时超过 300KB 清空
using System;
using System.IO;
using System.Text;

namespace OneNotePenSwitch
{
    internal static class Log
    {
        private static readonly object _sync = new object();
        private static string _path;
        private static StreamWriter _writer;

        public static void Init(string path)
        {
            lock (_sync)
            {
                CloseWriter();
                _path = path;
                try { if (File.Exists(_path) && new FileInfo(_path).Length > 300 * 1024) File.Delete(_path); } catch { }
            }
        }

        public static void Write(string msg)
        {
            try
            {
                lock (_sync)
                {
                    if (_writer == null && !string.IsNullOrEmpty(_path))
                        _writer = new StreamWriter(new FileStream(_path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite), Encoding.UTF8) { AutoFlush = true };
                    if (_writer != null) _writer.WriteLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + msg);
                }
            }
            catch { }
        }

        public static void Close()
        {
            lock (_sync) { CloseWriter(); }
        }

        private static void CloseWriter()
        {
            if (_writer == null) return;
            try { _writer.Dispose(); } catch { }
            _writer = null;
        }
    }
}
