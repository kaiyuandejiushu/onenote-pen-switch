# OneNotePenSwitch · 数位板快捷键 → OneNote 画笔/工具

> 用一个常驻托盘的小程序，把数位板（高漫 M5 等）的实体快捷键变成 OneNote 的"切笔/切橡皮/切工具"快捷键，
> 同时给全系统一套复制粘贴、放大缩小、截屏、语音输入、删除等常用按键。
> Windows 11 · .NET Framework 4.x 自带运行时 · 单个 exe，无需安装 AutoHotkey。

---

## 为什么需要这个工具

新版 OneNote（桌面版 16.0.20625 及以后的"新式笔"）**不能把某一支笔单独加入快速访问工具栏**，
也就没有官方的"Alt+数字"快捷键可以切笔。实测在绘图选项卡里右键笔，只有
`修改工具 / 向左移 / 向右移 / 添加另一支笔 / 删除笔 / 将库添加到快速访问工具栏`——
最后一个只能把整个笔库加进去，还是得按 `Alt+数字 → 方向键 → 回车` 才能选中某支笔，写笔记时根本没法用。

本项目的做法：**绕开快捷键体系，直接用 UI Automation 调用 OneNote 画笔按钮的 Invoke/Toggle**，
按键 → 立即切到目标笔，一键一工具，与窗口位置、缩放、界面语言无关（按中文控件名匹配）。

## 功能特性

- **一键切工具**：橡皮、黑笔、红笔、荧光笔、银河笔、文本笔（手写转文字）、笔↔鼠标切换、撤销
- **两套映射**：`[keys]` 全局映射 + `[onenote]` OneNote 前台时覆盖，同一颗键两种用途
- **短按 / 长按**：短按一个功能，长按 0.4 秒另一个功能，8 个键 = 16 个功能
- **截屏 / 取消**：按一下打开 `Win+Shift+S`，再按同一个键就是取消（自动识别截图界面已打开）
- **锁定 Ctrl**：长按锁住 Ctrl 不放，此后笔上两个滚轮键 = 缩放；再长按 / 切程序 / 10 秒自动解锁
- **托盘管理**：暂停响应、内置配置编辑器（保存并重新加载，不用重启 OneNote）、开机自启、日志
- **零依赖**：`csc.exe` + 系统自带 .NET Framework 4.x 编译，产出单个 `OneNotePenSwitch.exe`

## 按键对照（默认）

| 键 | 全局（其它软件）短按 / 长按 0.4s | OneNote 内 短按 / 长按 |
|---|---|---|
| 键1 F13 | 截屏 / 取消截屏 | 橡皮擦 / 删除 |
| 键2 F14 | 复制 / 剪切 | 黑笔 / 复制 |
| 键3 F15 | 粘贴 / 全选 | 红笔 / 粘贴 |
| 键4 F16 | 放大 `Ctrl+=` / 恢复 100% | 文本笔（手写转文字）/ 放大 |
| 键5 F17 | 缩小 `Ctrl+-` | 笔 ↔ 鼠标 / 缩小 |
| 键6 F18 | 语音输入 `Win+H` | 截屏 / 语音输入 |
| 键7 F19 | 删除 / 退格 | 荧光笔 / 银河笔 |
| 键8 F20 | 撤销 / 重做 | 撤销 / 锁定 Ctrl |

> 按键位置按"高漫 M5 驱动里从上到下 8 个圆点"编号，实际功能全部写在 `config/pens.ini` 里，随便改。

## 截图

| 高漫驱动里把板键设为 F13~F20 | 内置配置编辑器 |
|---|---|
| ![驱动按键映射](docs/images/driver-key-panel.png) | ![配置编辑器](docs/images/config-editor.png) |

| OneNote 绘图选项卡（程序直接点这些按钮） |
|---|
| ![OneNote 工具栏](docs/images/onenote-ribbon.png) |

## 安装使用

### 1. 准备

- Windows 10/11
- OneNote 桌面版（`ONENOTE.EXE`，非应用商店版）
- 数位板驱动，且驱动能把按键映射成**键盘按键**（高漫、Wacom、XP-Pen、Huion 等基本都是）

### 2. 下载

到 [Releases](releases) 下载最新的 `OneNotePenSwitch.exe` 和 `pens.ini`，
放到一个固定目录，例如 `%LOCALAPPDATA%\OneNotePenSwitch\`，双击运行（托盘出现图标即成功）。

> 也可以直接 `git clone` 后自己编译，见下方"从源码构建"。

### 3. 在驱动里把板键映射成 F13~F20

以高漫 M5 + GaomonTablet 16.0.0.218 为例：

1. 打开驱动 → `快捷键` 选项卡 → 点左边的圆点（从上到下 = 键1~键8）
2. 右侧选 `键盘按键`，在"输入按键"框里按一次对应的 F 键
   （F13~F20 在普通键盘上按不出来，可用本项目 `tools/Set-GaomonKeys.ps1` 自动写入，见下）
3. 关掉面板即自动保存
4. 驱动窗口请**最小化**，不要点右上角 ✕（关掉驱动 = 板键失效）

其它品牌驱动同理：把按键动作设为"键盘按键 → F13…F20"即可。
F13~F20 只在系统里存在、普通键盘没有，所以不会和其它软件冲突。

### 4. 打开配置（可选）

托盘图标右键 → `编辑配置文件`，改完点 `保存并重新加载`，立刻生效，无需重启 OneNote。

> 更详细的图文说明（对照表、改键、排查、还原）见 [docs/使用说明.md](docs/使用说明.md)。

## 配置 `pens.ini`

```ini
[keys]                ; 其它所有软件里生效
F13=screenshot        ; 短按
F13.hold=hotkey:esc   ; 长按 0.4 秒

[onenote]             ; OneNote 在前台时生效，覆盖 [keys] 的同名键
F14=tool:笔: 黑色
F17=toggle:select
```

支持的动作：

| 动作 | 说明 |
|---|---|
| `hotkey:ctrl+c` | 发送组合键，`ctrl alt shift win` + 单键（`a-z 0-9 f1-f24 esc tab space enter backspace delete up down left right equal minus comma period` 等） |
| `tool:笔: 红色` | 在 OneNote `绘图` 选项卡里点这个按钮，写名字的一部分即可；找不到会自动切到绘图选项卡再找 |
| `toggle:select` | 笔 ↔ 鼠标（选择）切换，再按一次回到上一支笔 |
| `screenshot` | 截屏；截图界面已打开时再按 = 取消 |
| `latch:ctrl` | 锁定/解锁 Ctrl（配合笔上滚轮键做缩放） |
| `none` | 什么也不做 |

## 从源码构建

```powershell
# 输出 dist\OneNotePenSwitch.exe
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

要求 .NET Framework 4.x（Windows 自带），脚本会自动寻找 `csc.exe` 与 GAC 里的
`UIAutomationClient / UIAutomationTypes / WindowsBase` 引用。

## 工作原理

1. 驱动把板键变成 F13~F20 的键盘事件；
2. 程序用 `WH_KEYBOARD_LL` 低级键盘钩子拦截这些键（普通按键完全不受影响），区分短按/长按；
3. 先看前台窗口进程是不是 OneNote（`ONENOTE` / `onenotem`），选 `[onenote]` 或 `[keys]` 映射；
4. 动作执行：`hotkey` 用 `keybd_event` 注入（带正确扫描码，避免新版应用不认）；
   `tool` 用 UI Automation 递归找控件，依次尝试 `Invoke → SelectionItem → Toggle → ExpandCollapse`。

为什么不用 `RegisterHotKey`：实测它对注入的 F13~F20 完全不响应，低级钩子可靠得多。
为什么不用 AutoHotkey：单文件 exe、无额外依赖、配置是纯文本，卸载干净。

## 兼容性 / 已验证环境

- Windows 11 26200 + OneNote 桌面版 **16.0.20625.20174**（x64，ClickToRun `OneNoteFreeRetail`）
- 高漫 M5 + GaomonTablet **16.0.0.218**（固件 T238_260812）

注意事项：

- OneNote 的"绘图"选项卡控件名随界面语言变化，程序按**中文**控件名匹配（`笔: 红色` 等）；
  英文版 OneNote 需要把 `pens.ini` 里的 `tool:` 值改成英文名。
- 整页视图（全屏绘图）下工具栏不可见时，`tool:` 动作可能找不到控件（会自动切回普通视图再试）。
- 高漫 M5 的**笔上两个按键由固件固定为滚轮上/下**，驱动里没有映射界面，改不了；
  滚动就交给它，缩放用"长按键8 锁定 Ctrl"或直接用键4/键5。

## 卸载

1. 托盘右键 → `退出`（并取消勾选 `开机自动启动`）
2. 删除程序目录
3. 驱动里把板键改回原来的功能

## 免责声明

本项目为个人自用工具，与 Microsoft、Wacom、Gaomon、XP-Pen、Huion 等公司**无任何关联**，
未使用其任何私有接口，仅调用 Windows 公开的 UI Automation 与键盘钩子 API。
OneNote 版本升级可能导致控件名变化，届时改 `pens.ini` 即可。

## License

[MIT](LICENSE)
