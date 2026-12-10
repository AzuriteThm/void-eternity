# Phase 02B：Timing Bumper 与地雷

本次完成特殊音符的解析、运行时判定、显示、镜像、自动演奏和计分，并把 Scarlet Death 接到 Crimson Dance 的第四难度。当前是可供本机 Unity 导入、构建和试玩的工程；核心逻辑与源码编译通过，尚未实际游玩验收。

## 规则与证据

| 原版文件 kind | 类型 | 本次行为 |
| --- | --- | --- |
| 1 | 普通 Bumper | 相邻两键任选其一；±200 ms 内命中直接 A-CRITICAL，超时 FAILED。修正 02A 将其按 Chip 分档的错误 |
| 8 | Timing Bumper | 覆盖同样的两键；按 Chip 的 35/70/110/150 ms 窗口分档，保留原版 150～200 ms 外层早晚不对称 |
| 6 | 单轨地雷 | 对应键在音符时间前后 35 ms 内按住则 FAILED；避让成功 A-CRITICAL，计入分数、EX 和连击，避让不播放打击音 |
| 7 | 双轨地雷 | 两个对应键中的任意一个按住都会触发；两键都松开才算避让 |

这些编号是谱面文件编号，不能与 LoadSong 转换后的 LaneNote 运行时编号混用。证据在 `Research/load_playable_song.asm`（0x0280～0x096c）与 `Research/special_note_judgement.asm`（地雷 0x037c～0x0444；输入判定 0x1574～0x1bac）。默认判定窗口来自 `Research/cc_create.asm`。

实现以按住区间检测地雷，单帧跨过整个窗口也会结算；同帧四键一起进入判定，避免逐键 Tick 在窗口终点误判另一轨为避让成功。暂停冻结谱面时间，恢复时同步四键。输入仍在 Unity Update 采样；子帧输入时间戳改造、原版七条逻辑轨之间的完整冲突仲裁仍是后续差异，未宣称所有重叠组合均已一致。

## Scarlet Death 入口

选曲找到 **Crimson Dance (vivid/stasis Edit)**，切换第四难度后显示 **Scarlet Death / BACKSTAGE Lv.17**，作者 **lexycat**，BPM **210**。采用原版 `music_chart_scarlet` 和 `song_scarlet`，不是 Crimson Dance 的普通音乐与曲绘。原版映射证据在 `Research/scarlet_backstage_metadata.asm`。

原件 `Charts/crimson/ENCORE.vsb` 中包含 1156 个 Chip、67 个普通 Bumper、416 根 Hold、661 个 Timing Bumper、10 个单轨地雷；含长条中间单位后共 **3091** 个计分单位，与原件缓存的总数一致。另有 1 条 kind 4 记录，原版 LoadSong 跳过，本次继续保留该记录作为元数据。第四难度中的特殊 Bumper 没有降级成普通 Bumper。

**这张谱面标为 NOTE MECHANICS PREVIEW。** 原谱含 `obj_scarletdeath_gimmick` 的 **1354 条演出事件**，本次全部解析保留到 JSON，同时保留完整原始 `.vsb` 与 `.vmv`。当前不执行这些视觉与脚本事件，因此尚未完整还原 Scarlet Death 的演出、特殊结束或隐藏流程。选曲、确认、游玩与结算均明确显示范围；导入含演出事件的谱面需要显式开启此预览模式，未知事件仍报错，不能静默省略。普通模式分数使用 `rules-v3` 新成绩键，预览谱面另加 `notes-only` 后缀；旧成绩保留。

本次曲库为 **13 个歌曲条目、44 张谱面、14 份音乐**：02A 的 40 张谱面，加 Crimson Dance 的三个普通难度和 Scarlet Death / BACKSTAGE。

## 验证

- 1024 项核心断言通过，包括两种 Bumper 的窗口差别、两种地雷的键位覆盖、±35 ms 边界、提前按住/松开/重新按下、单帧跨窗、同时多键、与 Chip 同时出现、镜像、暂停恢复和重复结算。
- 44 张真实谱面在 30/60/240 Hz 下自动演奏完成，均为 1,010,000 分，计分数量与最大连击闭合；不输入时地雷成功避让、其余音符漏键后全部结束。
- 运行时和构建菜单引用本机 Unity 6000.6.9f1 程序集编译通过。
- 14 份音乐与原版音频字节的 SHA-256 一致；44 张转换谱面与源读取结果一致；1354 条演出事件保留；原始 `.vsb`/`.vmv` 一致；新增地雷和 Timing Bumper 原版贴图均存在且可解码。
- 已尝试批量 Linux 构建，Unity 因无法连接本机 Licensing Client 退出 **199**，发生在项目导入之前。本次没有生成 02B Player，实际游玩仍待本机执行。诊断保留在 `Builds/phase02b-build.log`。源码断言不代替实机验收。

复跑：`python3 Tools/check_project.py` 与 `python3 Tools/check_assets.py`。原件只读，没有修改 `origin`。

## 构建与试玩

使用工程的 Build Linux Review 菜单，或关闭占用该工程的 Editor 后在本机正常桌面终端运行：

```bash
bash /home/azurite-theorem/vividstasis/visionstarchasers/Tools/build_linux.sh
```

新输出目录为 `Builds/Phase02B-Linux`，保留 01/02A Player。检查建议：

1. Scarlet Death / BACKSTAGE 确认页检查曲名、曲绘、音乐、BPM 和预览范围提示。
2. Autoplay 跑完：最大连击 3091、1,010,000 分、地雷不播放避让打击音。
3. 手动故意提前或滞后命中 Timing Bumper，检查 CRITICAL/GREAT/GOOD；对比普通 Bumper 命中即 AC。
4. 地雷通过时不按键应为 AC；提前按住穿过地雷应为 FAILED 并断连；在窗口前松开应成功避让。
5. 开镜像重复地雷与 Timing Bumper 测试，再测试暂停/恢复和重试。
