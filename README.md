# Kim-GTA6 启动器 v2.0.0

[下载 Windows x64 版](https://github.com/p5s4gzrntr-cmyk/Kim-GTA6-Launcher/releases/tag/v2.0.0) · [VIctory-Bogdy](https://git.gtahub.st/ByBogdy/victory-bogdy) · [Vodka](https://github.com/skuza-oss/vodka/releases/tag/v0.7.6) · [Vodka-RDNA](https://github.com/VGLALALA/vodka-rdna/releases/tag/v1.4.1-pre.4)

Kim-GTA6 启动器 v2.0.0 更新说明

## 运行项目
新增 VIctory-Bogdy 2.4.0，作为 AMD 显卡的默认选项。
Vodka 更新到 0.7.6，保留中文 F10 设置、三档管线预热、着色器堆设置和 DLSS 5 离线安装。
新增 Vodka-RDNA 1.4.1-pre.4，供 AMD 用户测试。
移除 LarpCity 和 LARP-AMD 的启动入口。升级不会清除原有存档和缓存。

## 修改器
保留 KERO 0.12.1 中文菜单。VIctory-Bogdy 可单独选择 Bogdy Menu。两个新项目的修改器适配仍在测试中。
本版暂停提供 Menyoo 单机、联机及双菜单选项。旧版 Menyoo 4.3.0 原始压缩包触发了 Windows Defender 检测，原因尚未确认。请勿手动复制旧版插件。

## 使用提醒
建议升级前备份存档，继续使用原数据目录。不同项目独立保存进度，请在启动前核对存档时间。
首次启动新项目可能需要较长时间编译管线。修改器默认关闭，建议先确认能正常进入剧情。

Kim-GTA6 启动器 v2.0.0 使用说明

## 一、启动与存档
在 Windows x64 下打开 Kim，选择自备游戏目录或原版 game_scarlett_master.exe。已有数据请沿用原目录。新用户可将数据目录设在空间充足的固态硬盘。
数据目录也包含存档。改路径不会自动搬移文件。需迁移时请先退出游戏与启动器，备份后再复制，并核对剧情存档的时间。
三个项目的配置、缓存和存档相互独立。Kim 会查找旧版存档，已有本地进度时优先使用本项目的存档。各项目间不会实时同步。

## 二、选择项目
NVIDIA 显卡建议先选 Vodka 0.7.6，AMD 显卡建议先选 VIctory-Bogdy 2.4.0。Vodka 对 AMD 和 Bogdy 对 NVIDIA 的支持均属实验性质。Vodka-RDNA 1.4.1-pre.4 是 AMD 预发布版。
首次使用建议关闭修改器，画面选项沿用项目默认。进入游戏后按 F10 查看画面设置。可用项目因显卡、驱动及运行器而异。
Vodka 的快速启动按需编译，均衡预热优先处理用过的管线，完整预热处理历史清单。其他项目首次编译可能耗时较长。请保留缓存。

## 三、修改器
选择 KERO 后进入剧情，等过场结束、可以控制角色时按 F4。VIctory-Bogdy 还可单独选择内置 Bogdy Menu。新项目的修改器兼容性仍在测试，遇到异常可先关闭修改器重试。
不要复制旧版插件或恢复安全软件隔离的文件。

## 四、Vodka 画面设置
使用支持的 RTX 50 系列显卡及驱动时，退出游戏，在 Kim 选择 Vodka，点击「DLSS 5」和「离线安装并开启」。启动时启用上采样，进入剧情后按 F10，在「画面」查看「DLSS 5 神经渲染」实际生效状态。该功能会额外占用显存，关闭后仍可使用普通 DLSS 和补帧。
帧变形（Frame Warp）是独立的可选功能。普通补帧和 DLSS 5 神经渲染不要求安装帧变形组件。
