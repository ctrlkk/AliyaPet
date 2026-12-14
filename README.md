# AliyaPet · 彼方的她桌宠

《彼方的她 -Aliya-》的非官方 Windows 桌宠 Mod。让 Aliya 在桌面上提醒你有新消息，跟随剧情改变动作，也可以在游戏最小化时显示她的对话。

> **AI 开发声明**：本项目由作者提出需求、提供角色参考并参与测试，主要代码由 AI 编写，默认桌宠素材由 AI 生成。桌宠在本地运行，无需连接 AI 服务。

[下载测试版](https://github.com/ctrlkk/AliyaPet/releases) · [安装与卸载](docs/INSTALL.txt) · [使用与自定义](docs/README.md) · [反馈问题](https://github.com/ctrlkk/AliyaPet/issues)

![桌宠的闲聊、来讯和右键菜单](docs/art/ui-preview.png)

## 安装

适用于 Windows x64、Steam 版 [Aliya](https://store.steampowered.com/app/2704110/) 和 .NET Framework 4.8。

1. 退出游戏和桌宠。在 Steam 库中右键游戏 → 管理 → 浏览本地文件。
2. 首次使用时，将 [BepInEx 5.4.23.6 x64](https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip) 解压到 `Aliya.exe` 旁。已安装兼容版本可跳过。
3. 从 [Releases](https://github.com/ctrlkk/AliyaPet/releases) 下载 `AliyaPet-版本号-win-x64.zip`，把里面的 `AliyaPet` 和 `BepInEx` 文件夹合并到同一目录。请下载编译包，而非 GitHub 自动生成的 Source code。
4. 从 Steam 启动游戏。右键桌宠可测试通知、切换皮肤或开启「同步游戏对话」。

也可以直接运行解压后的 `AliyaPet/AliyaPet.exe` 体验桌宠。实时状态和通知接管需要游戏加载插件。

## 互动

- **通讯**：点击气泡返回游戏。可选对话同步默认关闭，开启后只显示新增的 Aliya 台词，长句分页，连发时优先显示最新内容。依赖游戏写入存档，可能有延迟。
- **进度**：等待回复、设备警报、广播和日常事件会触发不同动作。游戏关闭后读取最近的存档状态。
- **摸头**：按住头发左右轻划。初识时她会害羞，日常相处时再摸一次，她可能会摸回来。按住身体拖动可移动桌宠。
- **自定义**：支持透明 PNG、横排精灵图和 JSON 闲聊文案。详见[皮肤与文案说明](docs/README.md)。

![拖动和摸头反应](docs/art/touch-preview.png)

## 从源码构建

需要 Windows、PowerShell 7、.NET Framework 4.8。完整构建还需本机游戏及 BepInEx 5 x64。脚本仅读取依赖，产物写入仓库的 `build/`，不会覆盖游戏安装目录。

```powershell
# 仅构建桌宠并自测，无需游戏
pwsh -File scripts/build.ps1 -DesktopOnly

# 将路径换成本机包含 Aliya.exe 的目录
pwsh -File scripts/build.ps1 -GameDir 'D:\SteamLibrary\steamapps\common\Aliya'

# 完整构建后打包，解压校验并再次运行自测
pwsh -File scripts/package.ps1 -Version 0.9.0-beta.1
```

`src/Desktop` 是 WPF 桌宠，`src/Plugins` 包含通知桥和进度插件，`assets` 存放默认皮肤与文案。`dist/` 输出 ZIP 和 SHA-256 校验文件。自测使用临时目录，不改写游戏存档。

## 许可

本项目代码采用 [MIT](LICENSE) 许可。AliyaPet 是非官方同人项目，默认皮肤为 AI 辅助创作的同人图。游戏名称、角色及原作相关权利归原权利人。游戏本体和第三方加载器不随本项目分发。
