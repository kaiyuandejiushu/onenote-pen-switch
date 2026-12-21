// OneNotePenSwitch v3 - OneNote UI Automation 桥 (画笔循环 / 笔↔鼠标切换)
// 性能: 选项卡与画笔元素在"绘图"选项卡激活时扫描一次并缓存, 之后按键只查缓存;
// 切换选项卡或元素失效时自动失效缓存并重扫。
using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Automation;

namespace OneNotePenSwitch
{
    internal static class OneNoteBridge
    {
        private const int RibbonWaitMs = 280;   // 切到"绘图"选项卡后等功能区渲染

        private static readonly string[] PenHints = { "笔:", "荧光笔", "画笔", "钢笔", "橡皮" };

        private static AutomationElement _root;
        private static IntPtr _rootHandle;

        // 缓存: 选项卡元素 / "绘图"页的画笔列表 / "选择"按钮
        private static readonly Dictionary<string, AutomationElement> _tabEls = new Dictionary<string, AutomationElement>();
        private static readonly List<AutomationElement> _penEls = new List<AutomationElement>();
        private static bool _pensLoaded;
        private static AutomationElement _selectEl;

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
            if (_root == null || _rootHandle != h) { _root = AutomationElement.FromHandle(h); _rootHandle = h; ResetCache(); }
            return _root;
        }

        private static void ResetCache() { _tabEls.Clear(); ResetPenCache(); }

        private static void ResetPenCache() { _penEls.Clear(); _pensLoaded = false; _selectEl = null; }

        // ---- 选项卡 (始终存在, 只需扫一次) ----
        private static AutomationElement FindTab(AutomationElement root, string tabName)
        {
            AutomationElement e;
            if (_tabEls.TryGetValue(tabName, out e))
            {
                try { e.Current.ControlType.ToString(); return e; } catch { _tabEls.Clear(); }   // 元素失效: 重扫
            }
            if (root == null) return null;
            try
            {
                var all = root.FindAll(TreeScope.Descendants, Condition.TrueCondition);
                foreach (AutomationElement el in all)
                {
                    try
                    {
                        if (!el.Current.ControlType.Equals(ControlType.TabItem)) continue;
                        string n = el.Current.Name;
                        if (!string.IsNullOrEmpty(n)) _tabEls[n] = el;
                    }
                    catch { }
                }
            }
            catch { }
            return _tabEls.TryGetValue(tabName, out e) ? e : null;
        }

        private static bool TabIsDraw(AutomationElement root)
        {
            var t = FindTab(root, "绘图");
            if (t == null) return true;   // 找不到就假设已在绘图选项卡
            try
            {
                object sp;
                if (t.TryGetCurrentPattern(SelectionItemPattern.Pattern, out sp))
                    return ((SelectionItemPattern)sp).Current.IsSelected;
            }
            catch { }
            return true;
        }

        private static bool SelectTab(AutomationElement root, string tabName)
        {
            var t = FindTab(root, tabName);
            if (t == null) return false;
            try
            {
                object sp;
                if (t.TryGetCurrentPattern(SelectionItemPattern.Pattern, out sp))
                {
                    var sip = (SelectionItemPattern)sp;
                    if (sip.Current.IsSelected) return true;
                    sip.Select();
                    ResetPenCache();   // 功能区内容会换一批
                    return true;
                }
            }
            catch { _tabEls.Clear(); }
            return false;
        }

        // ---- 画笔元素缓存 ----
        private static bool IsPenName(string n)
        {
            foreach (var h in PenHints) if (n.IndexOf(h, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        // 扫描"绘图"选项卡的画笔与"选择"按钮; 返回 true 表示缓存可用
        private static bool EnsurePens(AutomationElement root)
        {
            if (_pensLoaded) return true;
            if (root == null) return false;
            _penEls.Clear();
            _selectEl = null;
            try
            {
                var all = root.FindAll(TreeScope.Descendants, Condition.TrueCondition);
                foreach (AutomationElement el in all)
                {
                    try
                    {
                        string n = el.Current.Name;
                        if (string.IsNullOrEmpty(n)) continue;
                        var ct = el.Current.ControlType;
                        if (n == "选择" && ct.Equals(ControlType.Button)) { if (_selectEl == null) _selectEl = el; continue; }
                        if (!IsPenName(n)) continue;
                        if (!ct.Equals(ControlType.SplitButton) && !ct.Equals(ControlType.Button)) continue;
                        _penEls.Add(el);
                    }
                    catch { }
                }
            }
            catch { return false; }
            if (_penEls.Count == 0) return false;
            _pensLoaded = true;
            return true;
        }

        private static AutomationElement FindPenEl(string name)
        {
            AutomationElement sub = null;
            foreach (var e in _penEls)
            {
                try
                {
                    string n = e.Current.Name;
                    if (string.IsNullOrEmpty(n)) continue;
                    if (n == name) return e;   // 精确名优先
                    if (sub == null && n.IndexOf(name, StringComparison.Ordinal) >= 0) sub = e;
                }
                catch { }
            }
            return sub;
        }

        private static string FindSelectedPen()
        {
            foreach (var e in _penEls)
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
            return null;
        }

        // 确保 OneNote 在前台且绘图选项卡已打开并完成扫描。
        // 返回: 0=不在 OneNote 前台(已记录 skip), 1=就绪, 2=OneNote 前台但功能区未就绪
        private static int PrepareDraw()
        {
            var root = Root();
            if (root == null) { Log.Write("skip: OneNote 不在前台"); return 0; }
            if (!TabIsDraw(root))
            {
                SelectTab(root, "绘图");
                Thread.Sleep(RibbonWaitMs);
                root = Root();
                if (root == null) { Log.Write("skip: OneNote 不在前台"); return 0; }
            }
            if (!EnsurePens(root))
            {
                Thread.Sleep(RibbonWaitMs / 2);   // 功能区刚切过来时可能还没渲染完, 稍等再扫一次
                root = Root();
                if (root == null) return 0;
                if (!EnsurePens(root)) return 2;
            }
            return 1;
        }

        private static int IndexOfCycle(string[] cycle, string current)
        {
            for (int i = 0; i < cycle.Length; i++)
                if (current.IndexOf(cycle[i], StringComparison.Ordinal) >= 0) return i;
            return -1;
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

        public static void CyclePen(string[] cycle)
        {
            if (cycle == null || cycle.Length == 0) return;
            string name = cycle[_cycleIndex % cycle.Length];
            try
            {
                int prep = PrepareDraw();
                if (prep == 0) return;
                if (prep == 2) { Log.Write("notfound: " + name); return; }

                // 若当前有画笔处于选中态, 让循环从"当前笔的下一支"继续
                string cur = FindSelectedPen();
                int pos = string.IsNullOrEmpty(cur) ? -1 : IndexOfCycle(cycle, cur);
                if (pos >= 0) _cycleIndex = (pos + 1) % cycle.Length;

                name = cycle[_cycleIndex % cycle.Length];
                AutomationElement t = FindPenEl(name);
                if (t == null)
                {
                    ResetPenCache();
                    if (EnsurePens(Root())) t = FindPenEl(name);
                }
                if (t == null) { Log.Write("notfound: " + name); return; }
                if (!DoInvoke(t))
                {
                    ResetPenCache();
                    if (EnsurePens(Root())) { t = FindPenEl(name); if (t == null || !DoInvoke(t)) { Log.Write("invoke-failed: " + name); return; } }
                    else { Log.Write("invoke-failed: " + name); return; }
                }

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
                int prep = PrepareDraw();
                if (prep == 0) return;
                if (prep == 2) { Log.Write("notfound: 选择"); return; }

                string curPen = FindSelectedPen();
                if (!string.IsNullOrEmpty(curPen)) _lastPen = curPen;

                AutomationElement sel = _selectEl;
                if (sel == null)
                {
                    ResetPenCache();
                    if (EnsurePens(Root())) sel = _selectEl;
                }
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
                AutomationElement t = FindPenEl(name);
                if (t == null)
                {
                    ResetPenCache();
                    if (EnsurePens(root)) t = FindPenEl(name);
                }
                if (t != null && DoInvoke(t)) Log.Write("ok: " + name);
                else Log.Write("invoke-failed: " + name);
            }
            catch (Exception ex) { Log.Write("ActivateTool 异常: " + ex.Message); }
        }
    }
}
