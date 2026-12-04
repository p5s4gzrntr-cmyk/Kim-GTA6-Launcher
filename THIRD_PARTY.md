# 随包组件与源码

每个运行项目保留上游 Windows 程序，源码归档放在组件 ZIP 的 `sources/`。版本、上游提交和程序 SHA-256 记录在项目清单里。[运行项目清单](projects-upstream.json)

| 组件 | 对应源码 | 上游 |
| --- | --- | --- |
| Darner v2026.12.03.02 | `sources/Darner-upstream.zip` | [TrustNo1/Darner](https://git.gtahub.st/TrustNo1/Darner) |
| XSEmu v0.5.2 | `sources/XSEmu-upstream.zip` | [zortos293/XSEmu](https://github.com/zortos293/XSEmu) |
| ReVIctory v0.3.0 | `sources/ReVIctory-upstream.zip` | [ReTerryDavis/ReVIctory](https://github.com/ReTerryDavis/ReVIctory) |
| Americas Launcher v2.2.0 | `sources/AmericasLauncher-upstream.zip` | [isaac-btw/AmericasLauncher](https://github.com/isaac-btw/AmericasLauncher) |
| FurrVI 中文菜单 | `sources/FurrVI-source.zip` | [furrVIco/furrVI-menu](https://github.com/furrVIco/furrVI-menu) |

FurrVI 源码包包含本版采用的 Rust 菜单、Haxe 界面和编译出的界面资源。补丁工具用玩家自己的游戏文件创建本地副本。组件原始许可放在 `FurrVI/LICENSE`，中文字体的许可放在 `FurrVI/NotoSansSC-OFL.txt`。[FurrVI 提交和文件校验](furrvi-upstream.json)

## 图形与运行库

- NVIDIA Streamline v2.14.16 提供 DLSS 相关组件。随附许可位于 `offline/nvidia/Streamline`。[NVIDIA 发布页](https://github.com/NVIDIA-RTX/Streamline/releases/tag/v2.14.16)
- Direct3D 12 Agility SDK 1.614.1、DXC 和 Microsoft Visual C++ x64 运行库随程序提供，微软许可和第三方声明保存在 `licenses/Microsoft/` 与相应组件目录中。[微软分发说明](https://learn.microsoft.com/en-us/visualstudio/releases/2022/redistribution)
- AMD FidelityFX 组件保存在 `offline/fidelityfx/`。各原生面板保留其 Qt 或 .NET 部署文件及随附声明。[离线组件清单](offline-components.json)
