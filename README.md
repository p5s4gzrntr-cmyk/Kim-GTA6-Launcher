# Kim-GTA6 启动器 v1.9.6

[下载 Windows x64 启动器](https://github.com/p5s4gzrntr-cmyk/Kim-GTA6-Launcher/releases/download/v1.9.6/Kim-GTA6-Launcher-v1.9.6.exe) · [全部附件和校验值](https://github.com/p5s4gzrntr-cmyk/Kim-GTA6-Launcher/releases/tag/v1.9.6)

请自行准备完整的游戏文件。普通玩家只需下载 EXE。启动器包含运行项目、可选修改器和适用的离线模型。


## 首次启动
选择游戏文件夹或原版 game_scarlett_master.exe。首次使用可先把数据目录设到空间充足的固态硬盘。已有数据时沿用原目录。更换路径不会自动搬移文件。退出游戏和 Kim 后再备份、复制原数据目录。

## 选择项目
NVIDIA 默认选择 Vodka，AMD 默认选择 LARP-AMD。LarpCity 标有「测试版」的两个入口使用独立存档和缓存。旧版本存档会参与查找。已有本地剧情档时优先使用该档，项目之间不会实时同步。确认项目和存档时间后再启动。

## 画面与管线
进游戏按 F10 调整画面。各项目支持的选项不同。Vodka 的「快速启动」按需编译，「均衡预热」优先处理用过的管线，「完整预热」处理历史清单。首次进入新区域仍可能卡顿。鼠标悬停在数据目录上可查看缓存路径。整个数据目录还包含存档，请勿整体删除。

## 离线安装 DLSS 5
1. 退出游戏，选择 Vodka 0.7.3。在画面设置中点击「DLSS 5」，选择「离线安装并开启」。组件来自 NVIDIA RTX Remix 1.6.1 x64，安装时核对 SHA-256 和签名者。已有配置为开启的用户升级时，缺失的模型会在下次启动 Vodka 时安装。
2. 内置模型适用于 Windows、RTX 50 系列和支持该功能的驱动。启用上采样，例如 NVIDIA DLSS。这个模型与普通 DLSS 和补帧相互独立。包中不含 RTX 20、30、40 系列的 openNR 兼容组件。
3. 进入剧情，按 F10，打开「画面」中的「DLSS 5 神经渲染」。显示 Active at 才表示已经生效。比例指神经渲染处理分辨率。若画面不自然或显存压力过高，可以单独关闭这项功能，保留原先的 DLAA 和补帧设置。
4. Kim 中点击「关闭功能」会保留模型文件。再次使用时点「开启」。备用安装方式可选「导入文件并开启」或「官方下载并开启」。

## 修改器和排查
KERO 按 F4，Menyoo 按 Insert，双菜单请分开操作。部分笔记本需要配合 Fn 键。Yotikz 仅支持无修改器启动。其他项目如遇闪退，先关闭修改器重试，再从「运行状态」打开日志。分享日志前请遮挡个人路径和账号信息。

## 剧情存档相对路径

- Vodka/profile/data/7952987A/saves
- Yotikz/profile/data/7952987A/saves
- Kovak/profile/data/7952987A/saves
- LARP-AMD/profile/data/7952987A/saves
- LarpCity/profiles/1.4-rc.1-nvidia/data/7952987A/saves
- LarpCity/profiles/1.4-rc.1-amd/data/7952987A/saves

## 项目与许可

- [Vodka 0.7.3](https://github.com/skuza-oss/vodka/releases/tag/v0.7.3) 中文版对应源码和构建说明见 Vodka-v0.7.3-F10-zh-source.zip 内的 KIM-F10-ZH.md。字形来自 GNU Unifont。
- [LARP-AMD 4.7.3](https://github.com/iceboerg00/larp-amd/releases/tag/amd-4.7.3)
- [LarpCity 1.4-rc.1](https://github.com/larpcity/larp/releases/tag/v1.4-rc.1)
- [Yotikz](https://github.com/Kosko4578/yotikz/releases)
- [Project Kovak](https://github.com/wagnur/Project-Kovak/releases)
- [KERO 0.12.1-alpha](https://github.com/ACDevkit/Kerosene/releases/tag/v0.12.1-alpha)
- [Menyoo DX12 4.3.0](https://github.com/joeplenty/menyoo-dx12/releases/tag/v4.3.0)
- [NVIDIA RTX Remix 1.6.1](https://github.com/NVIDIAGameWorks/rtx-remix/releases/tag/remix-1.6.1) 随附 RTX-Remix-LICENSE.txt 和 NVIDIA-RTX-SDK-LICENSE.txt，组件按各自适用的许可使用。
