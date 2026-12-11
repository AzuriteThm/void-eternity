# void/eternity 0.1.0-alpha.3

2026-12-11，Windows / Linux x86_64 发布用文件。

本版增加 Soundscan 地图、路线／Gate、EP 奖励、票券／奖牌、Arcade 及其独立解锁关联；长 Shatter 曲名选中后滚动。Soundscan 背景包含动态方块与半透明波纹条纹。启动 Enter 一键到标题、曲包渐暗和动态曲绘继续保留。

## 文件与运行

- Windows：`void-eternity-0.1.0-alpha.3-windows-x86_64.zip`，完整解压后运行 `void-eternity.exe`。
- Linux：`void-eternity-0.1.0-alpha.3-linux-x86_64.tar.gz`，完整解压后运行 `./run.sh`。
- 保留同目录 `_Data` 与运行库；玩家无需 Unity Editor。校验值见同目录 `SHA256SUMS.txt`。

Soundscan：上下选地图／难度，左右选路线，Enter 确认／开始，Shift 重选或绕过 Gate，Esc 返回；Arcade 的 H 为治疗。普通游玩 E/F/J/I，Esc 暂停，F11 全屏。

## 验证与范围

Soundscan 795 项逻辑检查、33 项实际 Unity 检查及 724 张谱面回归通过。生产背景在六个时刻与原件两层 DXBC 整帧对照，最大颜色误差 2/255。Windows／Linux 构建、资源和压缩包校验单独执行记录；编辑器测试不等同于 Linux 桌面实机验收。

主线解锁继续 P4；Profile 称号装备、剧情相关挑战入口、网络，以及特殊谱面完整脚本／Boss／视频尚未全部实现。Soundscan 奖励与曲库／Shop 关联已可游玩推进。详情见 `Docs/PHASE_03B.md`。

原版内容授权与 VE 源码许可分别适用；IC 署名 Bingshuang412，原始 MIT 版权及上游地址保留。旧版发行文件不覆盖。
