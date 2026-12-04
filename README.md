# Clash Float

Windows 桌面悬浮按钮，用于分别切换 Clash Verge Rev 的系统代理与 TUN 虚拟网卡，也可一键全关或全开。按钮支持拖动、登录后自动启动；左键展开，右键打开菜单。

## 在另一台电脑安装

1. 先安装并运行 **Clash Verge Rev** 一次，确认该电脑已有自己的配置。安装包**不包含**订阅、节点、令牌或其他电脑的 Clash 配置。
2. 运行 `ClashFloat-Setup.exe`。安装程序会自动查找 `clash-verge.exe`；找不到时可手动选择。
3. 确认安装位置。若需要添加快捷键，按提示先从系统托盘退出 Clash Verge Rev，再继续。安装程序会备份 `verge.yaml`，设置 `Ctrl+Alt+F10` 为系统代理开关、`Ctrl+Alt+F11` 为 TUN 开关，然后启动 Clash 和悬浮工具。

悬浮工具默认安装到当前用户的 `%LOCALAPPDATA%\Programs\Clash Float`，不需要管理员权限。登录自启写入当前用户的 `Run` 注册表项，可在悬浮按钮的右键菜单中关闭。公司电脑若限制运行自编译程序或限制 TUN，仍需遵守该电脑的管理策略。

本工具控制的是当前电脑上的 Clash Verge Rev 开关，**不会导入配置，也不会自动切换订阅、节点或公司 VPN**。如果另一台电脑也使用 Clash Verge Rev，可独立安装本工具。

## 从源码构建

在 Windows PowerShell 中运行：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

需要 Windows 的 64 位 .NET Framework 编译器（`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`）和 WPF/WinForms 引用程序集。生成文件位于 `dist`：

- `ClashFloat-Setup.exe`：可复制到另一台电脑运行的单文件安装程序，内部包含悬浮工具。
- `ClashFloat.exe`：悬浮工具本体；单独复制它不会配置 Clash 快捷键或开机启动。

`Setup.cs` 中的 `UpdateHotkeys` 只调整两项专用快捷键和 `enable_global_hotkey`，保留其他配置项，并在改动前生成带时间戳的备份。若 `Ctrl+Alt+F10/F11` 已被其他 Clash 操作占用，安装会停止并提示处理冲突。

仓库中的 `dist/ClashFloat-Setup.exe` 可以直接复制到另一台电脑运行；`dist/ClashFloat.exe` 是单独的悬浮工具程序。两个文件体积很小，随源码一起纳入 Git，方便直接从 GitHub 下载。

## 项目文件

- `src/ClashFloat.cs`：悬浮窗、状态读取和 Clash 控制逻辑。
- `src/Setup.cs`：单文件安装程序及快捷键配置逻辑。
- `build.ps1`：构建与安装逻辑自检。

## 常见问题

- **按钮显示快捷键未配置**：确认 Clash Verge Rev 已重启，且其设置里启用了全局快捷键。
- **Clash 未运行时按钮找不到它**：重新运行安装程序并手动选择 `clash-verge.exe`。
- **TUN 无法切换**：先在 Clash Verge Rev 内确认 TUN 服务可正常启用；此工具使用 Clash 的全局快捷键，不直接安装或管理 TUN 服务。
- **移除工具**：在右键菜单关闭开机启动并退出，删除 `%LOCALAPPDATA%\Programs\Clash Float` 和 `%LOCALAPPDATA%\ClashFloat`。Clash 的快捷键仍会保留；需要时可用 `verge.yaml.clashfloat-*.bak` 备份恢复。
