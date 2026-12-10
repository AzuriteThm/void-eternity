# Phase 02F — 合并验收：显示选项、普通场景背景与 glow

本版包含 02E 的全部改动，用户无需单独验收或先安装 02E。累积更新包覆盖在已阶段性通过的 02D.2 上即可；当前工作区已直接更新到 02F。完整逐帧验收继续按用户要求留到还原结束后。

## 本轮新增

- 普通场景的环境粒子：沿用原版四帧 9×9 菱形素材；普通场景默认为白色，每 1/30 秒发射，速度范围 ±1.5、每秒移动按 60 倍速度计算，透明度在两秒内衰减。暂停冻结时间，重试清空，跨越较长时间时只重建仍可见的两秒历史。随机样式采用可复现的独立随机序列，不宣称与原版某一局的随机序列逐点相同。
- 曲绘背景使用原版 (-50,-50,420,268) 裁剪和双线性采样，与粒子进行 destination-color/one 混合，再施加原场景 1.6 倍对比度、1 倍亮度。移除此前固定 12% 透明度的临时曲绘底图。
- 接入普通背景的五级 glow：沿用原版 Fibonacci disk 的 36 次采样、旋转矩阵、径向权重、五个正负半径及 0.5 叠加强度。它作用于背景，保留上方音符、按键反馈和 HUD 的清晰度。原版普通场景最上层 141 半径那组 glow 被房间初始化为零，本版不额外给前景加光晕。
- 背景有独立的 320×180 渲染表面；按原版 gamma 数值进行混合和 glow，显示时处理本 Unity 工程的 Linear 色彩空间。背景处理放在 GUI 裁剪组之前，结束后恢复渲染目标、完整 viewport 和色彩写入状态；沿用已修复的窗口缩放及居中。
- 补上原版 `sp_holdnote_overlay`。已按下的长条位于遮罩下，待判定音符和 Bumper 位于其上；保留提前松手后的半透明残段、Bumper 在长条上方和暂停恢复保护。
- Display Options 增加 Background 子页，提供 Gameplay Glow 和四档环境粒子设置；判定打击特效开关继续独立。配置升级到版本 5，保留 02E 的顶部数字模式、光柱透明度、视觉偏移，以及既有键位、校准和成绩。

合并的 02E 内容：Combo 按可见字形居中，七种顶部数字（关闭、Combo、EX、累计分、可达最高分、Accuracy、X-Accuracy），FC/AC 标记开关、光柱透明度和独立视觉偏移。

## 检查范围

2426 项托管断言、运行时及编辑器源码编译、原版资源检查通过。新增背景检查覆盖 30/60/240 Hz 状态一致性、暂停、重试、长时间跳帧、停止/恢复发射、粒子 alpha 合成、曲绘混合及原始参数核对；配置迁移包括 4→5 和已保存的显示偏好。

另在离屏 GLES 上执行生产 `NativeGlowKernel.cginc`，与本地原件的 GLSL 作逐像素比较，并执行生产显示函数的合成及关闭路径。原生 320×180 测试包含脉冲、彩色纹理、边缘及纯黑样例，共 1,612,800 个像素对照；glow 核心最大误差为 0/255。此项无需 Unity Editor，也不会打开用户桌面窗口。对照时两边统一使用桌面 float 精度。它验证 GPU 核心与合成算术，不能替代 Unity Player 的完整渲染、性能或逐帧验收。

原版证据见 `Research/native_background.json`、`Research/optimized_glow_256.asm`、`Research/optimized_glow.asm`、`Research/background_particles.asm`、`Research/hold_overlay.asm` 和提取的 GLSL。`Tools/import_background.py` 可重新记录房间层次、滤镜及五级半径；`Tools/check_background_gpu.py` 可重新执行 GPU 检查。

特殊演出的动态参数、其他背景/皮肤、前景非零 glow、额外 Combo 粒子以及其余辅助显示仍在后续范围；主菜单、选曲、确认、结算和全量曲库继续按阶段 02 推进。本版没有执行 Scarlet Death 的演出事件。

## 一起验收

```bash
bash /home/azurite-theorem/vividstasis/visionstarchasers/Tools/build_linux.sh
```

本执行环境尝试构建仍退出 199，未生成新 Player；记录见 `Validation/build-phase02f-attempt.log`。

输出为 `Builds/Phase02F-Linux/visionstarchasers.x86_64`，旧 Player 保留。建议这批一起看 Combo 居中与顶部模式、背景粒子/glow 开关、连续暂停恢复、重试，以及长条松手与 Bumper 交叠。此处先做可玩与观感检查，精细逐帧留到最终验收。
