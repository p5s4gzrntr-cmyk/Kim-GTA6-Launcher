# Kim-GTA6启动器

Windows x64 的社区启动器。一个 EXE 提供 VIctory-NVIDIA 28.03、30.03 和 VIctory-AMD 11.30.8，按显卡推荐，自动查找游戏与剧情存档。

## 下载和启动

1. 在发布页下载 `Kim-GTA6-Launcher.exe`。[最新发布](https://github.com/p5s4gzrntr-cmyk/Kim-GTA6-Launcher/releases/latest)
2. 在 Windows 11 x64 上运行启动器。需要支持所选运行项目的 DirectX 12 显卡、对应显卡驱动，以及自己准备的完整游戏目录。首次运行会将组件解压到 `%LOCALAPPDATA%\PortPilot\versions`。玩家无需安装 Rust、Python、Visual Studio 或 Windows SDK。
3. 启动器会查找连接到电脑的磁盘。找不到时，点击「选文件夹」，或用「选 EXE」指定 `game_scarlett_master.exe`。游戏资源须保留原有目录结构。
4. 选择「自动推荐」或手选运行项目、修改器，点击「启动游戏」。第一次运行可能需要预热着色器。启动失败时可在主界面点击「查看启动日志」。

## 运行项目和修改器

| 运行项目 | 关闭修改器 | 本机 ScriptHook VI · F4 | 中文 VIper · F4 | Buns Menu 0.4.8.5 · F8 |
| --- | --- | --- | --- | --- |
| VIctory-NVIDIA 2026.11.28.03（GeForce 默认） | ✓ | ✓ | ✓ | ✓ |
| VIctory-NVIDIA 2026.11.30.03 | ✓ | ✓ | ✓ | — |
| VIctory-AMD 2026.11.30.8（Radeon RX 6000 / 7000 / 9000 系列推荐） | ✓ | — | — | — |

AMD 原版使用随包的 FidelityFX，初次启动会先翻译着色器再预热已记录的管线。按 F3 查看帧率。Kim 沿用该发行版的自动设置，默认 Series S、30 FPS 上限、帧生成为关。选用 AMD 时，启动器把已有的剧情进度读入 AMD 独立的存档目录，缓存和日志位于 `%LOCALAPPDATA%\PortPilot\profiles\VIctory-AMD`。[AMD 作者发行页](https://github.com/eikkapine/victory-amd/releases/tag/v2026.11.30.8)

两个 NVIDIA 版本共用剧情存档和缓存，分别记住修改器选择。关闭修改器会运行对应上游发布的原版 EXE。F1 打开 NVIDIA 画质设置。[上游版本清单](nvidia-upstream.json)

## 修改器、画质与存档

- **中文 VIper** 支持 F4 菜单。选择后会在游戏目录旁生成 `.kim-zh.viper` 副本，这个目录需要写入权限。载具菜单使用扩充过的中文字库。切换曼迪时会检查身体与服装资源；如果当前场景缺少所需部件，菜单会提示并保留当前角色。
- **ScriptHook VI** 从本机导入。第一次选择时，请指定包含 `shvi_core.dll` 和 `plugins\trainer.asi` 的 `shvi` 文件夹；角色等功能使用该菜单附带的游戏接口表。选择本地中文版本后按 F4 打开。
- **Buns Menu** 在 28.03 的 NVIDIA 运行器内启动。进入剧情，在 **F8 → Wardrobe → Character** 用左右键选择人物，再点 **Become selected character** 尝试接管。选择生成人物只会把 NPC 放到场景中。手柄用 **LB + RB** 开菜单，方向键选择，**A** 确认。**Become nearest ped** 可以尝试切换到身边的 NPC。部分模型需要附近有已经载入的同模型人物。本次用 28.03 的剧情存档副本实测，F8 可以打开和收起。选择 Vicki 后，游戏仍由露西亚接受控制。[作者的版本说明](https://github.com/FaZeBuns/Leonida-Buns-Menu/tree/v0.4.8.5)
- **DLSS 和帧生成** 由运行项目和硬件决定。VIctory-NVIDIA 的 F1 菜单可调整画质及帧生成。全新机器要使用 DLSS，可在首次解包后的 `VIctory-NVIDIA` 目录运行 `Get-NVIDIA-DLSS.cmd`，由上游脚本从 NVIDIA 下载 Streamline。部分设置在重启游戏后生效。
- **自动读取存档** 会查找支持的格式，在完整的剧情存档中按游戏记录的保存时间选出最新一份。跨项目时若需要转换，启动器使用独立副本。当前运行项目和选中的槽位会记录在启动日志里。

## 从源码构建

仓库中的 C# 源码生成启动器。EXE 内含运行器、修改器、对应源码和许可证。下列命令从 EXE 读取并校验内嵌 ZIP；提取步骤只读取文件，可在 Windows、Linux 或 macOS 上运行。

```powershell
python tools/build.py extract Kim-GTA6-Launcher.exe components.zip
python tools/build.py build components.zip dist/Kim-GTA6-Launcher.exe
```

重新构建需要 Windows x64、Python 3.8 或更新版本，以及含 C# 编译器的 .NET Framework 4.8。构建脚本会自动做解包、运行器入口、着色器编译与存档测试。修改运行项目或 VIper 的方法见第三方组件说明。[组件和构建说明](THIRD_PARTY.md)
