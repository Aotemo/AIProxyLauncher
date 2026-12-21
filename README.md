<p align="center"><img src="Mark.png" width="84" alt="AI Proxy Launcher"></p>

# AI Proxy Launcher 1.3.2-preview

Windows 单文件启动器。为 ChatGPT、Antigravity 和自选的本地应用分别指定启动模式和 HTTP 代理。启动后自动退出，不修改系统代理。

[已发布版本](https://github.com/Aotemo/AIProxyLauncher/releases) · [版本记录与校验文件](https://github.com/Aotemo/AIProxyLauncher/releases/latest)

<img src="Preview.png" alt="浅色主界面" width="430"> <img src="PreviewDark.png" alt="深色主界面" width="430">

## 快速使用

1. 在 Windows 10 / 11 上打开 `AIProxyLauncher.exe`。需要 .NET Framework 4.8。程序未签名。
2. 如需代理，先启动自己的 HTTP 代理客户端。默认地址为 `127.0.0.1:10808`。启动器不包含代理服务、节点或目标应用。
3. 打开「管理应用 → 代理设置」。可以修改默认配置，也可以从下拉列表选择「＋ 新建配置」。填写名称、主机和端口，可选填检测网址。点击「测试连接」可在保存前查看耗时。
4. 点击「查找应用」，按名称、文件名或路径搜索并勾选应用。会查找运行中的窗口程序、开始菜单、桌面快捷方式及 Windows App Paths 注册项。含启动参数的快捷方式会跳过。找不到时可以先打开目标程序再点「刷新」，也可通过「选 EXE」或拖入文件添加。点击「编辑」设置名称、本地图标、启动模式和代理配置。拖动应用图标排序，点击主题按钮切换系统、浅色和深色。
5. 点击「完成」回到主界面。点击卡片启动，检查期间可取消，失败可重试。切换代理或模式前请保存工作并完全退出目标应用。
6. 右键应用卡片或点击管理页「•••」可以编辑应用、检测连接、创建桌面快捷方式或移除自定义应用。移除不会删除 EXE。快捷方式固定应用 ID、模式和配置 ID，代理地址随该配置更新。移动启动器或删除对应条目后需要重建快捷方式。

<img src="Manage.png" alt="管理应用" width="430"> <img src="ManageDark.png" alt="深色管理页" width="430">

## 启动和检测

| 模式 | 启动行为 |
| --- | --- |
| 普通启动 | 沿用原有环境和系统网络配置，可能仍然使用系统代理 |
| 代理 · 环境变量 | 为子进程设置 HTTP_PROXY、HTTPS_PROXY、ALL_PROXY 和 PROXY，在 NO_PROXY 中加入本机地址并保留原有规则 |
| 代理 · Chromium | 在环境变量基础上添加 --proxy-server 和本机绕过参数 |

ChatGPT 和 Antigravity 使用普通或 Chromium 模式，默认 Chromium。新添加的应用默认使用环境变量。启动时会检查当前会话中相同路径的主进程。已有自定义应用的环境变量无法可靠验证，普通和环境变量模式下会提示退出。Chromium 模式检查代理参数，无法证明实际流量走向。

底栏每 4 秒检测一次所选代理的 TCP 端口，显示连接耗时。点击右下角地址切换监测对象，不改变应用绑定。点击左下角状态测试当前代理。通过应用菜单测试可按应用选择检测目标。

检测网址留空时，内置应用分别检测 https://chatgpt.com/ 和 https://antigravity.google/ ，自定义应用只检测端口。填写后该配置下的应用使用指定 HTTP 或 HTTPS 网址。测试发送 GET 请求，不跟随重定向。HTTP 400 及以上会阻止此次代理启动，可更换检测网址后重试。请避免在检测网址中填写令牌等敏感信息。

## 配置和恢复

设置位于 `%LOCALAPPDATA%\AIProxyLauncher\apps.xml`。兼容旧版列表，首次保存时升级。保存时保留上一份配置 `apps.xml.bak`。启动时跳过损坏条目，整份配置无法解析时尝试备份，再回退到默认配置。异常文件会尝试另存为 `*.invalid`。本地错误记录在同目录 `launcher.log`，超过 512 KiB 后下次记录时清空。

「导出」保存 XML，包括本机应用路径、图标路径和检测网址，不打包 EXE 和图标。导入会替换现有列表和代理，请确认路径与代理均可信。建议跨电脑迁移后重新核对路径。新版本只允许一个管理窗口。

## 进程级流量管理评估

启动参数和环境变量适合能识别这些设置的客户端。子进程、独立服务、UDP 或忽略代理的组件仍可能直连。检测成功只证明启动器能访问对应端口或 URL。

1.3.1 保留单文件、无常驻服务的设计。需要强制全流量代理或断线阻断时，应由具备按进程分流和流量控制能力的网络客户端负责，并另行验证 DNS、IPv6、UDP、子进程及断线行为。工作区的 Python 离线路由原型只做规则判断，没有接管流量。

## 构建和测试

在 Windows x64 上使用 .NET Framework 4.8、WPF 和 PowerShell，在项目目录运行以下命令。测试使用临时配置、示例进程和本机模拟代理。

```powershell
.\Build.ps1
.\Test.ps1
```

下列命令只诊断，不启动客户端。检测代理时会访问配置的目标网址。

```powershell
.\AIProxyLauncher.exe --chatgpt --check | Out-Host
.\AIProxyLauncher.exe --agy --check | Out-Host
```

可用 `--preview --sample` 输出示例主界面，附加 `--manage` 输出管理页，附加 `--dark` 输出深色主题。输出到当前目录，覆盖同名 PNG。

ChatGPT 和 Antigravity 的名称及图标用于识别相应应用。本项目为独立工具，与 OpenAI、Google 无官方关联。
