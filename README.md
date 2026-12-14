<p align="center"><img src="Mark.png" width="84" alt="AI Proxy Launcher"></p>

# AI Proxy Launcher

Windows 单文件启动器。为 ChatGPT、Antigravity 和自己添加的桌面应用分别选择代理模式，每次只启动所选的应用。

**[下载最新版 AIProxyLauncher.exe](https://github.com/Aotemo/AIProxyLauncher/releases/latest/download/AIProxyLauncher.exe)** · [版本记录与校验文件](https://github.com/Aotemo/AIProxyLauncher/releases)

<img src="Preview.png" alt="应用选择窗口" width="520">

## 使用

1. 在 Windows 10 / 11 上下载并打开 `AIProxyLauncher.exe`。需要 .NET Framework 4.8，程序未签名。
2. 如需代理，请先启动自己的 HTTP 代理客户端，确保它监听 `127.0.0.1:10808`。启动器不包含代理服务、节点或目标应用。
3. 在「管理应用」中设置启动模式，或选择「添加应用」导入可信的本地 EXE。移除应用只会移除列表项。
4. 点击「完成」，选择要打开的应用。更换代理模式前请保存工作并完全退出目标应用，避免复用已有进程。

<img src="Manage.png" alt="管理应用与切换模式" width="480">

| 模式 | 启动行为 |
| --- | --- |
| 普通启动 | 沿用原有环境和系统网络配置，可能仍然使用系统代理 |
| 代理 · 环境变量 | 为子进程设置 HTTP_PROXY、HTTPS_PROXY、ALL_PROXY 和 PROXY，在 NO_PROXY 中追加本机地址 |
| 代理 · Chromium | 在环境变量基础上添加 --proxy-server 和本机绕过参数 |

ChatGPT 和 Antigravity 默认使用 Chromium 模式。新添加的应用默认使用环境变量。内置应用会在新启动前通过代理检测相应官网，自定义应用只检测本地端口。部分客户端或其后台组件可能忽略代理设置。端口可用不代表所有流量都经过代理。

设置保存在当前用户的 `%LOCALAPPDATA%\AIProxyLauncher\apps.xml`。启动器不改系统代理，不拦截通过其他快捷方式打开的程序。应用启动后，启动器退出。

## 从源码构建

在 Windows x64 上使用 .NET Framework 4.8、WPF 和 PowerShell。在项目目录中运行以下命令。仓库已包含编译所需的图标和界面资源。

```powershell
.\Build.ps1
.\Test.ps1
```

下列命令单独诊断内置应用，不启动客户端。在 PowerShell 中用管道读取输出。

```powershell
.\AIProxyLauncher.exe --chatgpt --check | Out-Host
.\AIProxyLauncher.exe --agy --check | Out-Host
```

ChatGPT 和 Antigravity 的名称及图标用于识别相应应用。本项目为独立工具，与 OpenAI、Google 无官方关联。
