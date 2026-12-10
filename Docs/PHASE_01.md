# Phase 01 审查说明

交付状态：基础游玩候审工程。已经通过 C# 编译与核心逻辑检查；**用户用 Wavetapper / FINALE 完成了下方审查步骤 1～5，报告全部通过；Linux 构建成功，用户确认第 6 项独立运行验收通过**。运行和 Linux 构建步骤见工程根目录 README。

## 这次还原了什么内容

| 内容 | 本阶段实现 |
| --- | --- |
| 原版谱面 | 从 `.vsb` 读取原始音符类型、轨道、毫秒时间、长条结束时间与 BPM 事件；转换成随工程交付的 JSON |
| 原版资源 | 从 `data.win` 只读提取原始 Ogg 音乐、曲绘、Chip/Bumper/Hold 贴图、判定文字和标题背景；曲绘经解码还原原始尺寸与透明边距 |
| 基础玩法 | 四轨 Chip、相邻两轨 Bumper（包括中间 Bumper）、Hold 头尾、连击、判定反馈、原版打击音效 |
| 可操作流程 | 标题 → 选曲 → 难度/流速/镜像/Autoplay 确认 → 游玩 → 结算 → 重试/返回选曲 |
| 时间与输入 | 按 DSP 时间预约音乐播放，谱面沿同一时钟运行；物理键读取；暂停冻结谱面时间，恢复后重建时钟基准；失焦自动暂停 |
| 基础设置 | 改键、音乐音量、判定偏移、流速、镜像、Autoplay、全屏切换 |
| 本地记录 | 独立的本阶段 JSON 配置与最高分；备份及替换写入；Autoplay 不写成绩 |

本阶段从原版移植的是资源、谱面数据与基础交互。**标题、选曲和结算界面布局是阶段性实现，不是已完成的像素级还原。**

## 可选歌曲

| 歌曲 | 艺术家（原版条目） | 已导入难度 |
| --- | --- | --- |
| Acolyte | Stelli | OPENING / MIDDLE / FINALE / ENCORE |
| Wavetapper | Frums | OPENING / MIDDLE / FINALE |
| FULi AUTO SHOOTER | MYUKKE. | OPENING / MIDDLE / FINALE |
| Macropolis | MYUKKE. | OPENING / FINALE |

歌曲名称和艺术家以 `Assets/StreamingAssets/Vivid/catalog.json` 的原版字段为准。Macropolis 的 MIDDLE 检测到未知第 4 类音符，当前明确排除；没有改型或静默丢弃。所有导入源谱面和提取音乐均记录 SHA-256。

## 仍有的差异

- 判定窗口暂为 A-CRITICAL ±25 ms、CRITICAL ±50 ms、GREAT ±100 ms、GOOD ±150 ms。尚未验证为原版值。
- 分数上限暂为 1,010,000，权重为本阶段规则；Hold 只计头尾，**未还原原版长条中间计分/计数规则**。成绩和连击数不能用于与原版直接比较。
- 输入在 Update 中读取，尚未改成按输入事件时间戳判定；低帧率手动判定仍可能受帧边界影响。30/60/240 Hz 测试验证的是核心推进和自动演奏，不代表输入延迟已测定。
- 原版全部曲库、精确字体/布局、歌曲预览、完整设置、解锁/经济、挑战槽、特殊谱面和演出、剧情、联机及平台服务尚未实现。
- 暂时允许直接游玩本批谱面以供审查；未声称复原原版解锁条件。
- 设置里正偏移表示判定时使用 `音频经过时间 + offset`，即相对同一音符时间更早的物理输入会匹配。这个符号约定尚未与原版设置对照。

## 已执行验证

- 核心检查：208 项断言通过。覆盖 12 张真实谱面在 30/60/240 Hz 的自动演奏、全部漏键后的清理、镜像保持计数、Bumper 覆盖及冲突、Hold 提前松开和判定边界。
- 运行时代码：引用本机 Unity 6000.6.9f1 与 Input System 程序集，独立 C# 编译通过。
- Linux 构建菜单：引用 Unity Editor 程序集，独立 C# 编译通过。
- 原版美术解码后进行过图片抽查；没有 Unity 运行画面的截图。
- Unity 原工程检查遇到编辑器占用；独立检查副本启动遇到授权 IPC 连接失败，退出码 199。当时未生成 Linux Player，后续已由用户在本机成功构建。
- 用户反馈：已在本机通过审查步骤 1～5，采用 Wavetapper / FINALE，而非建议的 Acolyte / OPENING。此结果是用户实测反馈，非助手运行记录。
- 用户关闭 Editor 后再次尝试批量构建：工程占用问题已解除；本地 IPC 连接仍返回 `Operation not permitted`，Unity 启动退出码 199，未进入项目编译。这是助手隔离执行环境中的历史失败；随后用户在正常桌面终端执行脚本成功。当前 `Builds/phase01-build.log` 已是成功构建日志。

用户另行报告 Unity Editor UI 崩溃，猜测与中文有关；根因未确认，不将该猜测标为游戏缺陷或已修复问题。

检查记录在 `Validation/checks.log`，原始编辑器启动日志在 `Validation/unity-editor-attempt.log`。这些证据不替代编辑器实际运行验收。

## Linux 构建确认

构建日志显示 `Build Finished, Result: Success`、`REVIEW_BUILD_SUCCESS` 及 Unity 退出码 0。已核对 x86_64 可执行文件及执行权限、UnityPlayer.so、游戏程序集和启动入口；42 个 StreamingAssets 内容文件与工程源文件 SHA-256 一致，包含 4 首歌、12 张谱面。尚未在助手环境启动 Player，用户随后确认独立运行测试通过。

直接运行：

```bash
/home/azurite-theorem/vividstasis/visionstarchasers/Builds/Phase01-Linux/visionstarchasers.x86_64
```

## 建议审查顺序

1. 在 Unity Play 中用 Acolyte / OPENING 检查声音、四轨键位、Hold 和音乐同步。
2. 暂停 5 秒再续播；确认音乐和谱面同时继续，重新开始不会沿用上一局状态。
3. 开启 Autoplay 完成一首；确认能进入结算并注明不保存成绩。
4. 关闭 Autoplay，完成一首再重启 Play；检查本地最高分保留。
5. 在歌曲确认页开镜像，检查 Chip、Hold 和左右 Bumper 一同翻转。
6. 从编辑器菜单构建 Linux 并运行。若失败，构建日志在 `Builds/phase01-build.log`。

审查反馈优先记录歌曲/难度、发生位置、具体操作和表现；下一阶段首先处理影响本阶段游玩的缺陷，再扩大还原范围。
