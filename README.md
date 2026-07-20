# 笔记本键盘控制工具

Windows 下临时禁用/启用笔记本内置键盘（不影响外接键盘）的小工具，基于
[Interception](http://www.oblita.com/interception) 驱动实现——在驱动层拦截
指定硬件 ID 的键盘输入，比"设备管理器里禁用键盘"更彻底（不需要重启、
不影响其他键盘设备），常用于游戏时防止笔记本自带键盘误触。

## 组成

- **Interception/**：基于 Interception 驱动的键盘过滤器。
  - `KeyboardFilter.cs` / `KeyboardFilter.exe`：常驻拦截程序，启动时指定
    要拦截的硬件 ID 前缀（比如 `ACPI`，笔记本内置键盘通常是这个前缀），
    拦截期间对应键盘的所有按键都不会传给系统。
  - `identify_tool/`：辅助工具，用来列出当前所有键盘设备的硬件 ID，方便
    确认笔记本内置键盘到底是哪一个。
- **KeyboardTool.ps1** + **键盘管理工具.bat**：命令行菜单版控制脚本，
  双击 `.bat`（会自动请求管理员权限）就能列出键盘设备、启动/停止拦截。
- **GUI/**：C# WinForms 图形界面版本（`MainForm.cs`），内嵌 WebView2
  控件加载 `GUI/web/` 下的网页作为界面。

## 使用方式

**命令行版（推荐，无需额外安装）：**

双击 `键盘管理工具.bat`（会弹出 UAC 提权），按菜单提示：
1. 列出键盘设备，确认哪个是笔记本自带键盘（一般硬件 ID 以 `ACPI\` 开头）
2. 选择"拦截笔记本键盘"，之后自带键盘的按键都不会再传给系统
3. 需要恢复时选择"停止拦截"（或直接关闭 `KeyboardFilter.exe` 进程）

**GUI 版：**

直接运行 `GUI/KeyboardControlGUI.exe`（需要 `GUI/` 目录下的
`Microsoft.Web.WebView2.*.dll`、`WebView2Loader.dll` 一起在同一目录）。

## 前提条件

需要先安装 [Interception 驱动](http://www.oblita.com/interception)
（`install-interception.exe /install`，安装后需要重启一次）。本仓库只包含
用户态的过滤程序，不包含驱动本身的安装程序。

## 已知限制 / 注意事项

- 依赖 Interception 驱动在内核层拦截，安装驱动本身需要管理员权限并重启；
  部分反作弊/反外挂系统可能会将这类底层键鼠钩子驱动视为风险项，请自行
  判断使用场景。
- `KeyboardFilter.exe` 通过硬件 ID **前缀**匹配设备，多台笔记本/外接键盘
  并存时，请先用 `identify_tool` 确认清楚硬件 ID 再拦截，避免连外接键盘
  一起拦了。
