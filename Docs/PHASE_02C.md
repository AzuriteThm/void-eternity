# Phase 02C：判定反馈与 EFJI

本次接入原版判定外框、方块碎粒和菱形粒子，使普通 Bumper、Timing Bumper 及同帧和弦的反馈可逐项观察。用户已实测确认普通 Bumper 判定正常；特殊 Bumper 仍待结合本次视觉效果检查，未记为通过。

## 已实现

- 默认键位 **E / F / J / I**。配置版本升级到 2；版本 1 的旧默认 DFJK 自动迁移到 EFJI，其他自定义键位、设置和成绩保留。版本 2 中用户主动改回 DFJK 时不再迁移。Options 提供一键恢复 EFJI。
- 每次判定单独发出反馈事件，覆盖和弦、Hold 头/中间计分/尾部、漏键、地雷、镜像和自动演奏。渲染不再只依赖最后一次判定。
- 导入原版 `sp_noteparticle` 五帧与 `pt_diamonddust` 四帧。AC 与 CRITICAL 的碎粒保留各自原版贴图；外框和菱形按原版采用黄色（AC/CRITICAL）、绿色（GREAT）、青色（GOOD）、红色（FAILED）。
- 普通音符两侧发射碎粒；Bumper 增加中间发射点，菱形按左/中/右 Bumper 分别向左、两侧、向右喷射。镜像后相应翻转。
- 外框按原版 EaseOutExpo 扩张到普通半宽 15 / Bumper 半宽 27、半高 7；延迟 1/6 秒后淡出，总寿命 1/2 秒。方块按 alpha -4.8/s、缩放 -9.6/s 衰减，菱形按 alpha -3.2/s 衰减。
- Hold 中间计分只发菱形，不重复生成头部外框；早松尾部生成 GOOD 外框，剩余中间计分仍按原规则处理。地雷避让不生成假击打粒子，踩中地雷仅生成红色外框，不播放普通打击音；这也修正了 02B 的地雷声音偏差。
- 暂停使用冻结的谱面时间；重试清除旧效果；粒子与外框有容量上限。Options 可关闭粒子，保留判定外框。

证据在 `Research/hit_feedback.asm`、`Research/handle_judgement.asm`、`Research/special_note_judgement.asm` 与 `Research/pressed_holds.asm`。源脚本给出的每帧运动参数是 `delta_s * 240`，本次以谱面时间计算轨迹；随机序列、阶段性游玩区域的缩放及最终画面仍需与原版实机逐帧对照，不宣称视觉已完全一致。

## 验证与范围

**1173 项断言通过**：原有 1024 项玩法检查，加 149 项反馈/键位检查，覆盖和弦不丢反馈、普通/特殊 Bumper 判定颜色、镜像喷射方向、长条事件、地雷静音、延迟帧发射、30/60/240 Hz 生命周期、暂停/重试、容量上限和键位迁移。运行时与 Editor 构建代码引用本机 Unity 6000.6.9f1 程序集编译通过；14 份音频、44 张谱面与全部 PNG 检查通过。

本次曲库不变：13 个歌曲条目、44 张谱面、14 份音乐。Scarlet Death 仍是 **NOTE MECHANICS PREVIEW**，1354 条演出事件保留但尚未执行。全量曲库、完整界面、子帧输入时间戳与复杂重叠音符仲裁继续在阶段 02 推进。

已尝试 02C Linux 构建，仍因无法连接 Unity Licensing Client 退出 **199**，发生在项目导入之前，没有生成 02C Player。日志在 `Builds/phase02c-build.log`；视觉效果待本机试玩确认。

## 本机试玩

```bash
bash /home/azurite-theorem/vividstasis/visionstarchasers/Tools/build_linux.sh
```

新输出在 `Builds/Phase02C-Linux`，旧 Player 保留。建议用熟悉的 Wavetapper 查看普通判定外框和长条粒子，再切 Crimson Dance → BACKSTAGE 查看 Timing Bumper：同样偏早/偏晚命中时，普通 Bumper 保持 AC，Timing Bumper 的碎粒、外框会随实际判定变化。暂停应冻结粒子，重试不应残留旧粒子。Options 可检查 EFJI 或恢复默认键位。
