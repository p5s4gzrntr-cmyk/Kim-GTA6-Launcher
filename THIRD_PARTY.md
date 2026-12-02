# 组件来源与构建

公开版附带各运行器的对应源码、上游许可和本次集成改动。使用 README 的 `extract` 命令取得 `components.zip` 后，各项目的源码归档都在 `sources/` 下，`sources/上游提交与校验.txt` 记录了运行项目的上游版本。各组件按自身许可分发。Kim-GTA6启动器是独立社区项目。

| 组件 | 上游 |
| --- | --- |
| VIctory-NVIDIA | [trustno1-coder/VIctory-NVIDIA](https://github.com/trustno1-coder/VIctory-NVIDIA) |
| Foxhound v0.8.2 | [readmet3xt-lab/foxhound v0.8.2](https://github.com/readmet3xt-lab/foxhound/releases/tag/v0.8.2) |
| VIctory-Hydra 16.1 | [ToLIManl/VIctory-Hydra](https://github.com/ToLIManl/VIctory-Hydra/releases/tag/stage16.1) |
| Broadside-RT test 14 | [Kemerd/Broadside-RT](https://github.com/Kemerd/Broadside-RT/releases/tag/rt-test-14) |
| DexNom RayTime | [DexNom/VIctory](https://github.com/DexNom/VIctory/tree/4ad869278a348826516e9c3255ff3fd5a947c7c7) |
| RAZDA4A ENGINE Wave 14 Stable | [crossducking/RAZDA4A-ENGINE](https://github.com/crossducking/RAZDA4A-ENGINE/tree/c0e6c36b1cc259d2387d639fa711c558c4d40cc8) |
| Project Mandy 源码及独立环境入口 | [d8ahazard/ProjectMandy v0.1.0-preview.1](https://github.com/d8ahazard/ProjectMandy/releases/tag/v0.1.0-preview.1) |
| jaxe | [eikkapine/jaxe 12.01.1](https://github.com/eikkapine/jaxe/releases/tag/v2026.12.01.1) |
| VIper 及中文菜单 | [viper-community/viper](https://github.com/viper-community/viper) |
| ScriptHook VI 本机导入接口 | [modpapi/scripthook-vi](https://github.com/modpapi/scripthook-vi) |

## 运行器和修改器

先将需要的源码 ZIP 解压到开发目录。Windows x64 上按各项目的 README 配好 Rust MSVC 工具链、Visual C++ 链接器和 Windows SDK。各包保留了上游的构建文件与本次使用的修改。

| 组件 | Cargo Release 构建入口 |
| --- | --- |
| VIctory-NVIDIA 11.28.03 / 11.30.03 | 两个目录分别为 `VIctory-NVIDIA` 和 `VIctory-NVIDIA-11.30.03`。每个目录的 `victory.exe` 来自对应的上游发布。解压 `sources/<目录名>.zip`，运行 `cargo build --release --locked -p victory --bin portpilot-nv-host`，将产物放在同一目录的 `victory-trainer.exe`。原始源码及校验分别位于 `sources/<目录名>-upstream.zip` 和 `nvidia-upstream.json`。 |
| jaxe 12.01.1 | 兼容目录 `VIctory-AMD/` 收录 jaxe 运行器、设置面板、D3D12、FidelityFX 和许可，也保留旧 30.8 的面板脚本以支持本地旧部署。对应源码在 `sources/VIctory-AMD-upstream.zip`，校验见 `amd-upstream.json`。 |
| Hydra 16.1 / Broadside-RT test 14 | 各自的 `sources/<项目>-upstream.zip` 包含运行器源码。Hydra 的二进制来自 `50a01f2`，发布脚本来自 `48413c9`。Kim 从原版脚本生成接受外部游戏路径的入口。Broadside 两个同哈希的上游 EXE 共用一份。两项目均附微软 D3D12 Agility 1.620.2 及许可。文件校验见 `extra-projects.json`。 |
| Foxhound v0.8.2 | 原版面板、运行器、README 和许可位于 Foxhound/，对应提交的源码在 sources/Foxhound-upstream.zip。逐文件校验值见 foxhound-upstream.json。 |
| DexNom / RAZDA4A XEN | 运行器、预设和所附库来自所选 Windows 包。对应源码为 sources/DexNom-RayTime-upstream.zip 和 sources/RAZDA4A-XEN-upstream.zip。发行文件校验、发行与源码提交见 radeon-projects.json；构建时从受校验的预设生成 Kim 使用的数据表。 |
| Project Mandy | 内嵌完整上游源码包（提交 837b052ddd60ede2072a71127f7a97db08d4ee73），可从中文入口导出。GPL-3.0-or-later 的 LICENSE、NOTICE.txt 和上游清单都在 ZIP 中。该预览的运行器、私有校验记录和已编译的曼迪插件由现有配置提供。 |
| VIper | 将 `VIper-0.2.8.zip` 解压为 `viper-source`，`VIper-PortPilot.zip` 解压为同级的 `viper-bridge`。按 VIper 的构建说明准备菜单和 mod 产物，再在 `viper-bridge` 中运行 `cargo build --release --locked` |

替换开发目录里的运行器时，也请更新相应的源码 ZIP 和声明。运行 `python tools/build.py pack <组件目录> <输出ZIP>` 生成组件包并更新仓库的 `components.lock.json`，然后使用 README 中的 `build` 命令。该锁定文件包含整个组件包的 SHA-256。

## 许可文件

- 运行器的许可证和第三方声明随对应源码提供，中文 VIper 的 GPL 许可与字体声明在 `VIper/` 和其源码内。Noto Sans SC 采用 SIL Open Font License。
- 着色器编译器来自 Windows SDK 的 `Redist/D3D/x64`，Visual C++ 运行库来自 x64 Redist 目录。SDK 许可及第三方声明在 `licenses/Microsoft/`。[微软可再分发组件说明](https://learn.microsoft.com/en-us/visualstudio/releases/2022/redistribution)
用户自行安装 ScriptHook VI。如需使用它的数据文件和菜单，请查阅上游声明。[上游说明](https://github.com/modpapi/scripthook-vi)
