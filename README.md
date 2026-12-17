# Kim-GTA6 启动器 v2.0.2

[下载 Windows x64 版](https://github.com/p5s4gzrntr-cmyk/Kim-GTA6-Launcher/releases/tag/v2.0.2) · [VIctory-Bogdy](https://git.victorybogdy.com/victory-bogdy/victory-bogdy/releases/tag/v2.5.0) · [Vodka](https://github.com/skuza-oss/vodka/releases/tag/v0.7.7) · [Vodka-RDNA](https://github.com/VGLALALA/vodka-rdna/releases/tag/v1.4.2-pre.1) · [KERO](https://github.com/ACDevkit/Kerosene/releases/tag/v0.13.0-alpha) · [Menyoo](https://github.com/joeplenty/menyoo-dx12/releases/tag/v4.3.1)

Kim-GTA6 启动器 v2.0.2 更新说明

## 运行项目
VIctory-Bogdy 更新到 2.5.0，项目链接切换至新站。
Vodka 更新到 0.7.7，补充 F10 手柄设置、着色器缓存和管线编译进度的中文提示。
Vodka-RDNA 更新到 1.4.2-pre.1 预发布版，使用通用 x64 程序。

## 修改器
KERO 更新到 0.13.0-alpha，按 F4 打开中文菜单。新增全局搜索、收藏、武器自定义、物品生成和车辆图片，随包更新 ViceHook 0.10.1。
新增 Menyoo 4.3.1 中文测试选项，按 Insert 打开单机和联机菜单。
VIctory-Bogdy 可单独选择 Bogdy Menu。每次只启用一个菜单。

## 升级提醒
从 Vodka 0.7.6 升级后，首次启动需要重新转换着色器并构建管线。保留原缓存目录，兼容的驱动缓存仍可复用。
建议先备份存档，沿用原数据目录。不同项目独立保存进度，请在启动前核对存档时间。
修改器适配仍在测试中，尚未实测游戏内联机。遇到异常时可关闭修改器重试。

Kim-GTA6 启动器 v2.0.2 使用说明

## 一、开始游戏
在 Windows x64 下选择自备的游戏目录或原版 game_scarlett_master.exe。已有存档请沿用原数据目录。首次使用可把数据目录设在空间充足的固态硬盘。
NVIDIA 显卡建议先选 Vodka 0.7.7。AMD 显卡可先选 VIctory-Bogdy 2.5.0，或试用 Vodka-RDNA 1.4.2-pre.1。RDNA 预发布版使用通用程序，未启用 Zen 5 专用程序。Vodka 对 AMD 显卡的支持仍在测试，建议先使用 FSR 并关闭补帧。

## 二、存档和缓存
启动前核对存档时间。各项目有独立的进度、配置和缓存。切换项目可能会读到另一份存档。修改数据目录不会自动搬移文件，需要迁移时请先关闭游戏与启动器，备份并复制原数据目录。请勿将整个数据目录当作缓存清空。
Vodka 从 0.7.6 升级后需要重建一次着色器和管线，请保留原缓存。快速启动按需编译，均衡预热优先处理用过的管线，完整预热处理历史清单。进入新区域仍可能临时编译。

## 三、修改器
首次使用建议先关闭修改器，确认能正常进入剧情。需要菜单时，退出游戏，在 Kim 选择一个修改器重新启动。等过场结束、角色可以走动后再按菜单键。
KERO 0.13.0-alpha 使用 F4。VIctory-Bogdy 还可选择 Bogdy Menu，默认键也是 F4。
Menyoo 4.3.1 使用 Insert。联机双方建议使用相同版本并备份存档。房主在联机菜单中选择「创建剧情合作」或「创建自由漫游」，另一方选择「输入代码加入」。请只把邀请码发给一起玩的朋友。
Menyoo 为测试选项。上游 4.3.1 的 Windows 自动测试有两项未通过，涉及语言切换和游戏识别。游戏内显示和实际联机尚未验证。菜单打不开时请先检查修改器选项和防护记录。不要复制旧版插件或关闭防护。

## 四、画面设置
进入游戏后按 F10 查看设置，可用选项取决于运行项目、显卡和驱动。Vodka 保留三档预热、NVIDIA 着色器堆、DLSS 5 离线安装和可选帧变形入口。
使用支持的 RTX 50 系列显卡和驱动时，退出游戏，在 Kim 选择 Vodka，点击「DLSS 5」和「离线安装并开启」。启用上采样后启动游戏，进入剧情按 F10，查看「画面」下的神经渲染生效状态。神经渲染会额外占用显存，关闭后仍可使用普通 DLSS 和补帧。
帧变形是独立的可选功能。普通补帧和 DLSS 5 神经渲染无需安装帧变形组件。
