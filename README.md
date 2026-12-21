# HideTrayIcon Plus

一款为 Windows 11 重新实现的托盘图标管理工具。单文件、无额外界面库依赖，支持逐项隐藏、永久规则、开机自启、隐身运行和全局热键唤回。

## 下载

前往 [Releases](https://github.com/QYG233/HideTrayIcon-Plus/releases/latest) 下载最新版本。

- `HideTrayIconPlus.exe`：64 位单文件程序，直接运行。
- `HideTrayIconPlus-2.2.0.zip`：程序、说明及可重新编译的完整源码。

## v2.2.0 更新

### 托盘扫描与规则

- 分离永久规则身份和实时图标身份：GUID 规则使用“规范化路径＋GUID”，旧式图标使用“规范化路径＋UID”；实时旧式图标按 `hWnd＋UID` 区分。
- 相同实时图标的多个注册表来源合并显示，不按名称或 ToolTip 模糊合并，不同 GUID 和合法多实例保持独立。
- GUID 可独立定位；需要回退到旧式窗口标识时，仅尝试进程完整路径匹配的窗口。
- 补充消息窗口枚举，覆盖没有普通可见窗口的后台托盘应用。
- 运行中但尚未定位的项目显示“待定位”并禁用隐藏，避免将未定位误当作不存在或已隐藏。
- 未运行且没有隐藏规则的历史注册项默认不占列表；隐藏规则始终保留恢复入口。

### 交互与稳定性

- 最新刷新请求生效，过期扫描结果不会写回；连续刷新会合并中间请求，不再静默丢弃最后一次刷新。
- 选择状态跨搜索、筛选、页面切换和刷新保留。
- 搜索增加 180 ms 防抖，新增全部／活动／已隐藏／待定位筛选及独立空结果、加载和错误提示。
- 隐藏、恢复、位置调整和后台规则应用串行执行，后台使用设置深拷贝快照。
- 隐藏成功但保存失败时尝试回滚；恢复时清除全部已合并的规则来源。
- `TaskbarCreated` 后重新应用规则并延迟刷新列表。
- “全部恢复”增加确认与逐项结果；保存失败不再显示成功。

### Fluent 界面

- 保留 .NET Framework 4.8、纯 C# WPF 和单 EXE，不引入额外 UI DLL。
- 借鉴 Fluent 2、WPF UI 和 ModernWPF 的颜色、间距、圆角、焦点和短促动效。
- 页面只创建一次并缓存；新增窗口级反馈区、深色下拉框、卡片式列表和“待定位”状态。
- 按钮、导航、复选框、开关、搜索框和标题栏补充键盘焦点及 UI Automation 名称。
- 开关使用 140 ms 位移动画，页面淡入 160 ms；遵循系统减少动画设置及高对比度颜色。

## 使用

1. 运行 `HideTrayIconPlus.exe`。
2. 在“图标管理”中搜索、筛选并选择图标，然后点击“隐藏所选”。
3. 在“自动化与唤回”中按需开启开机自启、后台启动和自身图标隐藏。
4. 默认全局唤回热键为 **`Ctrl + Alt + Shift + H`**，可在界面中修改。

隐藏 Windows 安全中心图标只会修改通知图标的可见状态，不会关闭 Microsoft Defender。恢复失败时，个别应用可能需要重启后才能重新创建图标。

## 系统要求

- 64 位 Windows 11。
- .NET Framework 4.8（Windows 11 通常已内置）。
- v2.2.0 已在 Windows 11 专业版 `10.0.26300` 上验证；其他版本、硬件及 DPI 组合请先测试。

## 从源码构建

在 Windows 上运行：

```cmd
build.cmd
```

构建脚本使用系统自带的 .NET Framework 编译器，输出：

```text
build\HideTrayIconPlus.exe
```

无需 NuGet、Visual Studio 或额外 DLL。生成的 `assets\HideTrayIconPlus.ico` 来自随仓库提供的 Base64 资源，不作为独立源码提交。

## 验证

```cmd
build-tests.cmd
build-isolated-tests.cmd
build-save-rollback-tests.cmd
```

- `build-tests.cmd`：13 项纯逻辑单元测试，覆盖路径规范化、GUID／旧式身份、原生标识、设置快照和刷新竞态。
- `build-isolated-tests.cmd`：10 项真实托盘集成检查，仅操作专用 GUID 的消息窗口测试图标，覆盖隐藏、恢复、规则应用和 `TaskbarCreated` 重建。测试会创建并清理自己的图标和配置，只结束自己启动的进程。
- `build-save-rollback-tests.cmd`：3 项保存失败回滚检查，仅对专用 GUID 图标和不可写的隔离配置执行，验证图标回滚、内存规则清理和错误反馈保留。
- 发布候选另经 18 项界面检查、11 项真实 EXE 隔离启动检查，以及真实系统只读扫描复核。

**不要直接运行旧版 `CoreIntegrationTests.cs`。** 它会修改真实 Run 启动项并隐藏或重启真实 Windows 安全中心图标，只适合一次性 Windows VM 中的手动测试，现已增加显式环境保护。普通验证请使用上述两个安全入口。

开发或 QA 可为真实 EXE 指定独立数据目录和实例标识：

```cmd
HideTrayIconPlus.exe --data-dir "D:\TrayPlus-QA\config" --instance-id "QA-01"
```

默认实例名称保持不变；这些参数只用于隔离测试，不应用来绕过正常的单实例使用方式。

## 数据与隐私

设置和日志默认仅保存在当前用户的本地目录：

```text
%LOCALAPPDATA%\HideTrayIcon Plus
```

程序本身不收集或上传用户数据。日志可能包含应用名称、文件路径和系统错误信息，分享前请自行检查。

## 已知限制

- 不保证识别所有未登记的系统私有图标。运行状态判断仍受进程名、访问权限及第三方实现影响；“待定位”不等于图标一定存在或一定不存在。
- 某些应用会主动删除并重新创建托盘图标，因此重建后可能短暂可见；工具会重新应用隐藏状态。
- 如果图标已经被应用删除，且应用不响应 `TaskbarCreated` 重建通知，则可能需要重启该应用才能恢复。
- 本版未完整覆盖浅色主题、高对比度、减少动画、多显示器不同 DPI 和 200% 缩放的实机组合验证。
- 设置损坏后的多代备份恢复、脱敏诊断导出和更多场景的长时间压力测试仍在后续计划中。

## 致谢

本项目基于 [LCiZY/HideTrayIcon](https://github.com/LCiZY/HideTrayIcon) 的思路进行独立 C# 重写。界面设计参考 [Fluent 2](https://fluent2.microsoft.design/)、[WPF UI](https://github.com/lepoco/wpfui) 和 [ModernWPF](https://github.com/Kinnara/ModernWpf)，未直接引入这些 UI 库。

## 许可证

本仓库中的新版实现以 [MIT License](LICENSE) 发布。
