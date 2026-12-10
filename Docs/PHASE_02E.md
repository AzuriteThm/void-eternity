# Phase 02E — 顶部数字与显示选项

用户已将 02D.2 视为阶段性通过，允许继续 roadmap；完整复刻结束后再集中逐帧验收。补充反馈“顶部 combo 数没有居中”在本版处理，阶段性通过记录见 `phase02d2-review.json`。

- 修正顶部 Combo 偏右：原版绘制使用 x=171，而当前移植字体已应用 Sprite 原点，两者叠加令可见数字偏右约 11 像素。改为按实际字形边界居中到原生画布 x=160，覆盖单个数字、多位数字和百分比；纵向弹动保留。其他 HUD 位图文字沿用原来的字宽对齐。
- 接入原版 Top Number Display 的七个模式：关闭、Combo、EX Score、Acc. Score、Max Score、Accuracy、X-Accuracy。EX 与累计分直接使用当前实际分值；Max Score 显示当前仍可达到的最高分；Accuracy 权重为 100/100/75/50/0，X-Accuracy 为 101/100/75/50/0 再除以 1.01。两种准确率无判定时均为 100.00%，每个计分单位纳入统计。
- 加入 FC/AC 标记开关。Autoplay 标记独立保留，FC/AC 隐藏或因判定失去时自动收拢位置。
- 加入原版 Lane Beam Opacity 0～100% 设置，默认 50%，绘制仍乘原版 0.25 系数；不改变按键反馈动画。
- 加入独立 Visual Offset，范围 ±300 ms。仅作用于音符位置，正值将音符向上移动；判定时钟、音乐、粒子、光柱与 HUD 时钟沿用原值。原有 Timing Offset 的行为继续保留。
- 配置升级至版本 4。旧“显示 Combo”开关迁移到关闭/Combo 模式，保留原有键位、流速、音量、校准和成绩；新增设置持久化并校验范围。

原版证据：`Research/Object_o_combodisplay_Other_12.asm`、`Research/score_calculation.asm`、`Research/handle_judgement.asm`、`Research/running_average.asm`、`Research/display_options.asm`。曲绘背景的原始绘制与混合调用保存在 `Research/Object_o_gameplay_jacketoverlay_Draw_0.asm`；完整背景混合、glow 与其余显示辅助还在后续范围，本版没有用近似效果冒充完成。

新增 82 项检查覆盖实际字体的 1～7 位数字/百分比可见边界、各种顶部数值、判定损失、配置迁移与托管 JSON 往返、视觉偏移和光柱透明度；原有回归、运行时和编辑器编译通过。按用户要求，逐帧视觉验收延后，新增画面仍未逐帧确认。

```bash
bash /home/azurite-theorem/vividstasis/visionstarchasers/Tools/build_linux.sh
```

本执行环境构建尝试仍退出 199，未生成本版 Player，记录见 `Validation/build-phase02e-attempt.log`。

新输出为 `Builds/Phase02E-Linux/visionstarchasers.x86_64`。Display Options 可切换顶部数字、FC/AC 标记、光柱透明度和视觉偏移；旧 Player 保留。
