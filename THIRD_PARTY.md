# 组件来源与构建

公开版附带各运行器的对应源码、上游许可和本次集成改动。使用 README 的 `extract` 命令取得 `components.zip` 后，各项目的源码归档都在 `sources/` 下，`sources/上游提交与校验.txt` 记录了九个运行项目的上游版本。El1xr 的完整构建输入随包提供。各组件按自身许可分发。Kim-GTA6启动器是独立社区项目。

| 组件 | 上游 |
| --- | --- |
| VIctory-NVIDIA | [trustno1-coder/VIctory-NVIDIA](https://github.com/trustno1-coder/VIctory-NVIDIA) |
| Kelvaroq | [stellarr-studio/kelvaroq](https://github.com/stellarr-studio/kelvaroq) |
| DexNom | [DexNom/VIctory](https://github.com/DexNom/VIctory) |
| Uilian | [uiliannn/VItoriaBr](https://github.com/uiliannn/VItoriaBr) |
| hyphennn | [fxceless/victory-fork](https://github.com/fxceless/victory-fork) |
| VIctory | [Marvisak/VIctory](https://github.com/Marvisak/VIctory) |
| XCL | [xcl-dev/xcl](https://github.com/xcl-dev/xcl) |
| El1xr | [kylepelham/El1xr](https://github.com/kylepelham/El1xr) |
| cool_fox | [oxforevero/cool_fox](https://github.com/oxforevero/cool_fox) |
| Belobug | [VIctory-Belobug-AMD 上游归档](https://git.gtahub.st/github/Belobug--VIctory-Belobug-AMD) |
| VIper 及中文菜单 | [viper-community/viper](https://github.com/viper-community/viper) |
| ScriptHook VI 本机导入接口 | [modpapi/scripthook-vi](https://github.com/modpapi/scripthook-vi) |

## 运行器和修改器

先将需要的源码 ZIP 解压到开发目录。Windows x64 上按各项目的 README 配好 Rust MSVC 工具链、Visual C++ 链接器和 Windows SDK。各包保留了上游的构建文件与本次使用的修改。

| 组件 | Cargo Release 构建入口 |
| --- | --- |
| VIctory-NVIDIA | 在该源码目录运行 `cargo build --release --locked -p victory --bin portpilot-nv-host`，用产物替换组件目录的 `VIctory-NVIDIA/victory.exe` |
| Kelvaroq | 在 Kelvaroq 源码目录运行 `cargo build --release --locked`。配套的 `KelvaroqNative.zip` 单独构建 `-p victory --bin victory`，产物对应 `Kelvaroq/native/kelvaroq-engine.exe` |
| DexNom | `cargo build --release --locked -p victory --features diagnostics --bins` |
| XCL | `cargo build --release --locked -p xcl --bin xcl` |
| El1xr | 在该包的 `third_party/victory` 目录构建 `cargo build --release --locked -p victory --bin victory` |
| 其余 VIctory 分支 | 在各自工作区构建 `cargo build --release --locked -p victory --bin victory` |
| VIper | 将 `VIper-0.2.8.zip` 解压为 `viper-source`，`VIper-PortPilot.zip` 解压为同级的 `viper-bridge`。按 VIper 的构建说明准备菜单和 mod 产物，再在 `viper-bridge` 中运行 `cargo build --release --locked` |

替换开发目录里的运行器时，也请更新相应的源码 ZIP 和声明。运行 `python tools/build.py pack <组件目录> <输出ZIP>` 生成组件包并更新仓库的 `components.lock.json`，然后使用 README 中的 `build` 命令。该锁定文件包含整个组件包的 SHA-256。

## 许可文件

- 运行器的许可证和第三方声明随对应源码提供，中文 VIper 的 GPL 许可与字体声明在 `VIper/` 和其源码内。Noto Sans SC 采用 SIL Open Font License。
- 着色器编译器来自 Windows SDK 的 `Redist/D3D/x64`，Visual C++ 运行库来自 x64 Redist 目录。SDK 许可及第三方声明在 `licenses/Microsoft/`。[微软可再分发组件说明](https://learn.microsoft.com/en-us/visualstudio/releases/2022/redistribution)
- ScriptHook VI 上游的 CC BY 4.0 适用于 NativeDB。公开版的 ScriptHook 选项读取用户自己提供的兼容组件。[上游说明](https://github.com/modpapi/scripthook-vi)
