# Kim-GTA6启动器 v1.7.6 预览版

Kim 是 Windows x64 的社区游戏启动器。准备好完整游戏目录、DirectX 12 显卡和对应驱动后，从发布页下载 EXE。首次运行时可以选择数据目录，例如 `D:\Kim-GTA6`。[下载发行版](https://github.com/p5s4gzrntr-cmyk/Kim-GTA6-Launcher/releases/latest)

## 打开游戏

1. 在 Kim 选择原始 `game_scarlett_master.exe` 或它所在的文件夹。
2. 在「运行项目」选择引擎或原项目面板。需要换人物时，在下方选择「FurrVI 中文修改器」。
3. 点击「启动游戏」。项目如果有独立面板，在面板里点 Play。进剧情后按 **F4** 打开菜单。「玩家 → 切换模型 → 曼迪」会尝试接管角色。本次 Darner 实测最多载入 33/39 个外观部件，缺少头部，切换后仍操控露西亚。用 W/S 或上下键选择，回车确认，Esc 或退格返回。搜索框有文字时，退格先删字。游戏前台可直接操作，Kim 的「打开 F4 菜单」也可右键选择上移、下移、确认或返回。

| 运行项目 | 版本 | FurrVI 入口 |
| --- | --- | --- |
| Darner | v2026.12.03.02 | Kim 直接启动 |
| XSEmu | v0.5.2 | 使用原生游戏库和随包的 Darner，Kim 中选择「修改器关闭」 |
| ReVIctory | v0.3.0 | Kim 把选定的游戏副本交给原生面板 |
| Americas Launcher | v2.2.0 | 在原面板选择随包的 Kim Darner 后点击 Play |

FurrVI 的常用菜单和角色名带中文。游戏模型标识可用英文搜索。项目面板使用上游提供的界面语言。FurrVI 在原游戏文件旁创建自己的副本，该目录需要可写空间。

**Darner 与 1440p 显示器。** 使用 FurrVI 时，在 Kim 的「FurrVI 画面…」选择「Series X · 适配屏幕」，再点击「启动游戏」。Darner 用受支持的 Series X 标准 4K 画面，按当前桌面分辨率显示。在 2560×1440 桌面上即可全屏显示为 2K。另一选项是 Series S 标准 1080p。使用原版文件时可关闭修改器，在 F1 选择 Series X 原生 2560×1440。修改器的 F1 若直接改成原版专用 1440p 并重启，会遇到上游文件校验，再从 Kim 启动可恢复兼容设置。

## 存档和数据目录

- Kim 可以在首次解包前更改数据目录。离线引擎、图形运行库、Kim 管理的缓存和剧情存档副本位于所选磁盘。移动到新目录后，Kim 还会查找先前用过的目录。
- Kim 按游戏存档中的时间选择最新完整剧情进度，也会查找旧版 Project Mandy 留下的每局副本。日志里会显示选中的槽位、时间和路径。XSEmu 使用自己的游戏库和存档管理。
- 首次使用内置 Darner 可直接使用随包的 DLSS 文件。着色器由运行器按本机显卡和驱动生成。新版本、新驱动或新缓存目录首次游玩时可能出现编译停顿，可以在 F1 的工具页选择「预热着色器 / Preload Shaders」。已有管线缓存时可能直接进游戏。从原项目面板自行选择其他在线引擎或更新时，仍需要网络。

## 从源码构建

在 Windows x64 准备 Python 3.9 或更新版本，以及含 C# 编译器的 .NET Framework 4.8。下载同版本官方发行附件后运行下列命令。组件包内含对应源码和许可。[组件说明](THIRD_PARTY.md)

```powershell
python tools/build.py extract Kim-GTA6-Launcher-v1.7.6.exe components.zip
python tools/build.py build components.zip Kim-GTA6-Launcher-v1.7.6-local.exe
```

构建过程校验组件、七种项目与修改器组合、原生面板配置和存档选择。重做组件包可运行 `python tools/build.py pack <组件目录> <输出ZIP>`，同步更新 `components.lock.json`。

**群友首次预热。** 先存档，在 Darner 中按 F1，选 PAGE → TOOLS → PRELOAD SHADERS (RESTARTS THE GAME)，回车再确认。预热完成后游戏会自动重启，缓存留在本机供后续启动复用。
