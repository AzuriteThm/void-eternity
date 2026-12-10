# Phase 02D.2 — 按键光柱与长条松手修正

- 轨道按键反馈改用原版 `sp_pressindicator_iidxstyle` 两帧贴图，22×144、原点 (11,144)，左侧两轨蓝色、右侧两轨粉色，坐标 (126/149/172/195,144)。按下时全宽、从零高度在 0.0625 秒内 OutCubic 展开；按住保持；松开以 0.25 秒 OutCubic 缩小宽度。使用原版默认透明度 0.25×0.5。按实际按键状态驱动，空按也有反馈，判分和粒子开关不影响它。绘制顺序采用原版光柱 depth -360，在音符 depth -350 之后。
- 长条尾部可在提前松手时立即判分，但不再立即移除条身；按原版保留到实际尾端经过判定线且中间计分完成。松开后保持半透明，重新按住可恢复未过期的中间计分，不能重复判尾或让已松开的条身重新变亮。漏头后的条身同样为半透明。

证据保存在 `Research/press_indicator.asm`、`Research/press_indicator_setup.asm`、`Research/pressed_holds.asm`。新增 823 项针对长条生命周期和按键反馈的检查，包括 30/60/240 Hz、无中间计分的短长条、所有中间计分已结束的长条、尾端前 500/150/50/1 ms 松手、再次按住和暂停时间冻结。44 张谱面的原有判分回归和源码编译继续通过；保留 02D.1 的窗口矩阵修复与 EFJI 默认键位。

本机已有 entitlement 许可证文件，XML 可读取。使用其副本和可写的临时配置目录启动 Unity 后，终止原文仍是：

```text
Unable to connect to the Unity Licensing Client; aborting.
[ExitDontLaunchBugReporter] Exiting without the bug reporter. Application will exit with return code 199
```

这是本执行环境未能连接授权客户端的证据，不能据此判定许可证无效，也不是截图中的 401 续期报错。只保留必要诊断行；许可证、临时配置与原始授权日志未打包。本次尚未生成新 Player 或完成实际画面对照。

工作区源码已更新，本机编译命令仍为：

```bash
bash /home/azurite-theorem/vividstasis/visionstarchasers/Tools/build_linux.sh
```

输出：`Builds/Phase02D2-Linux/visionstarchasers.x86_64`。检查空按、持续按住、松开和快速重按时的光柱；长条临近尾端松手时应继续显示半透明残段，直到尾端经过判定线。
