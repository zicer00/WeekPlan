# WeekPlan

WeekPlan 是一款离线周计划工具。日历按周展示每天的时间轴和当年的周次，可切换到下一周，点击空白时段添加任务，或搜索、编辑和完成已有任务。首次打开时日历为空。

![WeekPlan 启动动画](assets/WeekPlan-startup.gif)

## 快速开始

直接用浏览器打开 `index.html` 即可使用网页端，无需启动服务器。任务保存在本机浏览器中。

## 构建 Windows 桌面版

在 Windows x64 上安装 Microsoft Edge WebView2 运行时，确保系统提供 .NET Framework 4.8、PowerShell 和 curl.exe。在仓库根目录运行以下命令。

```powershell
.\build.ps1 -Test
```

首次构建需要联网下载 WebView2 SDK、Inno Setup 和简体中文语言文件。构建脚本会校验 SHA-256，并在 `.build\packages` 缓存依赖。自检使用独立的数据目录，验证初始日历、切换周次、任务编辑和重新加载。

构建完成后，双击 `dist\WeekPlan-Clean-Setup-<版本号>-x64.exe` 安装。安装包未签名。也可以在关闭 WeekPlan 后运行以下命令，直接构建并安装或更新。

```powershell
.\build.ps1 -Test -Install
```

## 数据和备份

桌面端将数据保存在 `%LOCALAPPDATA%\WeekPlanClean\Profile`。覆盖安装会保留任务。网页端与桌面端的数据相互独立，可通过“开始使用”中的导出备份和导入备份迁移任务。请在清理设备前备份。

## 开发

- `index.html` 包含日历界面、任务逻辑和本机存储。
- `desktop/WeekPlan.cs` 管理桌面窗口、WebView2 和自检。
- `desktop/LaunchPanel.cs` 绘制启动动画。
- `desktop/setup.iss` 定义安装包，版本号读取自 `desktop/version.txt`。
