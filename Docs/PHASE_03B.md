# 阶段 03B：Soundscan 与长曲名

2026-12-11。按用户要求先接入 Soundscan 独立成长；普通主线歌曲的剧情解锁继续留在 P4。

## 已实现

- 主菜单图形 5 的高清过场进入 Soundscan。导入 v2 的 18 张可选地图、21 张数据定义（含旧版／测试定义）、178 条奖励、70 个 Gate、31 种挑战与原曲 BGM。
- 四档难度的 Light／Heavy／Challenge 路线，持久化随机选曲；曲池排除未购商店曲、未解锁 Soundscan 曲目、Shatter 和普通地图不支持的 16.5+ 定数。
- 原版分数、FC／AC／AC+、路线、Boost 券及奖牌 EP 公式。Gate 截住 EP、保存溢出，达成条件或付费绕过后继续。奖励去重，审查 Autoplay 不推进。
- 实际曲库按照进度开放奖励歌曲／Encore；Shop 的 Soundscan 立绘条件读取同一份进度。Battery、容量、票券、奖牌、称号和后续入口标志分别保存。
- Ticket Exchange 的八项真实 Points 购买；Medal Boosts 的 Progress 20 点、Currency 20 点、Extra Tickets 3 点及付费重置。Currency 接入普通游玩的原版加成公式。
- Arcade 四档基础难度、十首挑战、HP 继承、AP、治疗／重选、保存续玩、五选一奖励与 Vice 逐级开放。Void 按已完成地图／不可绕过 Gate 的原始条件开放，支持选曲、挑战及重复容量奖励。
- 挑战实际作用于判定窗口、音频速度与时钟、输入镜像、流速、波浪、独立轨速和生命槽。Boost 游玩与 Arcade 禁止免费重试；结算返回原 Soundscan 页面。
- 过长的 Shatter 曲名选中后停留、往返滚动，裁切在卡片内 145 像素区域；短曲名静止，等级／灯标不受影响。
- 购买、奖牌分配和奖励事务写盘失败时恢复完整内存档案。测试使用工作区档案，玩家存档字节不变。

## 背景

底层为 Xor／GameMaker 的 Boxes：间距 6、随机大小与位移、`5 → -5` 随机旋转速度、边缘参数 0.664。上层 Stripes 使用宽度 9、方向 24°、频率 120、幅度 225、速度 2；背景色 `0x91ffffff` 意味着 **145/255 不透明度**。两个滤镜分别执行后按原版预乘透明度合成，不扰动上方 UI。

此前误将条纹当作不透明而忽略了底层，本版已替换为完整两层 GPU 渲染。对用户已经打开的原版只读采集命名滤镜参数，确认两层时钟都在推进；没有启动原版程序。导入器验证房间参数、半透明背景色及调色板。CPU 回退同样绘制两层，但 CPU／GPU 正弦哈希的精度差异会让长时间后的细小方块位置略有不同。

## 验证

- `python Tools/check_soundscan.py`：**795 项**地图、路线、阈值、Gate／溢出、去重、Shop 条件、奖牌、钱包、实际判定与曲名滚动检查通过。
- `python Tools/check_soundscan_backdrop.py`：原件 Boxes／Stripes 两份 Windows DXBC 独立执行并以 145/255 合成，生成完整参照帧；另量化 CPU 回退误差。
- Unity 请求 `soundscan`：**33 项实际检查通过**。包含生产背景、Enter／游玩加载、音频速度、脚本判定触发的 EP 结算、解锁、写盘回滚、Arcade 续玩／领奖、Shatter 裁切／滚动和玩家存档字节不变。
- Unity GPU 在 `0 / 0.5 / 1 / 4 / 16.5 / 41.3` 秒与原版两份 DXBC 整帧对照，**最大 RGB 误差 2/255**，均值约 0.031/255。旧单条纹对照已废弃。
- 724 张谱面的完整核心／游玩回归、756,728 项菜单／准备／IC 检查和运行时／编辑器编译通过。没有将这些检查称为原版所有页面的整屏验收。

证据位于本地 `Validation/Soundscan/`、`Validation/SoundscanBackdrop/`。重建导入使用 `python Tools/import_soundscan.py`，仍需用户自备原件及本机研究工具。

## 后续范围

主线歌曲解锁维持本阶段之前的行为。Soundscan 奖励称号已保存，完整 Profile 装备页待补。Apocalypse／Scarlet 入口和 Arcade 第五档的主线关联留给后续剧情阶段；不伪造剧情通关。不承诺与原引擎随机流逐次一致，地图数据与门槛使用原件。
