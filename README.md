# HideTrayIcon Plus

一款为 Windows 11 重新实现的托盘图标管理工具。采用 Windows 原生 Fluent／Mica 界面，支持逐项隐藏、永久规则、开机自启、隐身运行和全局热键唤回。

## 下载

前往 [Releases](https://github.com/QYG233/HideTrayIcon-Plus/releases/latest) 下载最新版本。

- `HideTrayIconPlus.exe`：单文件程序，直接运行。
- `HideTrayIconPlus-2.1.0.zip`：程序及可重新编译的完整源码。

## 功能

- 搜索并逐项隐藏、恢复托盘图标。
- 使用 Windows 原生 `NIS_HIDDEN` 状态保持隐藏，不删除图标，避免反复删除和重建造成明显闪烁。
- 轻量缓存检查，并在资源管理器重建托盘时立即应用规则。
- 永久保存隐藏规则，后台自动维持。
- 支持当前用户开机自启和静默后台启动。
- 支持固定到任务栏或移至溢出菜单。
- 可隐藏主窗口和工具自身托盘图标。
- 支持桌面快捷方式、第二实例和全局热键唤回。
- 跟随系统浅深色主题、强调色和 Segoe UI 字体。

## 使用

1. 运行 `HideTrayIconPlus.exe`。
2. 在“图标管理”中搜索并选择图标，然后点击“隐藏”。
3. 在“自动化与唤回”中按需开启开机自启、后台启动和自身图标隐藏。
4. 默认全局唤回热键为 **`Ctrl + Alt + Shift + H`**，可在界面中修改。

隐藏 Windows 安全中心图标只会修改通知图标的可见状态，不会关闭 Microsoft Defender。

## 系统要求

- 64 位 Windows 11。
- .NET Framework 4.8（Windows 11 通常已内置）。
- 当前版本已在 Windows 11 专业版 `10.0.26300` 上验证；其他版本请先测试。

## 从源码构建

在 Windows 上运行：

```cmd
build.cmd
```

构建脚本使用系统自带的 .NET Framework 编译器，输出：

```text
build\HideTrayIconPlus.exe
```

## 数据与隐私

设置和日志仅保存在当前用户的本地目录：

```text
%LOCALAPPDATA%\HideTrayIcon Plus
```

程序本身不收集或上传用户数据。

## 已知限制

- 某些应用会主动删除并重新创建托盘图标，因此重建后可能短暂可见；工具会立即重新应用隐藏状态。
- 如果图标已经被应用删除，且应用不响应 `TaskbarCreated` 重建通知，则可能需要重启该应用才能恢复。
- Windows 系统组件和第三方应用的行为可能随更新变化，个别应用可能需要专门适配。

## 验证

- 14 项核心集成测试覆盖设置持久化、开机启动、快捷方式、安全中心和普通应用的隐藏与恢复。
- 高频重建压力测试中，测试应用每 500 毫秒重建一次图标，测得最长重新可见时间为 47 毫秒。
- 已验证自身图标隐身、桌面快捷方式唤回、第二实例唤回和全局热键唤回。

## 致谢

本项目基于 [LCiZY/HideTrayIcon](https://github.com/LCiZY/HideTrayIcon) 的思路进行独立 C# 重写。原项目的 `ToolbarWindow32` 机制在所测试的 Windows 11 版本上已不可用，因此本版本采用新的图标定位与状态管理方式。

## 许可证

本仓库中的新版实现以 [MIT License](LICENSE) 发布。
