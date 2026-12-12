// OneNotePenSwitch v3 - OneNote UI Automation 桥 (画笔循环 / 笔↔鼠标切换)
using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Automation;

namespace OneNotePenSwitch
{
    internal static class OneNoteBridge
    {
        private static readonly string[] PenHints = { "笔:", "荧光笔", "画笔", "钢笔" };

        private static AutomationElement _root;
        private static IntPtr _rootHandle;
        private static readonly Dictionary<string, AutomationElement> _cache = new Dictionary<string, AutomationElement>();

        private static string _lastPen = "笔: 黑色";
        private static int _cycleIndex = 0;

        private static IntPtr OneNoteWindow()
        {
            if (!Native.IsOneNoteForeground()) return IntPtr.Zero;
            return Native.ForegroundWindow();
        }

        private static AutomationElement Root()
        {
            IntPtr h = OneNoteWindow();
            if (h == IntPtr.Zero) { _root = null; return null; }
            if (_root == null || _rootHandle != h) { _root = AutomationElement.FromHandle(h); _rootHandle = h; _cache.Clear(); }
            return _root;
        }

        private static AutomationElement Find(string name)
        {
            AutomationElement e;
            if (_cache.TryGetValue(name, out e)) return e;
            var root = Root(); if (root == null) return null;
            e = Scan(root, name);
            if (e != null) _cache[name] = e;
            return e;
        }

        private static AutomationElement Scan(AutomationElement root, string name)
        {
            AutomationElement sub = null;
            try
            {
                var all = root.FindAll(TreeScope.Descendants, Condition.TrueCondition);
                foreach (AutomationElement el in all)
                {
                    try
                    {
                        string n = el.Current.Name;
                        if (string.IsNullOrEmpty(n)) continue;
                        var t = el.Current.ControlType;
                        if (!t.Equals(ControlType.Button) && !t.Equals(ControlType.SplitButton) && !t.Equals(ControlType.MenuItem) && !t.Equals(ControlType.ListItem)) continue;
                        if (n == name) return el;   // 精确名优先(避免 "选择" 命中 "套索选择")
                        if (sub == null && n.IndexOf(name, StringComparison.Ordinal) >= 0) sub = el;
                    }
                    catch { }
                }
            }
            catch { }
            return sub;
        }

        private static bool TabIsDraw(AutomationElement root)
        {
            try
            {
                var all = root.FindAll(TreeScope.Descendants, Condition.TrueCondition);
                foreach (AutomationElement e in all)
                {
                    try
                    {
                        if (!e.Current.ControlType.Equals(ControlType.TabItem)) continue;
                        if (e.Current.Name.IndexOf("绘图", StringComparison.Ordinal) < 0) continue;
                        object sp;
                        if (e.TryGetCurrentPattern(SelectionItemPattern.Pattern, out sp))
                            return ((SelectionItemPattern)sp).Current.IsSelected;
                    }
                    catch { }
                }
            }
            catch { }
            return true; // 假设已在绘图选项卡
        }

        private static bool SelectTab(AutomationElement root, string tabName)
        {
            try
            {
                var all = root.FindAll(TreeScope.Descendants, Condition.TrueCondition);
                foreach (AutomationElement e in all)
                {
                    try
                    {
                        if (!e.Current.ControlType.Equals(ControlType.TabItem)) continue;
                        if (e.Current.Name.IndexOf(tabName, StringComparison.Ordinal) < 0) continue;
                        object sp;
                        if (e.TryGetCurrentPattern(SelectionItemPattern.Pattern, out sp)) { ((SelectionItemPattern)sp).Select(); return true; }
                    }
                    catch { }
                }
            }
            catch { }
            return false;
        }

        private static bool DoInvoke(AutomationElement e)
        {
            try
            {
                object p;
                if (e.TryGetCurrentPattern(InvokePattern.Pattern, out p)) { ((InvokePattern)p).Invoke(); return true; }
                if (e.TryGetCurrentPattern(SelectionItemPattern.Pattern, out p)) { ((SelectionItemPattern)p).Select(); return true; }
                if (e.TryGetCurrentPattern(TogglePattern.Pattern, out p))
                {
                    var tp = (TogglePattern)p;
                    if (tp.Current.ToggleState != ToggleState.On) tp.Toggle();
                    return true;
                }
                if (e.TryGetCurrentPattern(ExpandCollapsePattern.Pattern, out p)) { ((ExpandCollapsePattern)p).Expand(); return true; }
            }
            catch { }
            return false;
        }

        private static bool IsPenName(string n)
        {
            foreach (var h in PenHints) if (n.IndexOf(h, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        private static string FindSelectedPen(AutomationElement root)
        {
            try
            {
                var all = root.FindAll(TreeScope.Descendants, Condition.TrueCondition);
                foreach (AutomationElement e in all)
                {
                    try
                    {
                        string n = e.Current.Name;
                        if (string.IsNullOrEmpty(n) || !IsPenName(n)) continue;
                        object sp;
                        if (e.TryGetCurrentPattern(SelectionItemPattern.Pattern, out sp) && ((SelectionItemPattern)sp).Current.IsSelected) return n;
                    }
                    catch { }
                }
            }
            catch { }
            return null;
        }

        private static int IndexOfCycle(string[] cycle, string current)
        {
            for (int i = 0; i < cycle.Length; i++)
                if (current.IndexOf(cycle[i], StringComparison.Ordinal) >= 0) return i;
            return -1;
        }

        public static void CyclePen(string[] cycle)
        {
            if (cycle == null || cycle.Length == 0) return;
            try
            {
                var root = Root(); if (root == null) { Log.Write("skip: OneNote 不在前台"); return; }
                if (!TabIsDraw(root)) { SelectTab(root, "绘图"); Thread.Sleep(280); _cache.Clear(); root = Root(); }
                if (root == null) return;

                // 若当前有画笔处于选中态, 让循环从"当前笔的下一支"继续
                string cur = FindSelectedPen(root);
                int pos = string.IsNullOrEmpty(cur) ? -1 : IndexOfCycle(cycle, cur);
                if (pos >= 0) _cycleIndex = (pos + 1) % cycle.Length;

                string name = cycle[_cycleIndex % cycle.Length];
                AutomationElement t = Find(name);
                if (t == null) { _cache.Clear(); t = Find(name); }
                if (t == null) { Log.Write("notfound: " + name); return; }
                if (!DoInvoke(t)) { _cache.Clear(); t = Find(name); if (t == null || !DoInvoke(t)) { Log.Write("invoke-failed: " + name); return; } }

                if (IsPenName(name)) _lastPen = name;
                Log.Write("cycle -> " + name);
                _cycleIndex = (_cycleIndex + 1) % cycle.Length;
            }
            catch (Exception ex) { Log.Write("CyclePen 异常: " + ex.Message); }
        }

        public static void ToggleSelect()
        {
            try
            {
                var root = Root(); if (root == null) { Log.Write("skip: OneNote 不在前台"); return; }
                if (!TabIsDraw(root)) { SelectTab(root, "绘图"); Thread.Sleep(280); _cache.Clear(); root = Root(); }
                if (root == null) return;

                string curPen = FindSelectedPen(root);
                if (!string.IsNullOrEmpty(curPen)) _lastPen = curPen;

                AutomationElement sel = Find("选择");
                if (sel == null) { _cache.Clear(); sel = Find("选择"); }
                if (sel == null) { Log.Write("notfound: 选择"); return; }

                bool isOn = false;
                try { object tp; if (sel.TryGetCurrentPattern(TogglePattern.Pattern, out tp)) isOn = ((TogglePattern)tp).Current.ToggleState == ToggleState.On; } catch { }

                if (isOn)
                {
                    ActivateTool(_lastPen);
                    Log.Write("toggle: 鼠标 -> " + _lastPen);
                }
                else
                {
                    DoInvoke(sel);
                    Log.Write("toggle: 笔 -> 鼠标");
                }
            }
            catch (Exception ex) { Log.Write("ToggleSelect 异常: " + ex.Message); }
        }

        private static void ActivateTool(string name)
        {
            try
            {
                var root = Root(); if (root == null) return;
                AutomationElement t = Find(name);
                if (t == null) { _cache.Clear(); t = Find(name); }
                if (t != null && DoInvoke(t)) Log.Write("ok: " + t.Current.Name);
                else Log.Write("invoke-failed: " + name);
            }
            catch (Exception ex) { Log.Write("ActivateTool 异常: " + ex.Message); }
        }
    }
}
