# 阶段 05：IC 演出运行时

当前为可审查的 Unity 工程，阶段 05 尚未完成。接入依据为用户提供的 Infinity/Creating 源码与本地原件；作者署名、MIT 著作权文本及原件资源的独立权利保持不变。

## 当前接入

### 完整播放器接入（2026-12-13）

正常 `Begin → Intro → Playing → Finish` 已切换到 IC 的完整 Game、AppController、AudioClock、PlaySession、PlayfieldView、HUD、背景／特效相机及 ProxyCompositeView。114 份运行时源码整体保留在 `ICPlayer/Upstream`，通过独立命名空间与旧拆接版本隔离；插入点集中记录在 `Tools/vendor_ic_player.py`，额外的原版规则放在 `ICPlayer` 的宿主／Native partial 文件里。

VE 继续负责选曲、过场、暂停菜单、解密率、Soundscan、存档和奖励。游玩期间只将 IC 判定结果投影给这些界面与结算公式，不再 Tick VE 判定器。选曲入口直接传递一张确定的谱面，避免每次开始重新扫描整库；会话在进入过场前建好，三次 Tab 不会遇到尚未初始化的判定器。暂停期间不会重复领取上一帧的判定事件。

`Tools/import_ic_player_content.py` 将现有原版谱面转换为完整 VSC 音符、独立 VSM／演出 BPM 与 Native sidecar；长条使用原二进制谱面的已导入 tick 数／间隔。资源路径相对 StreamingAssets，IC 的 Content/Play、字体、Combo ASCII 编号与 HUD 资产别名在导入边界处理。项目使用与原 IC 相同的 Gamma 色彩空间，游玩采用 IC 的内置渲染管线；离开后恢复外层原管线。

本地独立基准项目位于 `Validation/ICBaseline`，其运行时／shader 源码与用户提供的 IC 逐文件相同，记录原始哈希。`Validation/ICBaselineEvidence` 保存四个原 IC 相机画面。这些是 OnGUI 代理合成前的原相机表面，不能当作最终整屏的逐像素对拍。

验证：`Tools/check_whole_ic.py` 对 724 张谱面、997,251 个计分单位执行 IC 自己的判定器，4,351 项完整谱面／理论值／镜像／结果接口检查通过。新的 Unity `whole-ic` 请求使用正常入口，检查新旧皮同屏、HUD 淡出、暂停时钟与存档保护，并保存过场、暂停、相机和整屏画面。Soundscan 的 162 项实际 Unity 检查已在新会话入口下通过，包括 MVURBD 与三次 Tab 的奖励／不写成绩规则。

最新截图中的过场／暂停裁切来自 IC 内置相机与 VE 界面共享投影状态。PixelCanvas 改为独立的 GPU 投影，实际整屏截图已确认过场完整、暂停条居中；回归额外读取暂停条中央的实际 GPU 像素，避免只检查提交坐标。游玩保留独立的 backbuffer 相机，离屏代理开启时不再出现 Unity 的 `No cameras rendering` 提示。两条绘制路径均已删除 `STAGE PREVIEW` 字样，演出试玩的成绩／奖励隔离规则保留。

新的 `whole-ic` 对 15 个实际游玩时点检查通过，其中包含 STARGAZERS 交接、Unraveling 与 RAM 的代理合成。证据位于 `Validation/WholeIC`，包含 `opening-screen.png`、`pause-screen.png` 与各时点的整屏截图。PixelCanvas 的 33 项实际 Unity D3D12 检查及 1／2／3／4／6／12 倍离屏 shader 检查通过。

下方描述的是拆接阶段的模块与历史检查；它们的数量不代表新链路或所有原版演出已完成验收。IC 本身缺少的原版房间、剧情、视频和特殊对象仍需补齐，阶段 05 仍未完成。

### 拆接阶段记录（历史）

- 724 张谱面的命名时间线、音符运动与原版演出独立 BPM；stop-motion 的演出 BPM 与计分谱面 BPM 分开处理。
- IC 代理裁切、仿射／投影变换、遮罩、反馈、分辨率、主滤镜及房间滤镜；使用显式离屏网格，不依赖默认 URP Sprite 材质或额外相机渲染。
- 图片、文字、星星、烟花、斜线、侧边、棋盘、DF 网格、粒子与背景滤镜；CMPF 解析／运行、可用回调、输入、换皮、音乐控制和判定接口。
- 26 类原版对象的字面初值与 HUD 层级设置。stop-motion 的 CYCLE COUNT、Renatus 的 COUNTDOWN 替换普通顶部数字；hide_combo 仍有效。Unraveling Stasis 的滤镜处理包含 Combo、判定和 early/late 的整幅画面。

原版 Boss／剧情房间、视频、房间条件分支及这份 IC 实现未包含的特殊对象行为继续补全。模块接入与时间线映射数量不代表全部原版演出已经对齐。

## 2026-12-12 普遍黑屏修复

用户报告大部分演出歌曲黑屏、部分只剩 Combo。实际游玩采样复现：输入画面包含轨道、音符和 HUD，经过色散滤镜后输出像素全黑。之前的少量曲目和合成测试未覆盖加入原版初值后的这条路径，不能证明演出歌曲普遍可玩。

1. 原版 `cc` 的色散强度初值为 0，运行时仍启用了色散 pass，shader 又把零强度写成黑色。现在零强度不启用该 pass，shader 直接执行时也保持输入像素；非零事件仍正常启用滤镜。
2. RAM 的裁切复位值经 VSB 的 f32 存储成为 `0.349999994...`。精确比较把复位误判成自定义裁切，左右边缘重合后整条轨道消失。裁切标记现在按原始浮点精度比较，同时处理 `0.08` 的纵向复位值；真实的分轨裁切保留。
3. 不活跃的合成器清除对上一帧输出的引用，避免检查或调用者读到旧歌曲的输出。

## 检查与边界

- `python Tools/check_ic_gimmicks.py`：4,177 项托管检查，包含所有原版对象的零强度设置、非零滤镜、f32 裁切复位、真实谱面、脚本执行、计数器与判定窗口。
- Unity 请求 `ic-playback`：26 类演出各取开头、中段、后段，78 个真实游玩画面检查通过。保存实际输入／最终画面，记录合成前后像素、轨道区域、代理变换与裁切；RAM 额外检查轨道区域可见性。玩家存档逐字节不变。证据在本地 `Validation/ICPlayback/`。
- Unity 请求 `ic-gimmicks`：48 项实际检查通过，包含整幅灰度、计数器、实际世界特效层、自定义背景／投影／换皮、零色散逐像素恒等和代理裁切复位。证据在本地 `Validation/IC/`。
- Soundscan 现有 4,965 项托管及 162 项 Unity 检查已分别运行；具体运行结果保留于本地 `Validation/Soundscan/`。

这些采样针对黑屏与运行链路，不是每首歌从头到尾、所有帧或跨平台 Player 的演出验收；本次未导出新的 Player。

## STARGAZERS 分段皮肤

用户截图指出音符仍为普通皮肤，且专用轨道线缺失。初次修复只读取 `obj_note_rendering_Step_0`，按播放时钟统一换皮；先前七个时点的检查没有覆盖新旧皮同屏交接，不能证明过渡已还原。用户随后指出这一错误。

重新核对原件 `obj_note_rendering_Draw_0` 与 `obj_pressed_holds_Draw_0` 后，区分两条实际绘制路径：待判音符按自身的 `note.ms` 选择皮肤，`76128 <= note.ms <= 96758` 使用 STARGAZERS 专用贴图，后续旧皮音符提前从画面上方进入。因此交接时能同时出现新皮 Timing Bumper 和旧皮长条，而非统一切换全屏或添加透明度淡变。待判 Timing Bumper 使用 `sp_note_bumper_timing_stargazers`，Mine 使用空贴图。已经按住的长条继续使用 Step 事件按当前时钟设置的皮肤。普通场景的同名歌曲不会凭歌名套用该演出规则。

导入并绘制 `sp_stargazers_lanelines`、`sp_stargazers_judgeline` 和 `sp_holdnote_overlay_stargazers`，使用原始原点与 `sg_lanelines0/1/2`、`sg_judgeline`、`holdoverlayalpha` 的独立缩放／透明度。该段按 `uialpha` 淡出 CC 的 HUD，并停止普通环境粒子；保留演出试玩状态提示。待判皮肤读取音符原始时间，已按住长条读取歌曲时钟；视觉／判定偏移不会改变它们的皮肤归属。原版入口同时恢复 stop-motion 的 `stopmotionnoteskin`、Extendnova／Sekaisen 的 `en_whiteoverlay` 音符皮肤选择，原有自定义 `changeskin` 路径保持独立。

托管 IC 检查增至 4,209 项，增加逐音符选择、待判与已按住长条的区别、自定义换皮兼容性。Unity 请求 `ic-stargazers-skin` 对十个实际画面检查提前进入的新皮音符、区间内部、96.25／96.5 秒的新皮 Timing Bumper 与旧皮长条共存、结束边界、时间回退，以及设置视觉偏移 250 ms／判定偏移 125 ms 的情况。回退通过生产的 `SeekIc` 重置修饰器；检查实际提交的贴图、轨道线、判定线和 HUD 透明度，玩家存档逐字节不变。截图与结果保留于本地 `Validation/ICStargazersSkin/`。

## 原生 MPF 回调识别

2026-12-13，用户报告 MARENOL 出现 `script spinDizzy: [NameError] at line 0.`。完整 IC 接入中，原生 `spinDizzy` 已由 `NativeMpf` 执行，`CmpfRunner` 却只认识上游的内建回调，因没有同名外部脚本而产生误报。通过可重复的 vendor 插入点增加 `ExternalBuiltIn` 查询，由原生会话在初始化和重置时登记；同时按所属演出对象限定 `spinDizzy`、`spinVibrate`、`aberControl`、`dracular`。外部脚本的查找优先级及真正缺失名称的报错保留。复查另发现 RAM 的输入使用原始函数名，而上游只匹配反编译器生成的名称；为 `quake`、`wiggle`、`flicker` 增加相应别名，使原有处理函数实际执行。

`Tools/check_whole_ic.py` 的 4,430 项检查通过，核对所有已导入谱面的 MPF 引用是否存在原生处理函数或外部脚本，并覆盖 MARENOL 扭曲参数确实变化，以及缺失回调／错误对象仍报告 NameError。Unity `whole-ic` 的 21 个实际场景通过，包含 MARENOL 的 2、35、41、130 秒及同类演出场景，检查实际消息队列、脚本错误与原生扭曲值，玩家存档字节不变。结果位于 `Validation/WholeIC`。这些检查验证本次回调识别和执行修复，不代表 MARENOL 全部滤镜已逐帧对齐原版。

## MARENOL 全屏滤镜

用户进一步给出原版彩色故障画面。确认 VSM 与原生回调已在执行，缺失的是完整 IC 的 MARENOL 后处理分支。新增 `MarenolMain` 和专用 shader，依据本地 `shader_marenol_main` 的原始 GLSL／D3D 字节码接入四次螺旋、阶梯噪声位移、正弦／余弦／正切、鱼眼、位置偏移、RGB 三通道独立取样与环绕／裁切。初次接入误用了裁剪后的 `sp_noise2` 512×512 小图，后续已按下文修正为整张纹理页。维持原 shader 的动态浮点循环；将循环展开会改变噪声哈希，实际造成约 8% 通道取样差异。

参数遵循 `obj_marenol_gimmick` Draw GUI Begin：OPENING／MIDDLE／FINALE 的 glitch 系数分别为 .2／.25／.333，正切系数为 .3／.45／.5，鱼眼乘 .8。源码虽然声明了不同的 `twistmult`，实际上传一律乘 .6，保持此行为。整幅应用画面包含 HUD、音符、轨道与 Combo 粒子；`cover1` 控制 HUD 透明度。Draw GUI（64）的 `cover2/3`、四块静态噪声按原顺序绘制在 Draw GUI Begin（74）滤镜之后。

`Tools/check_marenol_shader.py` 只读提取原始 DXBC，在 D3D11 上独立运行六组参考输出；Unity 请求 `marenol-shader` 使用生产 shader 比较同一输入。六组对照及三种难度参数检查通过：恒等组逐像素一致，其余组平均 RGB 误差 0.026–0.509/255，最复杂组 99.01% 通道误差不超过 4/255。少量点采样边界受浮点精度影响，可能取到相邻像素，不宣称每帧每像素完全相同。源脚本／GLSL 位于 `Research/Marenol`，原始字节码与纹理哈希、输出和逐组报告位于 `Validation/Marenol`。

补齐后重新运行完整 IC 检查：4,430 项托管检查和 21 个实际 Unity 游玩画面通过，其中 MARENOL 的 2、35、41、130 秒检查实际使用的 shader、编译错误及最终画面；2 秒的 RGB 块状错位和 41 秒的轨道波形截图已人工复核。玩家存档逐字节不变。本次验证在 Unity Editor 内完成，未导出新的 Player。

### MARENOL 显示分辨率与暂停背景修正

用户随后指出滤镜后的像素块明显过粗。上一轮把 Draw GUI Begin 中的 `320×180` 逻辑绘制坐标误当成滤镜输出分辨率，导致曲线和旋涡按逻辑像素离散后再放大。MARENOL 的最终后处理表面现在按 16:9 实际显示区域逐像素计算，窗口尺寸变化时重建；素材继续使用点采样，不以模糊滤镜掩盖低分辨率。其他演出的 `set_resolution` 行为保持原有规则。

独立原版 DXBC 对照增加 `1920×1080` 的六组输出，加上原有六组共 12 组通过。1080p 恒等组逐像素相同，最复杂组合的平均 RGB 误差为 0.497/255，误差超过 4/255 的通道占 0.9661%。此前仅比较 320×180 的 shader 数学，未覆盖实际显示分辨率，检查范围不足。

暂停变全黑的直接原因是 Hosted `OnGUI` 只在 `IsRunning` 时调用 `DrawUi`，暂停后虽保留相机与合成输入，却跳过了最终离屏画面的呈现。现在暂停仍呈现冻结的 IC 游玩画面，由 VE 在其上绘制现有半透明遮罩与暂停条。完整游玩回归增加普通场景和 MARENOL 代理场景的暂停前后实际屏幕像素比较，并检查 MARENOL 最终表面尺寸，不再仅验证暂停菜单自身的坐标与白色像素。

修正后 21 个 Unity 场景再次通过。STARGAZERS／MARENOL 暂停背景亮度分别为暂停前的 0.3489／0.3488，采样的亮色通道全部符合 65% 黑色遮罩的预期（容差 4/255）；时钟、判定、血量和玩家存档不变。MARENOL 四个时点均确认输出表面为实际显示的 1920×1080，并人工复核最终曲线与暂停截图。

### MARENOL 开头故障强度：纹理页与点采样边界

用户再次指出开头效果偏弱。原版 Create 将 `sprite_get_texture(sp_noise2, 0)` 直接传入随机采样器，fragment shader 在完整的 `[0,1)` UV 范围采样，没有应用精灵的 atlas 子区域。原件中 `sp_noise2` 位于第 29 张 4096×4096 纹理页的 `(1082,3473,512,512)`；此前导入的 512×512 裁剪图改变了触发故障的蓝通道阈值与决定位移的红／绿通道。原版对照工具也误绑了裁剪图，因此此前的 shader 对照通过不能证明实际噪声输入正确。

新增 `Tools/import_marenol_texture.py`，只读解码原件完整纹理页并记录页号、精灵子区域和 RGBA 哈希，接入完整内容导入流程。MARENOL 独立加载 `marenol_noise_page.png`，保留其他演出的既有随机采样器。实际加载的整页像素与原件哈希一致，缺少专用纹理时直接报告，不悄悄换回裁剪图。

开头谱面还会上传几十万量级的 `glitchoffset`。这些值使随机 UV 频繁落在精确的纹理像素边界；将 y 直接翻成 `1-y` 会在边界选到相邻一行。现在先按原版顶向下坐标选择原始行，再翻转到该行中心。新增 1.8／2／2.2 秒的实际量级参数用例：2 秒高分辨率对照的平均误差由 21.464/255 降至 0.02475/255，超过 4/255 的通道由 26.75% 降至 0.0694%。九组参数在 320×180 和 1920×1080 共 18 组原始 DXBC 对照通过。未调整源码的难度强度系数。

完整 Unity 回归增加开头 1.8／2.2／2.5 秒，共 24 个实际画面检查通过。MARENOL 检查实际材质绑定的纹理页名称及 4096×4096 尺寸，报告实际 glitch 与 offset，2 秒实际值为 0.4329／567000。修正前的 2 秒整屏截图位于 `Validation/Marenol/before-noise-page-2s.png`，修正后的对应截图位于 `Validation/WholeIC/15-marenol-screen.png`，已人工确认横向撕裂与 RGB 分离恢复。暂停背景与存档不变检查继续通过。

## 自动播放误差与判定一致性

用户在全 A-CRIT 的 AP 游玩中看到 `+50 ms`。上游 IC 的自动播放正确地在音符到时后给出理想 A-CRIT；问题来自接入时新增的 `JudgedHit.ErrorMs`，直接计算了当前处理帧时间减去音符时间，把帧处理延迟当成了击打误差。该值又流入 early/late、判定图和结果误差统计，因此判定计数正确而误差提示矛盾。

vendor 中的误差扩展现在区分自动与手动：AP 的事件误差为 0、没有 early 标记；手动保留带正负号的实际误差。覆盖普通 Chip、Timing Bumper、宽 Bumper、Hold 头／节拍／尾与 Mine。没有以隐藏 AP 提示代替修正数据，也没有将所有 A-CRIT 的手动误差强制清零：原版宽 Bumper 即使晚 150 ms 仍可 A-CRIT 的规则与真实误差均保留。

`Tools/check_whole_ic.py` 的 4,444 项检查通过，新增 50–90 ms 延迟帧中的 AP 零误差、手动 ±50 ms CRIT 和手动宽 Bumper 特例；724 张谱面、997,251 个计分单位的分数与计数不变。完整 Unity 回归增加 AP 的实际 Hosted early/late 状态与判定图误差断言。

## DF 顶部数字的完整淡出规则

上一轮只在 `df_countdown>0` 时恢复 Combo 透明度，遗漏了倒计时前的普通 Combo／分数／ACC。原版 `o_combodisplay` Other 11 和 `o_judgement_ingame` Other 10 都只用 `global.fade_in_track` 决定是否跟随 `uialpha`；存在 `uialpha` 轨道本身不意味着这组显示应该淡出。Hosted 现在对整个原生顶部显示使用这条规则，倒计时仅替换内容，不再承担修复透明度的职责。

顶部数字也不再依赖短暂的最后判定缓存：原生演出在没有当前判定、或倒计时结束后仍保留所选数字。设置关闭普通顶部数字和 `hide_combo` 仍有效。固定 GUI 路径补回原版判定图和标记，判定图模式不再绘制多余的 `ACRIT` 回退文字。

实际场景回归新增 DF 的 94.4、124.4、124.6、150.6 秒，覆盖普通界面透明度为零时的减分制／ACC、倒计时前后及无当前判定状态；检查提交到屏幕的数字像素，而不只检查透明度字段。

41 个实际场景检查通过；DF 的 `1010000`、`100.00`、倒计时和结束后的数字均通过屏幕像素检查，判定图已人工复核。玩家存档逐字节不变。

## 下划线演出的常规界面淡出

原版 ___ 和 RAM 在各自的主 shader 回调中执行 `cc.mod_uialpha = 1 - cc.mod_cover1`；MARENOL 在 Draw GUI Begin 中执行同一赋值。此前只为 MARENOL 接入该赋值，___ 的 `uialpha` 又没有显式谱面轨道，Hosted 将它保留为 1，导致本应隐藏的判定统计、曲名、Pause、分数和难度进入代理裁切，统计数字因此被切断。

阶段导入现在识别这条原版表达式并记录 `uiAlphaFromCover1`，运行时统一执行。常规界面按 `cover1` 淡出，Combo 组仍遵循独立的 `fade_in_track`；没有通过扩大裁切区域掩盖问题。AP 标识保留原版的独立显示规则。

回归增加 ___ 的 1、3、4、50、198.15 秒，核对淡出前、淡出中及完全隐藏后的实际 HUD 绘制对象，并检查屏幕上的 Combo 数字。完全隐藏后不允许出现常规 HUD 或判定统计的绘制对象，AP 标识除外。

46 个实际场景检查通过；___ 淡出后的世界 HUD 仅剩一个 AP 标识绘制对象，Combo 透明度保持 1，4 秒和 50 秒截图已人工复核。玩家存档逐字节不变。
