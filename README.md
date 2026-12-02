# Kim-GTA6启动器

Windows x64 的社区启动器。一个 EXE 提供八个运行选项，包含 VIctory-NVIDIA 的两个版本、Foxhound、Hydra、Broadside-RT、jaxe、RAZDA4A ENGINE 和 DexNom，按显卡推荐，自动查找游戏与剧情存档。

## 下载和启动

1. 在发布页下载 `Kim-GTA6-Launcher.exe`。[最新发布](https://github.com/p5s4gzrntr-cmyk/Kim-GTA6-Launcher/releases/latest)
2. 在 Windows 11 x64 上运行启动器。需要支持所选运行项目的 DirectX 12 显卡、对应显卡驱动，以及自己准备的完整游戏目录。首次运行会将组件解压到 `%LOCALAPPDATA%\PortPilot\versions`。玩家无需安装 Rust、Python、Visual Studio 或 Windows SDK。
3. 启动器会查找连接到电脑的磁盘。找不到时，点击「选文件夹」，或用「选 EXE」指定 `game_scarlett_master.exe`。游戏资源须保留原有目录结构。
4. 选择「自动推荐」或手选运行项目、修改器，点击「启动游戏」。第一次运行可能需要预热着色器。启动失败时可在主界面点击「查看启动日志」。

## 运行项目和修改器

| 运行项目 | 游戏预设 | F4 修改器 |
| --- | --- | --- |
| N 卡 · VIctory-NVIDIA 2026.11.30.03 | GeForce 默认，F1 调画质 | 中文 VIper、ScriptHook VI 或关闭 |
| N 卡 · VIctory-NVIDIA 2026.11.28.03 | 手动选择，F1 调画质 | 中文 VIper、ScriptHook VI 或关闭 |
| Foxhound v0.8.2 | 原版启动前设置，可沿用本地安装 | 中文 VIper 或关闭 |
| N / A 卡 · VIctory-Hydra 16.1 | F1 调画质，4 GB 及以下显存使用轻量预设 | 中文 VIper 或关闭 |
| N 卡 · Broadside-RT test 14 | 启动前按 Enter 沿用设置，C 调设置，P 先预编译再启动 | 中文 VIper 或关闭 |
| AMD · DexNom RayTime 4ad86927 | AMD 默认，Series X，关闭光线追踪 | 中文 VIper 或关闭 |
| AMD · RAZDA4A ENGINE Wave 14 Stable | Series S，原生渲染，8 GB 显存使用低显存预设 | 中文 VIper 或关闭 |
| AMD · jaxe 2026.12.01.1 | 原项目设置面板，可选本地安装 | 中文 VIper 或关闭 |

两个 NVIDIA 版本共用原来的存档与缓存，分别记住修改器选择。三个 AMD 项目分别使用自己的存档工作目录、缓存和日志。跨项目启动时，Kim 根据完整存档和游戏内的保存时间选择进度，必要时复制到目标项目。在 AMD 项目中选择中文 VIper 后，所选发行包的原版运行器会打开游戏目录中的 VIper 副本，进游戏按 F4 打开菜单。ScriptHook VI 目前仅在两个 NVIDIA 版本中提供。jaxe 的预热由项目面板中的 **Compile shaders first** 控制。[AMD 作者发行页](https://github.com/eikkapine/jaxe/releases/tag/v2026.12.01.1)

### 使用 Foxhound

在「运行项目」选 **Foxhound v0.8.2**，在修改器栏选 **中文 VIper** 或 **修改器关闭**。点 **打开项目设置**，再在 Foxhound 面板里点 **Play**。使用 VIper 时先选原始游戏 EXE，Kim 会准备中文菜单副本并把路径交给面板。切回「修改器关闭」后打开的是原始游戏。Kim 只传入选择的游戏文件，画质、帧生成和着色器准备都在原版面板中设置。

已有 Foxhound 的玩家可点 **本地项目…**，选同时含有 `Foxhound.exe` 和 `victory.exe` 的目录。内置版和本地版都读取 Foxhound 自己的存档配置、缓存路径以及 `%LOCALAPPDATA%\foxhound\launcher.ini`。Foxhound 的 DLSS 需要在面板里选择 NVIDIA Streamline SDK 所在目录。[Foxhound 发行说明](https://github.com/readmet3xt-lab/foxhound/releases/tag/v0.8.2)

### 使用已部署的 jaxe 或 VIctory-AMD

选 **AMD · jaxe**，点 **本地项目…**，选择含有 `jaxe.exe` 和 `jaxe.ps1` 的目录。旧部署可选含有 `victory.exe` 和 `VIctory.ps1` 的目录。点击 **打开项目设置** 后，在项目面板中调整画质、键鼠和预热选项。本地部署沿用自己的配置、存档和缓存。

在面板里设好画质、分辨率、主机型号和帧生成，再点 **PLAY**。已有可用缓存时，将 **Compile shaders first** 设为 **Off** 可以跳过启动前预热。新遇到的着色器或更换驱动后的缓存仍可能需要编译。需要手动预热时可点 **Warm Shaders**。

内置 jaxe 继续使用 Kim 原来的 AMD 存档目录。jaxe 首次打开会读取旧 `victory.ini`。中文 VIper 支持内置版本及已核验的本地 jaxe 12.01.1、VIctory-AMD 30.8 面板。其他本地版本可选「修改器关闭」使用原项目设置。

## 修改器、画质与存档

- **中文 VIper** 支持 F4 菜单。选择后会在游戏目录旁生成 `.kim-zh.viper` 副本，这个目录需要写入权限。载具菜单使用扩充过的中文字库。切换曼迪时会检查身体与服装资源；如果当前场景缺少所需部件，菜单会提示并保留当前角色。
- **ScriptHook VI** 从本机导入。第一次选择时，请指定包含 `shvi_core.dll` 和 `plugins\trainer.asi` 的 `shvi` 文件夹；角色等功能使用该菜单附带的游戏接口表。选择本地中文版本后按 F4 打开。
- **DLSS 和帧生成** 由运行项目和硬件决定。VIctory-NVIDIA 的 F1 菜单可调整画质及帧生成。全新机器要使用 DLSS，可在首次解包后的 `VIctory-NVIDIA` 目录运行 `Get-NVIDIA-DLSS.cmd`，由上游脚本从 NVIDIA 下载 Streamline。部分设置在重启游戏后生效。
- **自动读取存档** 会查找支持的格式，在完整的剧情存档中按游戏记录的保存时间选出最新一份。跨项目时若需要转换，启动器使用独立副本。当前运行项目和选中的槽位会记录在启动日志里。

## Project Mandy 曼迪换装

点击主界面「运行项目」右侧的「曼迪换装…」。这是保留露西亚剧情身份、将脸、头发和身体换成曼迪外观的实验功能。选择已配置的专用环境后，从此入口单独启动。进入剧情按 F4 → Character（角色）→ Use Mandy（使用曼迪外观）。它使用自己已验证的存档副本。

- 原版配置位置为 `D:\XValkyrie-cache\ProjectMandy\profiles\victory.json`。使用该位置时可以直接使用 EXE 内嵌的官方源码。使用其他位置时，选择本机已按对应目录配置的 Project Mandy 安装目录以及它的运行配置。
- 运行需要 Windows x64、Python 3.10 或以上、经过验证的 VIctory 与 ScriptHook、ProjectMandyHost.dll、project_mandy.asi、游戏构建 1794606036 的接口表、验证过的存档副本和校验记录。Kim 会检查配置引用的文件，上游程序在启动时核验指纹。普通游戏启动不需要 Python。
- 只有源码时，可以在窗口中导出官方开发者预览 ZIP，并查看其中的 docs/GETTING_STARTED.md。作者公布的是专用主机的公寓和室外结果；本包的 28.03、30.03 和三个 AMD 项目尚无此换装的实机验证。[作者兼容性记录](https://github.com/d8ahazard/ProjectMandy/blob/main/docs/compatibility.txt)

## 从源码构建

仓库中的 C# 源码生成启动器。EXE 内含运行器、修改器、对应源码和许可证。下列命令从 EXE 读取并校验内嵌 ZIP；提取步骤只读取文件，可在 Windows、Linux 或 macOS 上运行。

```powershell
python tools/build.py extract Kim-GTA6-Launcher.exe components.zip
python tools/build.py build components.zip dist/Kim-GTA6-Launcher.exe
```

重新构建需要 Windows x64、Python 3.8 或更新版本，以及含 C# 编译器的 .NET Framework 4.8。构建脚本会自动做解包、运行器入口、着色器编译与存档测试。修改运行项目或 VIper 的方法见第三方组件说明。[组件和构建说明](THIRD_PARTY.md)
