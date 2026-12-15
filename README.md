# Kim-GTA6 启动器 v1.9.9

[下载 Windows x64 启动器并查看解压说明](https://github.com/p5s4gzrntr-cmyk/Kim-GTA6-Launcher/releases/tag/v1.9.9)

请自行准备完整的游戏文件。联机使用 Menyoo 4.3.0 的 Both 模式。[官方联机文档](https://github.com/joeplenty/menyoo-dx12/blob/v4.3.0/docs/MULTIPLAYER.md)


## 首次启动
选择游戏文件夹或原版 game_scarlett_master.exe。首次使用可先把数据目录设到空间充足的固态硬盘。已有数据时沿用原目录。更换路径不会自动搬移文件。退出游戏和 Kim 后再备份、复制原数据目录。

## 选择项目
NVIDIA 默认选择 Vodka，AMD 默认选择 LARP-AMD。LarpCity 标有「测试版」的两个入口使用独立存档和缓存。旧版本存档会参与查找。已有本地剧情档时优先使用该档，项目之间不会实时同步。确认项目和存档时间后再启动。

## 画面与管线
进游戏按 F10 调整画面。Vodka 可在「画面」中设置「天气修复（降雨）」和「帧变形角度上限」。
帧变形用于减轻转动视角时的延迟，默认关闭。要使用它，需有 RTX 显卡、开启上采样，在 Kim 的「画面设置」点击「帧变形」，选择在线安装或导入 NVIDIA 签名的 nvngx_latewarp.dll 310.7。按 F10 在「画面」中开启 Reflex 2 帧变形。只用 DLSS 5 神经渲染或普通补帧的玩家无需安装这个文件。各项目支持的选项不同。Vodka 的「快速启动」按需编译，「均衡预热」优先处理用过的管线，「完整预热」处理历史清单。首次进入新区域仍可能卡顿。鼠标悬停在数据目录上可查看缓存路径。整个数据目录还包含存档，请勿整体删除。

## 离线安装 DLSS 5
1. 退出游戏，选择 Vodka 0.7.5。在画面设置中点击「DLSS 5」，选择「离线安装并开启」。组件来自 NVIDIA RTX Remix 1.6.1 x64，安装时核对 SHA-256 和签名者。已有配置为开启的用户升级时，缺失的模型会在下次启动 Vodka 时安装。
2. 内置模型适用于 Windows、RTX 50 系列和支持该功能的驱动。启用上采样，例如 NVIDIA DLSS。这个模型与普通 DLSS 和补帧相互独立。包中不含 RTX 20、30、40 系列的 openNR 兼容组件。
3. 进入剧情，按 F10，打开「画面」中的「DLSS 5 神经渲染」。显示 Active at 才表示已经生效。比例指神经渲染处理分辨率。若画面不自然或显存压力过高，可以单独关闭这项功能，保留原先的 DLAA 和补帧设置。
4. Kim 中点击「关闭功能」会保留模型文件。再次使用时点「开启」。备用安装方式可选「导入文件并开启」或「官方下载并开启」。

## Menyoo 4.3.0 中文联机教程

准备
双方先备份存档，建议使用相同的 Kim 版本、运行项目和游戏版本。选择「修改器 → Menyoo 中文联机版 · Insert」后启动游戏。无需手动运行 Menyoo 安装程序。进入剧情、过场结束后按 Insert，找到「在线联机」或「在线（联机合作）」。

房主
想一起做任务，选「创建剧情合作」，再选双人或四人。想一起逛地图，选「创建自由漫游」。会话建立后选「复制邀请码」，把六位邀请码私发给好友。

好友
打开同一菜单，选择「输入代码加入」，粘贴房主的邀请码。局域网玩家也可以进入「公开与局域网大厅」，选择房主的局域网房间。

结束与排查
结束时选「退出会话」。若看不到联机菜单，请确认双方选的是「Menyoo 中文联机版」，然后完全退出游戏再启动。检查键盘 Insert 键或笔记本对应的 Fn 组合键。邀请码失效时请房主确认会话仍然在线并重新复制代码。

该选项使用官方 Both 模式，含修改器和联机功能，不自动加载 KERO 或混沌插件。联机与单机的修改器文件及配置分开，沿用同一运行项目的存档和缓存。联机依赖网络和中继可用性。尚未完成双机实测。

## 修改器和排查
KERO 按 F4，Menyoo 按 Insert，双菜单请分开操作。部分笔记本需要配合 Fn 键。如遇闪退，先关闭修改器重试，再从「运行状态」打开日志。若提示游戏 ID 和配额为零，请检查游戏主程序同目录的 MicrosoftGame.config 是否完整可读。分享日志前请遮挡个人路径和账号信息。

## 剧情存档相对路径

- Vodka/profile/data/7952987A/saves
- LARP-AMD/profile/data/7952987A/saves
- LarpCity/profiles/1.4-rc.1-nvidia/data/7952987A/saves
- LarpCity/profiles/1.4-rc.1-amd/data/7952987A/saves

## 项目与许可

- [Vodka 0.7.5](https://github.com/skuza-oss/vodka/releases/tag/v0.7.5) 中文版对应源码和构建说明见 Vodka-v0.7.5-F10-zh-source.zip 内的 KIM-F10-ZH.md。字形来自 GNU Unifont。
- [LARP-AMD 4.7.3](https://github.com/iceboerg00/larp-amd/releases/tag/amd-4.7.3)
- [LarpCity 1.4-rc.1](https://github.com/larpcity/larp/releases/tag/v1.4-rc.1)
- [KERO 0.12.1-alpha](https://github.com/ACDevkit/Kerosene/releases/tag/v0.12.1-alpha)
- [Menyoo DX12 4.3.0](https://github.com/joeplenty/menyoo-dx12/releases/tag/v4.3.0)
- [NVIDIA RTX Remix 1.6.1](https://github.com/NVIDIAGameWorks/rtx-remix/releases/tag/remix-1.6.1) 随附 RTX-Remix-LICENSE.txt 和 NVIDIA-RTX-SDK-LICENSE.txt，组件按各自适用的许可使用。
