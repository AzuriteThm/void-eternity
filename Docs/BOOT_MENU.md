# 开屏与初始菜单

2026-12-11，补齐用户指定的阶段 02 开屏／主菜单入口。此项是阶段 02 主体视觉验收后的补全，不代表成长、剧情或网络模式已实现。

## 已接入

- 2024 基础启动流程：三帧厂牌片头、两段制作组字幕、原版 intro／loop 音频，随后淡入视频标题页。按一次 Enter（含小键盘）或鼠标左／右键，直接跳过光敏提示及剩余片头到标题；加载期间会记住这一次操作，必要资源完成后立即进入标题。其它普通键仍可逐段跳过。跳过操作不会同时触发标题的下一步。
- 标题页使用原始 `200_TITLEBGLOOP.mp4` 循环视频、`sp_bootnew_logo` 和原版任意键提示；左下显示 VE 自己的产品名与版本。按任意普通键／鼠标键进入主菜单，Esc 退出应用。
- 主菜单按原版 320×180 坐标绘制：当前按钮 `(24,90)`、150×25，其他按钮横坐标 18、纵向间距 29；按原始缓动滑入、淡入及滚动。按钮、双侧图标、字体、顶栏均沿用实际原件。
- 背景使用原版渐变与纹理先合成再扰动，主菜单参数独立于选曲：速度 `.026/.024`，幅度 `53/51`。方框使用实际 `sp_v4bg_rect`，每原始帧生成一个，1 秒扩大、1 秒缩小。颜色随循环变化，截图时刻不同会看到不同色相。
- 使用用户参考图对应的 Storyteller 高清立绘，以原版 `.166` 比例绘制；不将用户截图中的账号或 Rating 写入本地存档。Class／Rating 框位于 `(7,7)`，显示当前本地数据。
- 标题与菜单之间使用白色旋转展开过场；Rhythm Play／System Options 使用对应原版图形过场。方向键循环、滚轮限位、鼠标悬停／点击均可操作。
- Rhythm Play 接入现有选曲；选曲 Esc 返回主菜单，主菜单 Esc 返回视频标题。System Options 使用[原版设置页](OPTIONS.md)并返回主菜单。Profile 是本地数据只读摘要；Credits 提供实际归属说明。

## 内容与平台

运行 `python Tools/import_boot_menu.py` 从用户自备的原版副本导入；脚本还需要本机 FFmpeg，以生成 Linux 用的 VP8/WebM 副本。原 MP4 保留给 Windows；视频没有作为仓库源文件提交。音频／视频导入哈希留在本地 `Docs/Research/StartMenu/import-manifest.json`。

Linux 的视频分支选择依据 [Unity 6000.6 视频格式说明](https://docs.unity.com/en-us/engine/6000.6/manual/video/sources/file-compatibility)。本地 FFprobe 已核实 VP8、1280×720、30000/1001 fps、53.219 秒；这不替代 Linux Player 实机播放验收。

## 检查

- 2026-12-13：Unity 请求 `startup-skip` 的 24 项实际输入检查通过。覆盖加载中记住 Enter／小键盘 Enter／鼠标左右键请求，加载完成直达标题，光敏提示与三段片头分别单次跳过，以及松开后停留标题、玩家存档不变。结果位于 `Validation/ReleaseFeatures/startup-skip-result.txt`。
- `Validation/UnityRender/request-v2.txt` 写入 `boot-menu`，运行实际 Unity 的 `BootMenuRegression`。19 项检查通过：自然启动、真实 MP4 帧推进、跳过键隔离、键盘循环、滚轮、鼠标悬停／点击、设置、进选曲、返回，以及 `0.000` 的四个 0 实际像素一致、小数点与后继字形分离；捕获 11 个关键画面。
- 检查以临时内存档案运行，Rating 18.356 只用于对照截图，不调用玩家存档写入；结果见本地 `Validation/BootMenu/result.txt`。
- `Tools/check_boot_menu.py --reference-menu <原版主菜单截图>` 已通过：完整前三按钮与无遮挡顶栏共 14645 个原生像素 RGB 完全相同；Class／Rating 的 1805 个像素最大 RGB 误差 1/255。动态背景、视频和完整动画不纳入静态相等结论。
- `Tools/check_project.py --skip-core --skip-gameplay` 已通过普通菜单、共用背景、生产渲染器、724 谱面菜单流程与运行时／编辑器源码检查。修复原背景核对工具错误引用钱包测试文件的问题，改为独立 `MenuBackdropProbe`。

用户随后指出 `0.000` 第二个 0 多了一个角。核实为比例字体导入保留了小数点的水平透明留白，导致点向右偏 2 个原生像素并覆盖下一数字。`import_results_ui.py` 按原版 `font_add_sprite(...,43,true,1)` 去掉水平留白并保留原点，13 套字库统一重新生成；结算恢复原始 x=314 锚点，替代旧的一像素位置补偿，保持数字原位。该修复覆盖主菜单、选曲及结算的共用 Rating 字库。

修复后再次通过实际 Unity 选曲／确认／结算、Shift／Tab 独立切换和结算退出过场检查；旧、新结算 Rating 的高亮字形比较仅小数点两个像素发生变化（旧位消失、新位出现），其余数字保持原位。

## 继续补全

Worldcross、Course、Node Flowchart 和角色切换保留原版入口，尚未接入的功能显示 Coming soon。商店在 [阶段 03A](PHASE_03A.md)、Soundscan 在 [阶段 03B](PHASE_03B.md) 接入。详细 Rating 列表、完整 Profile 交互及其他解锁继续阶段 03；章节／通关后标题分支随剧情在后续接入。设置页现已替换为五分类原版布局，功能及平台限制见[设置页说明](OPTIONS.md)。

本次未更新公开发行包，Windows／Linux Player 新构建和完整逐帧验收均未进行。


0.1.0-alpha.2 补充：曲包页背景在半秒淡入／淡出中同步渐暗到 60%／恢复，进出 Boundary Shatter 时同步在黑底与彩色背景之间过渡。动态曲绘在当前选曲及确认的大曲绘上按原版选择器的 15 fps 时钟播放；原图标注的 25／30 fps 并不是该选择器的实际时钟。卡片条、商店及结算原代码明确使用第零帧，继续保留原件行为。

## 切换排序提示

按原版 `o_sortpopup` 补上短按 S（含 Shift+S 反向循环）和 D 正反排序切换的黑底提示与游标音效。提示位于逻辑坐标 `(10,84)`，表面大小 `187×12`，文字以局部 `(104,1)` 居中；文案使用 `Sort: Default / Title / Difficulty / Highscore / Artist / Version`，反向时插入 `Reverse`。连续切换直接替换旧提示并重新计时。

文字与黑底先绘制到同一张点采样表面，再按源码 `TweenEasyFade(4,0,0,90,EaseLinear)` 整体淡出：前 1.125 秒不透明，之后 0.375 秒淡出。弹出筛选面板确认采用原件行为，不额外创建排序提示。原始 Create／Draw／Alarm／CleanUp 保存在 `Research/SortPopup`。运行时与 Editor 编译通过。
