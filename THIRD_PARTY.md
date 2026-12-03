# 组件来源与构建

公开版附带各运行器的对应源码、上游许可和本次集成改动。使用 README 的 `extract` 命令取得 `components.zip` 后，各项目的源码归档都在 `sources/` 下，`sources/上游提交与校验.txt` 记录了运行项目的上游版本。各组件按自身许可分发。Kim-GTA6启动器是独立社区项目。

| 组件 | 上游 |
| --- | --- |
| Darner v2026.12.02.02 | [TrustNo1/Darner 正式发布](https://codefloe.com/TrustNo1/Darner/releases/tag/v2026.12.02.02) |
| Foxhound v0.8.2 | [readmet3xt-lab/foxhound v0.8.2](https://github.com/readmet3xt-lab/foxhound/releases/tag/v0.8.2) |
| Project Mandy 源码及独立环境入口 | [d8ahazard/ProjectMandy v0.1.0-preview.1](https://github.com/d8ahazard/ProjectMandy/releases/tag/v0.1.0-preview.1) |
| jaxe | [eikkapine/jaxe 12.03.1](https://github.com/eikkapine/jaxe/releases/tag/v2026.12.03.1) |
| VIper 及中文菜单 | [viper-community/viper](https://github.com/viper-community/viper) |
| Project Mandy 使用的 ScriptHook VI 接口 | [modpapi/scripthook-vi](https://github.com/modpapi/scripthook-vi) |

## 运行器和修改器

先将需要的源码 ZIP 解压到开发目录。Windows x64 上按各项目的 README 配好 Rust MSVC 工具链、Visual C++ 链接器和 Windows SDK。各包保留了上游的构建文件与本次使用的修改。

| 组件 | Cargo Release 构建入口 |
| --- | --- |
| Darner v2026.12.02.02 | 普通模式和 VIper 使用官方发布的 darner.exe。使用同标签源码 `sources/Darner-upstream.zip` 重建时运行 `cargo build --release --locked -p darner`。曼迪用的同分支宿主还需应用 `Mandy/mandy-darner.patch`，使用 `--features kim-mandy` 构建。提交与产物检查值在 darner-upstream.json。 |
| jaxe 12.03.1 | 兼容目录 `VIctory-AMD/` 收录 jaxe 运行器、设置面板、D3D12、FidelityFX 和许可，同时附带 12.01.1 和 30.8 的面板脚本，供已有本地部署使用。对应源码在 `sources/VIctory-AMD-upstream.zip`，校验见 `amd-upstream.json`。 |
| Foxhound v0.8.2 | 原版面板、运行器、README 和许可位于 Foxhound/，对应提交的源码在 sources/Foxhound-upstream.zip。逐文件校验值见 foxhound-upstream.json。 |
| Project Mandy | Mandy/ 提供已编译的插件、中文菜单与字库补丁。使用当前用户目录的配套源码在 sources/ProjectMandy-v0.1.0-preview.1-portable-source.zip，中文菜单可应用 Mandy/mandy-zh.patch 重建。 |
| VIper 0.2.19 | 原版 viper.exe 负责生成游戏副本。将 sources/VIper-PortPilot.zip 覆盖到 sources/VIper-0.2.19.zip 解出的源码树，在 mods/examples/trainer 下运行 `cargo build --release --locked`。Haxe 界面与编译出的 menu.gfx 均随包提供。需要重建界面时，使用上游的 crates/viper/menu/build.sh。 |

替换开发目录里的运行器时，也请更新相应的源码 ZIP 和声明。运行 `python tools/build.py pack <组件目录> <输出ZIP>` 生成组件包并更新仓库的 `components.lock.json`，然后使用 README 中的 `build` 命令。该锁定文件包含整个组件包的 SHA-256。

## 许可文件

- 运行器的许可证和第三方声明随对应源码提供，中文 VIper 的 GPL 许可与字体声明在 `VIper/` 和其源码内。Noto Sans SC 采用 SIL Open Font License。
- 着色器编译器来自 Windows SDK 的 `Redist/D3D/x64`，Visual C++ 运行库来自 x64 Redist 目录。SDK 许可及第三方声明在 `licenses/Microsoft/`。[微软可再分发组件说明](https://learn.microsoft.com/en-us/visualstudio/releases/2022/redistribution)
- Project Mandy 使用本地独立安装的 ScriptHook VI 核心及接口表。选择已有的 Kim 曼迪组件目录，或选择含 `shvi_core.dll`、`crossmap/gta6_xbox_1.0.2.1.json` 和 `natives/1794606036.json` 的兼容安装。公开版校验上述三个文件再载入。中文适配补丁在 `Mandy/mandy-shvi.patch` 和 `Mandy/overlay-font.patch`。[上游说明](https://github.com/modpapi/scripthook-vi)


### 离线运行库

NVIDIA Streamline v2.14.16 的八个生产 DLL 由启动器提供给所选渲染项目。Streamline、NVIDIA RTX SDK 和 Reflex 各自的许可随文件保存在 offline/nvidia/Streamline。NVIDIA 组件遵循其原始使用与分发条款。[NVIDIA 官方发布](https://github.com/NVIDIA-RTX/Streamline/releases/tag/v2.14.16)

Windows 10 的 Direct3D 12 Agility SDK 1.614.1、jaxe 的 D3D12 运行库及 AMD FidelityFX 在其对应项目内使用，原始许可随包提供。Project Mandy 预览版附带 GPL 许可、原始源码、宿主及中文显示适配补丁及独立的 Python 3.14.10 Windows 嵌入版和许可。官方游戏本体和玩家存档由使用者提供。
