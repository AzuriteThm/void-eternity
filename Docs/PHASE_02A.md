# Phase 02A：普通音游规则与曲库扩展

第一阶段审查 1～6 已全部由用户确认通过，包括 Wavetapper / FINALE 的游玩测试及 Linux Player 独立运行。第一阶段工程和运行包保留在 Deliveries，原已通过的 Linux Player 保留在 Builds/Phase01-Linux。

本次为第二阶段的第一个可审查增量。源码编译和 758 项逻辑检查通过；**本次改动尚未经过 Unity 导入、Linux 构建和实际游玩验收**。完整的普通曲库、界面和设置对齐仍在第二阶段后续工作中。

## 这次还原了什么内容

| 内容 | 相对第一阶段的变化 |
| --- | --- |
| 原版普通模式判定 | 根据当前 data.win 的 cc_Create 与 note_rendering 代码，将普通 Chip/Bumper 窗口改为 ±35 / 70 / 110 / 150 ms，并处理外层 200 ms 区间 |
| 分数与 EX | 普通分数的每单位权重为 A-CRITICAL 1.01、CRITICAL 1、GREAT 0.75、GOOD 0.5、FAILED 0；EX 权重 3 / 2 / 1 / 0 / 0 |
| 连击与 FC | GOOD 保持原连击值，不增加也不清空；FAILED 清空。没有 FAILED 的完成结果保留 FC |
| 长条 | 加入原版中间计分单位；头部在 ±150 ms 内为 A-CRITICAL，尾部提前超过 150 ms 松开为 GOOD；松开后仍可重新按住取得剩余中间计分 |
| Macropolis / MIDDLE | 确认原版运行时跳过 file kind 4；保留 227 条原记录作为元数据，并按原版行为加载可玩部分，共 646 个计分单位 |
| 曲库 | 由 4 首、12 张扩展到 12 首、40 张；新增歌曲均使用对应原版音频、曲绘与谱面 |
| 选曲与记录 | 列表跟随选中歌曲滚动；显示实际计分单位数；新规则的最高分使用独立记录键，保留原有设置和第一阶段记录 |

### 普通 Chip/Bumper 的窗口

| 输入相对音符时间的误差 | 判定 |
| --- | --- |
| 绝对值 ≤35 ms | A-CRITICAL |
| 35～70 ms | CRITICAL |
| 70～110 ms | GREAT |
| 110～150 ms | GOOD |
| 提前超过 150 ms，至 200 ms | FAILED，并消费该音符 |
| 滞后超过 150 ms，至 200 ms | GOOD |
| 超过 200 ms | 不由此次按键命中；超时后清理 |

上述外层区间存在原版本身的早晚不对称，已按实际代码保留。特殊判定修饰器不在本次范围内。

### 长条中间计分

原版 LoadSong 在长条头部保存当前 BPM 所对应的间隔，长条途中 BPM 改变不会改变这根长条已保存的间隔。计算如下：

```text
interval_ms = 60000 / BPM_at_head
tick_count = floor(max(0, end_ms - start_ms - 150) / interval_ms)
total_units = head + tick_count + tail
```

中间计分发生在头部后第 1、2、3……个间隔处。按住时为 A-CRITICAL；未按住的中间单位保留 200 ms 恢复机会，超过后记 FAILED。提前松开造成的尾部 GOOD 只记录一次，剩余中间单位继续处理。

本批示例：Acolyte / OPENING 为 511 单位，Wavetapper / OPENING 为 417，Macropolis / OPENING 为 380，Macropolis / MIDDLE 为 646。

## 本次曲库

| 歌曲 | 可选谱面数 |
| --- | --- |
| Acolyte | 4 |
| Wavetapper | 3 |
| There | 3 |
| +ERABY+E CONNEC+10N | 4 |
| FULi AUTO SHOOTER | 3 |
| Spell Diver | 3 |
| ENERGY SYNERGY MATRIX | 4 |
| G e n g a o z o | 4 |
| The 89's Momentum | 3 |
| GOODRAGE | 4 |
| Crosshatch | 2 |
| Macropolis | 3 |

Crosshatch / OPENING 含本阶段读取器尚未接受的 BPM 事件，整张谱面明确排除，原因写入 import-report.json。未为了增加曲目数而忽略未知事件。

## 修正了什么，以及尚有的差异

- 修正第一阶段临时判定、GREAT/GOOD 分数权重、GOOD 断连，以及遗漏长条中间计分的问题。这些属于复刻版缺陷，不从旧版 BugFix 目录推断当前原版 bug。
- 未命中长条头部后，复刻版会继续处理后续中间单位，并确保尾部最终记一次 FAILED，以保证总计分数量闭合。原版未命中头部后的尾部清理路径需要进一步实机对照；暂不宣称这一细节完全一致，也不把疑点直接认定为原版 bug。
- 长条早松后重新按下的中间计分已实现；同轨重叠长条、同时出现的 Chip/Bumper、按住键穿过新长条头部等边缘行为还需逐项核对。
- 输入仍按 Update 帧读取，输入事件时间戳改造尚未进行。偏移设置沿用第一阶段的符号约定，仍待与原版统一。
- 分数公式已核对原版；显示时的小数取整、判定修饰器、Bomb/特殊 Bumper 等仍待后续核对。
- 选曲、确认和结算界面仍是阶段性布局。精确字体、美术布局、全量曲库及剧情/成长系统不属于本次已完成内容。

## 验证与原版证据

- 758 项核心断言通过，覆盖 40 张真实谱面在 30/60/240 Hz 下的自动演奏、漏键结束、镜像与计分数量，以及早晚判定边界、GOOD 连击、长条提前松开及重新按住。
- 运行时和构建菜单代码引用本机 Unity 6000.6.9f1 程序集编译通过。
- 12 首音乐的提取文件与原版音频字节的 SHA-256 一致；40 张转换谱面与读取源数据一致；全部 PNG 可解码。
- 原版字节码证据保存在 Research：cc_create.asm（判定表）、score_calculation.asm（计分）、handle_judgement.asm（GOOD 连击语义）、load_playable_song.asm（长条计数与 kind 4 分支）、pressed_holds.asm（长条中间计分与尾部）。可用 Tools/inspect_gml.py 对本地原件重新生成。
- 字节码格式参考来自 Underanalyzer 与 UndertaleModTool 的作者仓库；自编的只读检查器没有捆绑其实现代码。

## 构建与建议审查

无需打开 Editor，在本机正常桌面终端运行：

```bash
bash /home/azurite-theorem/vividstasis/visionstarchasers/Tools/build_linux.sh
```

成功后新版本位于独立目录，不覆盖第一阶段 Player：

```bash
/home/azurite-theorem/vividstasis/visionstarchasers/Builds/Phase02A-Linux/visionstarchasers.x86_64
```

建议依次测试：

1. 先用熟悉的 Wavetapper / FINALE 检查新判定与长条手感，完成后检查计数、分数、FC 状态。
2. 用 Autoplay 跑 Macropolis / MIDDLE，确认最大连击 646、分数 1,010,000，无卡住或残留对象。
3. 用 Acolyte / OPENING 观察长条中间增加计分；提前松开后再按住，检查 GOOD 与剩余中间单位。
4. 上下切换到新增歌曲，检查曲绘、音乐和难度；重复暂停/重试及镜像测试。
5. 退出并重新打开，确认设置保留，新规则成绩独立保存。
