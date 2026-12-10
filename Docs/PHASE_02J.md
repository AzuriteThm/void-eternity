# Phase 02J：void/eternity

产品更名为 void/eternity，工程物理目录为 void-eternity，旧阶段快照保留。

## 2026-12-11 收尾状态

**阶段 02 主体收尾：默认界面与普通游玩流程视觉验收通过。** 用户在最新原版截图对照和修复后确认，除已接受的优化外，肉眼已难以区分两者。本次反馈覆盖已审查的默认界面、进歌／结算／死亡流程和普通 HUD，不扩展为所有皮肤、所有设置或逐像素一致验收；其他皮肤和设置选项全覆盖仍是未完成补全项。完整跨平台／逐帧回归保留至总验收，特殊 gimmick、Boss、视频和脚本回调仍属阶段 05。

最新实际 Unity 对照已修正曲绘白框、奇数宽度卡片标题、确认页首行 Difficulty／流速预览／黑色外框、FC／AC 位置、血量数字及带加号的游玩难度帧。按用户要求，确认页不再叠加谱师／绘师，保留 Rating／快捷键，继续移除 BEGIN SONG。39 项静态检查与实际七行导航、难度切换、小数／长按流速和自然死亡流程检查通过。现有 0.1.0-alpha.1 发行附件没有包含全部收尾修复，尚未重建本次 Windows／Linux 包。

以下为各批次的历史交付与检查记录；其中“待复核”描述当时状态，默认界面的最新验收状态以上述记录为准。

## 本批内容

- 原版目录分组、收藏 E、六种排序、S 长按筛选、D 反序；缺少第四难度的歌曲不显示替代行；教学谱隐藏。按用户新要求，Boundary Shatter 改为独立曲包，删除五次 Tab 隐藏入口。
- 确认页含 Difficulty 的七行选项及黑白交替、外层黑框，移除 BEGIN SONG；流速长按左右连续调整并显示预览。谱面缓存与时间轴后台预备；开场前半段忽略 Esc，后半段暂停。
- 四种 Gauge 和 Boost、原版结算布局／背景／音效／评级／判定统计。暂停变暗按用户要求保留。
- Infinity Creating 的时间轴、NoteMotion、彩色粒子与相关游玩代码。Copyright (c) 2026 Frollsy，MIT，源副本与完整许可均保留；第三方代码中已有的其他归属说明保留。
- 修复实际 Unity 渲染的纹理／字体碎裂、卡片嵌套裁切和重复透明混合；统一像素 UI 网格并保留大曲绘高清细节。结算整数格式异常一并修复。
- 普通 Gauge 中途死亡：原版 LIFE DEPLETED 贴图、半秒弹出、全画面原色通道染色与冻结，停留 2.5 秒后红色菱形转场，自动结算。死亡期间不再继续判定；重试／退出从结算页操作。特殊 Course／Boss 分支与成就仍随相应阶段实现。本项和过场高清曲绘修复尚未包含在先前导出的 Linux 包中。

## 验证范围

原有全部 724 张谱面核心、转场与末判回归保留。02J 目录／缓存／IC 检查 756,727 项通过，196,083 个有限时间轴事件映射成功，未识别映射为 0；一个非有限事件只保留原件，不执行。25 个 mpf 回调保留但不执行。

实际 Unity 6000.6.9f1、Direct3D12 / AMD Radeon RX 6600M 下，30 项生产 GPU 检查通过。标题、ae fp 选曲、确认上下端、结算页已捕获；实际卡片点击和裁剪检查通过。47,600 个 UI 逻辑像素保持统一块尺寸，高清曲绘保留内部细节，最终 Game 视图与生产画布 RGB 误差 ≤2/255。详见 UNITY_RENDER_FIX.md 与 Validation/UnityRender。

Linux 交叉构建、资源与包检查结果记录于 Validation/UnityRender/linux-build-result.txt 和 linux-package-result.json。当前宿主为 Windows；不得将交叉构建成功写成 Linux 桌面启动通过。

中途死亡修复另通过 7,298 项转场检查和实际 Unity/D3D12 的 33 项 GPU 检查，覆盖原版 `bm_subtract` 染色与随后正常混合的恢复。真实 Wavetapper 谱面漏键触发 ULTIMATE 死亡，谱面计时／判定数和音乐保持冻结，按自然计时经过 2.5 秒停留、红色菱形及结算揭幕；已检查 `failure-hold.png`、`failure-diamond.png`、`failure-results.png`。检查仅在死亡画面捕获后开启 Autoplay，以阻止收益与成绩写入。早期隐藏窗口下 Play 不推进的检查失败已解决；最终 `failure-flow-result.txt` 为 PASS。相关混合公式依据原件 `gpu_set_blendmode(3)`、青色贴图及 [GameMaker 混合模式定义](https://manual.gamemaker.io/lts/en/GameMaker_Language/GML_Reference/Drawing/GPU_Control/gpu_get_blendmode.htm)。

## 继续推进

### 选曲栏位、曲包和余额

最上方歌名／作者与难度栏保持原有几何；其下左格恢复本地 Class／Rating，中格使用原版键帽和轮播图示。底栏为 W＋当前曲包名、原件指定的联动来源 Shift 提示、Battery 与 Points 数字和图标；按文字宽度排列，不再塞入临时操作说明或 Stage Preview 标签。Class／Rating 仍读取本地资料，完整成长计算与解锁未扩展；F3 排行榜图示沿用原件，远程排行榜仍属阶段 06。

联动来源从原版 `create_collab_origins` 导入，覆盖 37 个主歌曲条目。单独按下并松开 Shift 才打开该曲目的 HTTP(S) 来源；方向键、Tab 等组合、换歌和进入确认均取消跳转。没有打开任何测试网站。Unity 会把 JSON 的 null 嵌套对象读成空实例，因此显示前同时检查来源名和网址，普通曲及 Shatter 不会因空来源打断绘制。

W 目录新增 **Boundary Shatter**，保留原版 21 条顺序；All Songs 和普通曲包排除这些条目。五次 Tab 不再改变目录；Shatter 内的 W 可以重新打开曲包选择器，避免进入后无法离开。Tab／Shift＋Tab 改为正反向横向滑动四页（基本信息、能力分布、定数、EX／Combo／Rating），数字 1～4 直接选页。缓动按原件每 60 Hz 步长 lerp .2 换算。

### 能力页数字列专项核对

用户指出能力页应为 **名称 → 横条 → 数字**，初版把 `sp_font_techstat` 的 (13,11) 原点遗漏，数值落到了可见窗口外。现已补偿原点，使用原件小数字字库，并对 UTF／FINALE 13 捕获实际 mesh，逐项检查五组数字的全部 15 个字形均位于右侧可视列。数值不因换页变成横条；数字使用当前值，条形仍按原件平滑追踪。

五／六行也依据原版 `global.gimmick_stat` 的计算结果，而非设置开关：权重为零时五行、间隔 8；正值才显示 GIMMICK 第六行、间隔 7。能力值按原版 `GetSongStats`、原始 `.stats/.vmv` 和音乐长度预计算，不在滚动时读盘。四份原件含非有限 averageDensity，已将这些字段的显示输入归零并逐项记录于 `Research/Phase02J/menu-stats-invalid.json`，不把非有限值传入画布。

### 普通游玩收入与保存

Points／Battery 使用原版普通结算基础公式、时长因子、FC／AC／AC+ 和 Boost 比率；同一局只发放一次。默认容量按原件起始值 10,000／1,000；旧档已有更高余额原样保留，并保留相应容量。余额、容量及新增 EX 最佳分数据均随本地存档保存，选曲底栏直接显示当前钱包。审查 Autoplay 与未完整演出的音符试玩继续不发放货币；Soundscan、每日和辅助倍率等额外加成、容量解锁及货币消耗待后续。

实际 Unity 的真实 Wavetapper 内存结算获得 545 Points／121 Battery；重复计算不重复领取，生产存档写入／替换测试文件后可读回两种余额及备份。测试仅写 Validation 下的探针存档，没有改写玩家存档。754 项专项、756,728 项完整目录／IC 检查通过；实际画面见 `Validation/UnityRender/menu-chrome-*.png`，收入检查见 `menu-wallet-result.txt`。更新后的选曲页另长按上下各 20 秒，共切换 564 次，无超过 100 ms 的采样帧；详见 `menu-perf-chrome-*.json`。完整布局仍供用户复核，本批未重新构建 Linux 包。

### 持续选曲与结算退出

2026-12-10 修正持续长按选曲的资源开销。歌曲卡片不再在 OnGUI 中读入整张高清 PNG；`Tools/import_menu_cards.py` 按原有卡片 UV 裁切与像素中心生成 155×19 小条，224 张合计约 2.52 MiB 解码纹理。右侧海报及进歌／结算仍用完整原图，使用 Unity 异步纹理解码，并按约 64 MiB 的 CPU＋GPU 图像预算回收。连续滚动期间停止谱面／试听预备，松开后重新等待稳定选择；先处理方向键，再检查预备期限，避免慢帧加载即将被跳过的歌曲。标题换行缓存、难度着色数组复用减少每帧垃圾。

实际 Unity 6000.6.9f1 长按 Down／Up 各 20 秒，分别选曲 280／282 次，涵盖整表循环。平均采样帧约 5.47／5.37 ms，最大约 40.05／56.17 ms，均没有超过 100 ms 的帧；前后半段均值保持稳定。记录 `Validation/UnityRender/menu-perf-optimized-verified-*.json`。这是 Editor 实际输入和绘制测试，不是独立 Player 帧率保证。早期探针受编辑器焦点影响，旧路径上翻记录到 264.7 ms，但不将不同输入完整度的报告当作严格 A/B 性能倍率。

结算退出依据 `o_2023results.Step` 和 `o_transition_diamond` 的 Create／Draw GUI／Alarm／Step：确认时停止结算音乐并播放开始音效，白色菱形固定 45°，用 60 帧 EaseOutQuad 等比扩大 1→320；1 秒时在白幕下切回选曲，再按每帧 alpha -= .05 揭幕。Enter／Esc 使用此转场，R 保留快捷重试；退出期间阻止重复操作。相关源码摘录保留在 `Docs/Research/Phase02J`，7304 项转场检查通过。实际捕获记录另见 `results-exit-result.txt`。本次没有重新构建 Linux 包，结算完整布局仍待用户复核。

### 结算页审查修正

**布局仍待复核，不记为已通过。** 用户先指出 Stage Preview 偏下、No Class 边界不同，随后用含下伸字形的原版称号截图确认：额外上移导致复刻高一个像素。因此已撤掉预览标签特判，所有称号统一恢复原版 y=13 的绘制基线；Class 与称号底图先画，随后由原版窗口贴图覆盖外沿。输入检查／截图成功不等于视觉验收。

结算打光按 `o_2023results.Create` 的音乐回调接入：前奏结束切换循环音乐，同时播放 `sfx_songsel_beginsong`，调用原版 `flash_screen(1, white, 80)` 对应的全屏白闪，EaseOutQuint 在 80/60 秒内消退。每次结算触发一次；新结算重置。实际 Unity 已捕获纯白起始、消退中和清除后的画面（`mesh-results-flash-*.png`），自然音乐回调及单次触发检查记录在 `results-flash-result.txt`。

依据用户五张原版／复刻截图及 `obj_resultsJudges`、`o_2023res_*` 原件，修正 Shift 展开上方判定、Tab 切换下方 Rating／EX Rating／Mean／Std Dev，两者互不改动。下方可点击区域限于统计窗；移除全屏任意鼠标松开切页。已修正歌名／作者／称号基线、难度条对应帧、零分灰色 E、原版 Tab 键帽、收益原值／加成图标／最终值、血条贴图与颜色，以及个人资料栏的原版图形和评级数字字库。

个人资料显示本地 `playerName/profileTitle/highestClass/rating`，旧存档安全默认 Player／Initiate／No Class／0.000。特殊谱面试玩标识移到称号栏，避免覆盖歌名区；没有复制截图中原版账号的用户名、称号或分数。完整称号选择／解锁、成长系统和原版存档导入仍未接入。

实际 Unity 捕获正常、Shift、Shift+Tab、仅 Tab 四种组合，检查记录 `Validation/UnityRender/results-ui-result.txt`，图片 `mesh-results-*.png`；85 项显示与存档迁移检查通过。本次仍未重导出 Player。

目录右侧四页统计与翻页动画本批已补齐；确认页上部布局仍需继续对照。原版全部页面尚未逐帧验收。完整 IC 代理合成、FX、Boss、视频和脚本回调尚未接入；253 张特殊谱面继续保持独立试玩成绩，不能当作全部 gimmick 还原。成长／解锁、完整 Profile 与网络功能仍按 roadmap 后续阶段推进。
