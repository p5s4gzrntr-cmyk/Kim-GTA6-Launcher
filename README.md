# Kim-GTA6启动器 v1.7.2

Kim 是 Windows x64 的社区游戏启动器。准备好完整游戏目录、DirectX 12 显卡和对应驱动后，从发布页下载 EXE。首次运行时可以选择数据目录，例如 `D:\Kim-GTA6`。[下载发行版](https://github.com/p5s4gzrntr-cmyk/Kim-GTA6-Launcher/releases/latest)

## 打开游戏

1. 在 Kim 选择原始 `game_scarlett_master.exe` 或它所在的文件夹。
2. 在「运行项目」选择引擎或原项目面板。需要换人物时，在下方选择「FurrVI 中文修改器」。
3. 点击「启动游戏」。选择有原生面板的项目时，在面板里点 Play。进入可操控的剧情后，按 **F4 → 玩家 → 切换模型 → 曼迪**。用方向键移动、回车确认、退格返回。切回时选「恢复原角色」。在 Darner 游戏窗口按下 F4 时，Kim 也会将按键转交给 FurrVI。也可在 Kim 点击「打开 F4 菜单」。

| 运行项目 | 版本 | FurrVI 入口 |
| --- | --- | --- |
| Darner | v2026.12.03.02 | Kim 直接启动 |
| XSEmu | v0.5.2 | 使用原生游戏库和随包的 Darner，Kim 中选择「修改器关闭」 |
| ReVIctory | v0.3.0 | Kim 把选定的游戏副本交给原生面板 |
| Americas Launcher | v2.2.0 | 在原面板选择随包的 Kim Darner 后点击 Play |

FurrVI 的常用菜单和角色名带中文。游戏模型标识可用英文搜索。项目面板使用上游提供的界面语言。FurrVI 在原游戏文件旁创建自己的副本，该目录需要可写空间。

**Darner 的 1440p 设置。** v1.7.0 会把原版专用的 Series X 1440p 档带入 FurrVI，导致进游戏前返回退出码 1。v1.7.2 给 FurrVI 单独保存 F1 设置。遇到上述档位时，以 Series S 的标准 1920×1080 输出启动。已有兼容的 Series X 标准 4K 设置可以沿用。如果需要 Series X 原生 2560×1440，请在 Kim 选择「修改器关闭」，然后在 Darner 的 F1 里选择 Series X 和 1440p。使用 FurrVI 副本时，F1 内改回该组合后点「保存并立即重启」仍会触发 Darner 的原文件检查。

## 存档和数据目录

- Kim 可以在首次解包前更改数据目录。离线引擎、图形运行库、Kim 管理的缓存和剧情存档副本位于所选磁盘。移动到新目录后，Kim 还会查找先前用过的目录。
- Kim 按游戏存档中的时间选择最新完整剧情进度，也会查找旧版 Project Mandy 留下的每局副本。日志里会显示选中的槽位、时间和路径。XSEmu 使用自己的游戏库和存档管理。
- 首次使用内置 Darner 可直接使用随包的 DLSS 文件。着色器由运行器按本机显卡和驱动生成。新版本、新驱动或新缓存目录首次游玩时可能出现编译停顿，可以在 F1 的工具页选择「预热着色器 / Preload Shaders」。已有管线缓存时可能直接进游戏。从原项目面板自行选择其他在线引擎或更新时，仍需要网络。

## 从源码构建

在 Windows x64 准备 Python 3.9 或更新版本，以及含 C# 编译器的 .NET Framework 4.8。下载同版本官方发行附件后运行下列命令。组件包内含对应源码和许可。[组件说明](THIRD_PARTY.md)

```powershell
python tools/build.py extract Kim-GTA6-Launcher-v1.7.2.exe components.zip
python tools/build.py build components.zip Kim-GTA6-Launcher-v1.7.2-local.exe
```

构建过程校验组件、七种项目与修改器组合、原生面板配置和存档选择。重做组件包可运行 `python tools/build.py pack <组件目录> <输出ZIP>`，同步更新 `components.lock.json`。
