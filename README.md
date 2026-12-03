# Kim-GTA6启动器

Windows x64 的社区启动器。v1.6.1 包含三个运行项目，可按显卡推荐项目，自动查找游戏文件与剧情存档。

## 下载和启动

1. 下载 `Kim-GTA6-Launcher-v1.6.1.exe`，双击打开。[v1.6.1 发布页](https://github.com/p5s4gzrntr-cmyk/Kim-GTA6-Launcher/releases/tag/v1.6.1)
2. 在 Windows 11 x64 上运行启动器。需要支持所选运行项目的 DirectX 12 显卡、对应显卡驱动，以及自己准备的完整游戏目录。首次运行会将组件解压到 `%LOCALAPPDATA%\PortPilot\versions`。玩家无需安装 Rust、Python、Visual Studio 或 Windows SDK。
3. 启动器会查找连接到电脑的磁盘。找不到时，点击「选文件夹」，或用「选 EXE」指定 `game_scarlett_master.exe`。游戏资源须保留原有目录结构。
4. 选择「自动推荐」或手选运行项目、修改器，点击「启动游戏」。第一次运行可能需要预热着色器。启动失败时可在主界面点击「查看启动日志」。

## 运行项目和修改器

| 运行项目 | 游戏预设 | F4 修改器 |
| --- | --- | --- |
| N 卡 · Darner v2026.12.02.02 | GeForce 默认，原 VIctory-NVIDIA，F1 调画质 | 中文 VIper、中文 Project Mandy 或关闭 |
| Foxhound v0.8.2 | 原版启动前设置，可沿用本地安装 | 中文 VIper、中文 Project Mandy 或关闭 |
| AMD · jaxe 2026.12.03.1 | Radeon 默认，可选本地安装 | 中文 VIper 或关闭 |

Darner 沿用旧版 NVIDIA 的剧情存档目录和已有的 Darner 画质设置。首次通过 Kim 启动 Darner 时会优先读取已有 Darner 设置，其次导入旧版的画面与控制选项。跨项目时 Kim 读取完整剧情存档的游戏内时间，必要时将最新进度复制到选定项目。jaxe 的预热由原项目面板中的 **Compile shaders first** 控制。[jaxe 发行页](https://github.com/eikkapine/jaxe/releases/tag/v2026.12.03.1)

### 使用 Foxhound

在「运行项目」选 **Foxhound v0.8.2**，在修改器栏选 **中文 VIper** 或 **修改器关闭**。点 **打开项目设置**，再在 Foxhound 面板里点 **Play**。使用 VIper 时先选原始游戏 EXE，Kim 会准备中文菜单副本并把路径交给面板。切回「修改器关闭」后打开的是原始游戏。Kim 只传入选择的游戏文件，画质、帧生成和着色器准备都在原版面板中设置。

已有 Foxhound 的玩家可点 **本地项目…**，选同时含有 `Foxhound.exe` 和 `victory.exe` 的目录。内置版和本地版都读取 Foxhound 自己的存档配置、缓存路径以及 `%LOCALAPPDATA%\foxhound\launcher.ini`。首次启动时可自动找到随包的 NVIDIA Streamline。手动指定的有效库目录优先。[Foxhound 发行说明](https://github.com/readmet3xt-lab/foxhound/releases/tag/v0.8.2)

### 使用已部署的 jaxe 或 VIctory-AMD

选 **AMD · jaxe**，点 **本地项目…**，选择含有 `jaxe.exe` 和 `jaxe.ps1` 的目录。旧部署可选含有 `victory.exe` 和 `VIctory.ps1` 的目录。点击 **打开项目设置** 后，在项目面板中调整画质、键鼠和预热选项。本地部署沿用自己的配置、存档和缓存。

在面板里设好画质、分辨率、主机型号和帧生成，再点 **PLAY**。已有可用缓存时，将 **Compile shaders first** 设为 **Off** 可以跳过启动前预热。新遇到的着色器或更换驱动后的缓存仍可能需要编译。需要手动预热时可点 **Warm Shaders**。

内置 jaxe 继续使用 Kim 原来的 AMD 存档目录。jaxe 首次打开会读取旧 `victory.ini`。中文 VIper 支持内置版本及已核验的本地 jaxe 12.03.1、12.01.1 和 VIctory-AMD 30.8 面板。其他本地版本可选「修改器关闭」使用原项目设置。

## 修改器、画质与存档

- **中文 VIper 0.2.19** 使用 F4 打开菜单。选择后会在游戏目录中生成带有菜单的独立文件，文件名以 `.kim-viper019-cn.viper` 结尾。再次启动时，Kim 校验并复用对应副本。
- **DLSS、FSR 和帧生成**沿用所选项目和显卡的能力。首次使用时自动解出 NVIDIA Streamline 2.14.16、AMD FidelityFX 和项目对应的 Direct3D 12 运行库。Darner 的 F1 菜单可调整画质和帧生成。
- **自动读取存档** 会查找支持的格式，在完整的剧情存档中按游戏记录的保存时间选出最新一份。跨项目时若需要转换，启动器使用独立副本。当前运行项目和选中的槽位会记录在启动日志里。

## Project Mandy 曼迪换装

先选运行项目，再在「修改器」选择 **Project Mandy（曼迪换装）** 并点击「启动游戏」。进入剧情后，按 **F4 → 角色 → 使用曼迪全套造型**。它通过所选项目的运行器加载，使用存档副本，保留露西亚的剧情身份。该实验功能需要兼容的 1.0.2.1 游戏本体和可用的场景外观资源。着色器、镜头和任务状态会影响画面，菜单收到操作后还要等游戏实际装上外观。

公开版内置中文曼迪插件、字库和 Python。曼迪还需要单独安装兼容的 ScriptHook VI 核心与 1.0.2.1 接口表。启动器会先查找本机已有的 Kim 曼迪组件；首次使用也可以选择兼容的本地组件目录。VIper 可以直接使用。「开发者专用环境…」供已经配置原预览环境的玩家使用。[预览版说明](https://github.com/d8ahazard/ProjectMandy)

## 从源码构建

仓库中的 C# 源码生成启动器。EXE 内含运行器、修改器、对应源码和许可证。下列命令从 EXE 读取并校验内嵌 ZIP；提取步骤只读取文件，可在 Windows、Linux 或 macOS 上运行。

```powershell
python tools/build.py extract Kim-GTA6-Launcher-v1.6.1.exe components.zip
python tools/build.py build components.zip
```

发布前在 `src/app.manifest` 的 `assemblyIdentity` 中填写四段数字版本，例如 `1.6.1.0`。默认构建会生成 `dist/Kim-GTA6-Launcher-vX.Y.Z.exe`，窗口标题显示同一个版本号。提取组件时将示例文件名换成实际下载的 EXE 文件名。发布标签使用相同的 `vX.Y.Z`，上传带版本号的文件。

重新构建需要 Windows x64、Python 3.8 或更新版本，以及含 C# 编译器的 .NET Framework 4.8。构建脚本会自动做解包、运行器入口、着色器编译与存档测试。修改运行项目或 VIper 的方法见第三方组件说明。[组件和构建说明](THIRD_PARTY.md)
