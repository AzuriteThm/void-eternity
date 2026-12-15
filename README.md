# void/eternity

基于 Unity 的 vivid/stasis 非官方复刻工程，当前准备发布的版本为 **0.1.0-alpha.3**。项目仍在开发，尚未完整还原原版全部页面、剧情、成长系统和特殊演出。

## 仓库范围与许可

本仓库包含 VE 的 Unity 工程源码、设置、工具与开发说明。VE 自有代码采用 [MIT](LICENSE)；第三方代码保留各自许可，详见 [第三方声明](THIRD_PARTY_NOTICES.md)。

原版音乐、谱面、曲绘、字体、贴图和其它游戏内容不属于 VE 的 MIT 授权范围。源码仓库不提交原版安装文件、本地提取资源或反编译资料。发行包中原版内容的使用范围以相关权利人的授权为准，不随源码许可证重新授权。本项目不是原版作者或发行方的官方产品。

## 当前功能

- 实际资源加载进度、原版光敏提示、片头／制作组字幕、循环视频标题与初始主菜单；菜单可进入现有选曲和设置。
- 四轨游玩、Chip／Bumper／Hold、Timing Bumper、地雷、判定、暂停和重试。
- 歌曲目录、收藏、排序、难度范围选择、确认选项及本地成绩；原始动态曲绘在选曲与确认中循环播放。
- 原版曲包卡片选择页、FC／AC／总分统计；Boundary Shatter 紧接 Favorites，Shatter 选曲采用黑色背景。
- 四页歌曲信息及滑动切换。
- 普通结算、死亡转场、Points／Battery 收益与本地钱包保存。
- Song Shop：55 首歌曲、25 套立绘、Daily 折扣购买；余额／前置条件检查和购买存档。
- Soundscan：地图／路线／Gate、票券／奖牌、Arcade 与独立奖励解锁；两层动态背景，Shatter 长曲名滚动。见 [阶段 03B](Docs/PHASE_03B.md)。
- 快捷验证：设置中的 `DEVELOPER OPTIONS` 默认关闭；开启后在 Soundscan 地图／路线页每按一次 Tab 推进 500 EP、跨 Gate 并发放真实奖励。普通／Soundscan 游玩入场过场中，1.5 秒内连按三次 Tab 会以全 A-CRIT 理论值直达结算，不新建或更新成绩，正常发奖及保存；下一局恢复正常成绩保存。过长地图名同样支持滚动。
- Soundscan 路线卡片新增独立滚动曲名栏和游玩样式的彩色等级方框；固定黑／白两圈边框，选中只改变内部曲绘明暗。带 Unlock／Purchase 遮罩的曲目在列表中按 Enter 不进入选项。
- 统一 320×180 逻辑像素 UI，同时保留大曲绘的高清采样。
- 接入 Infinity/Creating 的部分游玩核心、时间轴、NoteMotion 与背景粒子。

当前本地内容导入覆盖 724 张谱面。特殊谱面中仍有只实现音符机制的试玩；完整代理合成、Boss、视频和脚本回调尚未完成。商店已接入 Points 消耗与歌曲购买解锁；完整 Class／Rating 成长、其他解锁、剧情和网络功能仍待开发。新旧档统一按实际购买记录开放商店曲，配置版本 8 取消旧档的全曲审查绕过，保留余额、购买记录与成绩；Soundscan 奖励曲按地图进度开放。未购买／未解锁的曲目仍显示在原列表中，以暗色遮罩和对应解锁提示标记，解锁后可直接游玩。

## 打开源码工程

1. 安装 **Unity 6000.6.9f1**，以 `ProjectSettings/ProjectVersion.txt` 为准。
2. 在 Unity Hub 添加仓库根目录，等待 Package Manager 根据 `Packages/manifest.json` 和锁文件恢复依赖。
3. 打开 `Assets/Scenes/SampleScene.unity`，Game 视图使用 16:9。
4. 只有完成下面的本地内容准备后，才能点击 Play 正常游玩。

### 本地内容准备的现状

**干净克隆目前不能直接游玩，也尚未提供一键资源导入流程。** 运行时需要本地的 `Assets/StreamingAssets/Vivid/`；该目录被 Git 忽略。

已有开发工作区需要补充执行 `python Tools/import_animated_jackets.py` 与 `python Tools/import_soundscan.py`，生成动态曲绘和 Soundscan 元数据；已有原始图片帧会直接复用。新环境需要自行准备具有相应使用权限的原版内容及本地提取数据。当前工具约定原版目录位于仓库同级的 `origin/vividstasis/`，其中包括 `data.win`、`song_information.bin`、`artists.vsd` 与 `Charts/` 等文件。

`Tools/import_original.py` 及后续导入器还依赖本地 `Docs/Research/Phase02I`、`Phase02J` 中的元数据研究文件；这些反编译资料不随仓库分发。只复制 `data.win` 或直接运行导入命令不足以完成新环境准备。开发者工具 `Tools/LocalGmlInspect` 目前还含本机工具路径，需要自行配置，不能视为通用安装器。

资源导入工具使用 Python、Pillow 与 C 编译器；反编译研究工具另外使用 .NET 和外部工具。普通玩家使用已构建发行包不需要安装这些开发依赖。后续将整理可从用户自备副本重建数据的独立流程。

## 操作

| 场景 | 操作 |
| --- | --- |
| 开屏 | Enter 一次跳到标题（加载未完成时排队）；其它键逐段跳过；标题页任意键进入主菜单 |
| 主菜单 | 上下循环；滚轮滚动；鼠标悬停／点击；Enter 确认；Esc 返回标题 |
| Shop | 左右／Tab 切页，上下／滚轮选商品；Enter 购买或游玩已购歌曲；Esc 返回 |
| 选曲 | 上下选歌；左右换难度；Shift＋左右扩展难度范围 |
| 曲包选择 | W 打开；上下／滚轮移动；Enter 或再次点击确认；Esc 取消 |
| 目录 | E 收藏；S 排序／长按筛选；D 反序 |
| 歌曲详情 | Tab／Shift＋Tab 翻页；数字 1～4 选页 |
| 联动来源 | 单独按下并松开 Shift 打开对应来源；组合操作取消跳转 |
| 确认 | 上下选项，左右调整；流速 Shift 微调；Enter 开始，Esc 返回 |
| 游玩 | 默认 E／F／J／I；Esc 暂停；F11 全屏 |
| 结算 | Shift 判定详情；Tab 切统计；Enter／Esc 返回；R 重试 |

确认页 F8 为开发审查 Autoplay，不保存成绩，也不发放货币。未完整演出的音符试玩使用独立成绩键，不发放普通游玩货币。

## 构建与运行

先完成本地内容准备，再安装目标平台所需的 Unity Build Support。编辑器菜单 `Void Eternity` 提供 Windows 和 Linux 构建入口。

Windows 快速测试打包（自动查找本工程的 Unity 版本；编辑器开着时停止播放并复用编辑器）：

```powershell
powershell -ExecutionPolicy Bypass -File "D:\vividstasis\void-eternity\Tools\Build-WindowsQuick.ps1"
```

输出为 `Builds/Phase02J-Windows/void-eternity.exe`。构建会检查原生滤镜着色器，失败时返回错误，不将损坏的构建报告为成功。其他机器也可从工程目录运行相对路径 `Tools/Build-WindowsQuick.ps1`，或用 `-Editor` 指定 Unity.exe。

Linux 命令行：

```bash
UNITY_EDITOR=/你的/Unity/Editor/Unity bash Tools/build_linux.sh
```

发行构建使用编辑器 `Void Eternity / Build Publish Release`，输出到 `Builds/Release-0.1.0-alpha.3-Windows/` 和 `Builds/Release-0.1.0-alpha.3-Linux/`。`python Tools/package_release.py` 验证资源并生成 `Deliveries/0.1.0-alpha.3/` 下的 Windows ZIP、Linux tar.gz、校验和与发行说明，不覆盖旧版文件。普通审查脚本仍输出到 `Builds/Phase02J-Windows/` 和 `Builds/Phase02J-Linux/`。运行 Windows 包的 `void-eternity.exe`；Linux 包解压后执行：

```bash
chmod +x void-eternity.x86_64
./void-eternity.x86_64
```

保留可执行文件旁的 `_Data`、UnityPlayer 和其它运行库。完整发行包已带所需内容时不需要原版安装目录。源码仓库、生成缓存及本地构建包分开管理。

## 开发与贡献

- VE 运行时与编辑器代码：`Assets/Vision/`。
- 画布和背景 Shader：`Assets/Resources/`。
- 依赖和工程设置：`Packages/`、`ProjectSettings/`。
- 导入、检查和构建工具：`Tools/`。
- Infinity/Creating 上游引用：[ThirdParty/UPSTREAM.md](ThirdParty/UPSTREAM.md)；完整上游工程不重复分发。
- [路线图](Docs/ROADMAP.md)、[当前阶段](Docs/PHASE_03A.md)、[问题记录](Docs/BUGS.md)。
- [开屏与初始菜单](Docs/BOOT_MENU.md)、[Shop 首版](Docs/PHASE_03A.md)：导入方式、实际 Unity 检查和待补入口。

阶段文档是开发记录，其中指向 `Docs/Research`、`Validation`、本地截图和历史构建的链接可能只在开发工作区可用。源码编译、数学测试、实际 Unity 检查和用户视觉验收是不同检查范围，不能互相替代。

提交问题时请注明版本、系统、歌曲／难度、复现步骤与相关日志。提交代码时保留 Unity `.meta`，不要提交原版资源、反编译产物、个人存档、凭据、缓存或构建目录。公开源码中的引用和第三方归属仍应逐项保留。

## 致谢

Infinity/Creating：Bingshuang412（冰霜），MIT；上游仓库为 https://github.com/Frollsy/infinity-creating ，完整许可副本在 `Assets/StreamingAssets/Notices/`。原版游戏及各歌曲、美术和字体归相应创作者与权利人所有。
