# Kim-GTA6启动器

Windows x64 的社区启动器。下载一个 EXE，即可根据显卡和显存获得运行项目推荐，手动切换项目，或带中文修改器启动已有的游戏。每个项目分别记住修改器选项。

## 下载和启动

1. 在发布页下载 `Kim-GTA6-Launcher.exe`。[最新发布](https://github.com/p5s4gzrntr-cmyk/Kim-GTA6-Launcher/releases/latest)
2. 在 Windows 11 x64 上运行启动器。需要支持所选运行项目的 DirectX 12 显卡、对应显卡驱动，以及自己准备的完整游戏目录。首次运行会将组件解压到 `%LOCALAPPDATA%\PortPilot\versions`。玩家无需安装 Rust、Python、Visual Studio 或 Windows SDK。
3. 启动器会查找连接到电脑的磁盘。找不到时，点击「选文件夹」，或用「选 EXE」指定 `game_scarlett_master.exe`。游戏资源须保留原有目录结构。
4. 保留「自动推荐」或手选运行项目，再选择修改器并点击「启动游戏」。首次进入某些项目需要预热着色器。启动失败时可在主界面点击「查看启动日志」。

## 运行项目

| 项目 | 选择依据 |
| --- | --- |
| VIctory-NVIDIA | 启动器对 GeForce RTX 的首选，可在游戏内使用 F1 图形菜单 |
| Belobug | 对 Radeon RX 7900 XTX 和 RX 9070 XT 优先推荐此分支 |
| DexNom | 对其余显存达到 20 GiB 的 Radeon 优先推荐此分支 |
| Uilian | 其余约 7 至 16.5 GiB 显存的机器可从此分支开始 |
| VIctory | 通用默认选项 |
| Kelvaroq、hyphennn、XCL、El1xr、cool_fox | 可手动选择。XCL 的实玩与修改器兼容性仍属实验性 |

推荐依据是硬件匹配。帧率、画面和功能也受场景、驱动和缓存影响。本版内置的 NVIDIA 运行器对应上游 `v2026.11.29.01`。[上游版本清单](nvidia-upstream.json)

## 修改器、画质与存档

- **中文 VIper** 支持 F4 菜单。选择后会在游戏目录旁生成 `.kim-zh.viper` 副本，这个目录需要写入权限。载具菜单使用扩充过的中文字库。切换曼迪时会检查身体与服装资源；如果当前场景缺少所需部件，菜单会提示并保留当前角色。
- **ScriptHook VI** 支持从本机导入兼容版本。第一次启动时选择含 `shvi_core.dll` 和 `plugins\trainer.asi` 的 `shvi` 文件夹。角色等功能还依赖所选修改器自带的、与游戏版本匹配的接口表。本机已有中文版本时可以沿用。
- **El1xr** 提供分支内置的 F8 中文菜单。所有项目都可以选择关闭修改器后启动。
- **DLSS 和帧生成** 由运行项目和硬件决定。VIctory-NVIDIA 的 F1 菜单可调整画质及帧生成。全新机器要使用 DLSS，可在首次解包后的 `VIctory-NVIDIA` 目录运行 `Get-NVIDIA-DLSS.cmd`，由上游脚本从 NVIDIA 下载 Streamline。部分设置在重启游戏后生效。hyphennn 搭配 VIper 时使用关闭 DLSS 和帧生成的兼容设置。
- **自动读取存档** 会查找支持的格式，在完整的剧情存档中按游戏记录的保存时间选出最新一份。跨项目时若需要转换，启动器使用独立副本。当前运行项目和选中的槽位会记录在启动日志里。

发布前在 Windows 11 x64 验证了十个运行器的命令行入口、29 种项目与菜单组合的启动参数、随包着色器编译器和存档回归用例。中文载具菜单与 NVIDIA 帧生成在 RTX 5070 Ti 上做过实机验证。其他显卡、分支和全新系统的完整剧情仍需实测。

## 从源码构建

仓库中的 C# 源码生成启动器。相应版本 EXE 中带有十个运行项目、VIper 的对应源码、许可证和已编译组件。下列命令从 EXE 读取并校验内嵌 ZIP；提取步骤只读取文件，可在 Windows、Linux 或 macOS 上运行。

```powershell
python tools/build.py extract Kim-GTA6-Launcher.exe components.zip
python tools/build.py build components.zip dist/Kim-GTA6-Launcher.exe
```

重新构建需要 Windows x64、Python 3.8 或更新版本，以及含 C# 编译器的 .NET Framework 4.8。构建脚本会自动做解包、运行器入口、着色器编译与存档测试。修改运行项目或 VIper 的方法见第三方组件说明。[组件和构建说明](THIRD_PARTY.md)
