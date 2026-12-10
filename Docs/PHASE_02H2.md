# Phase 02H.2 — 选曲背景、ORIGINAL 标识与顶部难度栏

用户指出上一批仍缺这三处，本批补上实际绘制。范围针对当前原件 `scene_songselect_old`；早期实机图用于核对位置，不把旧版本的动态背景某一帧作为静态贴图。

- 背景使用原版 `sp_v3bg_mainmenu`，每 60 Hz 步向上滚动 1 像素并纵向平铺。两张完全相同的不透明渐变可合并，但 `V3BG_Chroma` 还绘制静止、双向平铺的 `sp_v4bg_pattern`（320×180 黑色纹理，alpha 0～74）。先将纹理合成进房间表面，再让整个表面经过热扰动：原版 64×64 噪声、双层 amount=49、scale=(65,65)、speed=0.026、chroma/camera offset=0。X 使用噪声 R，Y 使用 G；房间采样 point/clamp，噪声 repeat/linear。右侧信息区、顶部与底部叠加 0.8 透明度黑色；曲绘保留白框。
- `song_information.bin` 的第 8 个字段映射原件 `is_original`，导入为 `isOriginal`。原版 `sp_originalgimmick` 第 0 帧绘于 (2,2)，仅在对应歌曲显示。目前曲库中 Acolyte、Crosshatch 为真，其余为假；不把全部曲目当作原创曲。已有成绩键和配置无需迁移。
- 顶部使用原版 `fnt_difficulty` 的 12×12 数字表面，位置 (151+14×档位,16)；加号为独立 `sp_plus`，位于表面 (9,1)。单选渐变填充为 (150+14×档位,17,13,12)，独立白框位于 (149+14×档位,16,15,14)，不会覆盖填充最外一行／列。选中数字按原版黑色 0.6 alpha 绘制，其他数字保留各档渐变；第四档区分 ENCORE 与 BACKSTAGE 配色。切歌重建数字缓存，切难度更新选中状态。现有 46 张谱保持可用，There ENCORE 12+ 已恢复；Shift 多项选择尚未实现。
- 顶部歌曲名／作者条独立使用原版指定的 Phosphor；歌曲条与普通菜单继续用默认 MonacoVS，纠正上一批将顶部也统一换成默认字体的偏差。

排序／筛选与其图标交互、Rating／货币／成长数据、完整确认选项和结算画面仍按 roadmap 推进。本批没有把整个选曲页面标记为完成，也没有添加无功能的排序按钮。

## 验证与验收

旧批次的 7398 项断言和 GLSL 对照没有覆盖原版启动初始化及完整背景。旧导入器将“有滤镜”与“有背景载荷”错误地当成互斥关系，漏读滤镜参数列表之后的背景结构，导致 `sp_v4bg_pattern` 丢失。参考测试也只向 Shader 输入渐变，因而与错误实现一起通过。旧像素测试的还原通过结论已撤回。

本次直接重新读取本地 `data.win`，并补上以下证据与检查：

- 从 GEN8 启动顺序确认首房间为 `scene_pre_init`，其中创建持久的 `obj_resolution_handler`。跟随构造事件跳过嵌套函数的跳转，读取实际 `surface_resize(application_surface,320,180)`、`display_set_gui_size(320,180)`，以及预初始化的 point filtering。没有直接用逻辑房间大小代替滤镜画布。
- 只读检查用户已打开的原版进程，记录实际热扰动 uniform：表面 320×180、texel=(1/320,1/180)、噪声 texel=(1/64,1/64)、两组 scale=(65,65)、amount=49、chroma/camera offset=0。记录见 `Validation/menu-native-uniforms.json`；诊断脚本只申请查询和读取权限，不启动游戏、不写入进程，并限定 runner 文件哈希。
- 267 项菜单背景／难度栏断言通过，覆盖纹理先合成再扭曲、两个位移方向、alpha、边界、滚动与旧渐变实现负例。缓存噪声 X 轴与每行 Y 轴索引；当前 Windows Mono 进程中每帧渲染及捕获约 7 ms，这不等于 Player 性能测量。
- 从 `data.win` 提取原版已编译的 Windows DXBC，在 D3D11 离屏执行完整合成背景，比较六个时点的 345600 像素。相同采样位置的 RGBA 误差为 0；另用坐标编码表面检查采样位置，1261 个位置（约 0.365%）与 GPU 的 point 边界取整不同，每个不超过 1 个源像素。纹理锐利边缘处的全帧最大通道差为 75/255，不能再写成整帧误差 ≤2 或逐像素一致。逐帧采样差异门槛为 <0.5%，详见 `Validation/menu-chrome-gpu.log`。
- 全部运行时／编辑器 C# 对 Unity 6000.6.9f1 及 Input System 程序集编译通过；45 张谱面重转换、原版资源与 PNG 检查通过。未修改原版文件。

本次没有执行 Unity Editor Play 或构建／运行新的 Player，完整页面和动态视觉仍待实机验收。验证预览为 `Validation/menu-backdrop-fixed.png`，不是 Unity 截图。修复前相关源码、说明与旧检查已保存到 `Deliveries/Phase02H2-before-heat-haze-fix.zip`。

工作区已更新，执行 `bash Tools/build_linux.sh`；输出为 `Builds/Phase02H2-Linux/visionstarchasers.x86_64`，日志为 `Builds/phase02h2-build.log`。旧 Player 保留。更新包覆盖 02H.1，当前工作区无需再次解压。

## 顶部难度栏白框修复

用户提供的原版图是多选范围，不能直接把该范围的横向跨档渐变当成单选差异。本次保留单选纵向配色，修复真正的几何问题：复刻版原来在 13×12 填充内部绘制白框，吃掉一圈颜色与留白；原版外框在填充之外各扩一像素，因此单选外尺寸为 15×14。

`Tools/check_menu_selector.py` 读取保存的用户原版截图，逐像素核实 12 倍缩放下的双槽白框：外尺寸 29×14、内部 27×12；再与原版绘制坐标和生产代码的单槽外框核对。证据保存为 `Docs/Research/difficulty-outline-proof.json`。这里只核对白框，不将其描述为完整页面或 Shift 多选验收。

## There ENCORE 恢复

There ENCORE 12+ 并非输入选择错误，而是旧导入器遇到 `hasMods=1` 后整张排除。现在使用与 Scarlet Death 相同的显式音符试玩机制恢复第四槽，保留全部 1147 个音符对象、1492 个计分单位和 175 条 `obj_base_gimmick` 演出事件，以及原始 VSB／VMV 文件。原版 There 音乐与曲绘继续沿用；演出尚未执行，菜单／游玩／结算保留试玩标识，成绩使用 `/notes-only` 独立键。总谱面数从 45 增至 46。

本次导入回归 34 项、菜单背景／难度栏 272 项、菜单选曲 2987 项、音符核心 1061 项、转场 515 项、收尾 1264 项通过；46 张真实谱面均覆盖。全部运行时／编辑器源码编译及原件资源检查通过，记录见 `Validation/checks-phase02h2-selector-there.log`。本次没有执行新的 Editor Play 或 Player 构建／运行，动态视觉仍待实机确认。
