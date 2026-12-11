# 阶段 03A：Shop 首版

2026-12-11，按用户要求开始阶段 03，接入当前原版主菜单实际指向的 `scene_newstore`，不沿用已停用的旧版 `scene_store`。游戏内与文档作者署名改为 **Bingshuang412（冰霜的 QQ 昵称）**；原始 MIT 版权文本、代码版权头和 GitHub 地址保留。

## 本次交付

- 从 `create_store_objects` 导入原顺序的 **55 首歌曲商品、25 套立绘**。价格、曲目 ID、剧情／Soundscan／STARGAZERS／全商店前置条件保留，导入器未知引用会报错。
- 主菜单 Song Shop 使用原图形过场进入 Songs／Outfits／Daily 三页。原版页签、渐变与滚动方格、150×53 商品框、旋转曲绘衬底、等级标签、独立标题字库、高清立绘及 Tori 图片均已接入。
- 上下循环、滚轮限位选择；左右／Tab 切页；鼠标选择／再次点击购买；Enter 购买，已购歌曲 Enter 进入现有确认／游玩；Esc 返回。原曲试听与商店 BGM 按页切换，离开商店停止播放。
- 原价及 Daily 折扣以 Points 支付；余额不足、前置条件未满足、已购买均不会重复扣款。购买余额、所有权与累计实付 Points 一起保存；真实写盘失败恢复内存中的余额、所有权与支出。
- 已购歌曲可从商店进入实际确认、音频／谱面加载、游玩与结算；结算和取消确认返回商店。
- 配置版本升至 7：旧档余额／成绩保留，已有阶段 02 档保留全曲审查权限；新档按购买记录开放对应 55 首商品歌曲。其余剧情曲目的完整解锁流程尚未接入。
- 立绘与 Tori 按需加载，最多缓存三份商店高清图片，避免启动时一次解码所有立绘。

## 实际检查

- `python Tools/import_shop.py` 导入真实原件；需要已有本地曲库以及 `LocalGmlInspect`。商品数据在忽略提交的 `Assets/StreamingAssets/Vivid/shop.json`；源码仓库不包含原版资源。
- `python Tools/check_shop.py`：**212 项通过**，覆盖全部商品引用、原价、重复购买、余额不足、锁定、写盘故障回滚、解锁前置条件、新旧档迁移、曲库开放和每日范围／固定性。
- Unity 命令文件 `Validation/UnityRender/request-v2.txt` 写入 `shop`：**19 项实际检查通过**。真实解码试听、购买／重载、实际写盘失败、立绘购买、锁定与重复保护、Daily 价格、购后进入实际谱面／音频、结算返回商店及退出声音清理均经过生产路径。捕获十张画面，见本地 `Validation/Shop/`。
- 所有实测购买和确认页保存均写到工作区临时档；检查结束确认玩家存档文件字节完全不变。
- 既有普通菜单、724 张谱面的菜单／准备／IC 流程、背景 GPU 对照、运行时与编辑器源码检查通过。没有把这些检查等同于原版整屏逐像素或 Linux Player 实机验收。

## 明确待补

- Daily 当前使用 VE 的每日固定随机序列；原版的种子、工作日／周六折扣范围及四舍五入价格规则已还原，**同日选中曲目和折扣与原引擎随机流的一致性尚未核实**。
- Daily 的 Tori 图片已显示，隐藏点击／升级玩法、相关称号与 Steam 成就尚未接入，不把它们计入本次完成内容。
- 已购立绘记录已持久化；角色装备／切换页继续阶段 03。剧情与 Soundscan 条件尚无完整游玩来源，对应商品继续锁定；开发阶段 Shop 入口提前开放，不伪造剧情完成。
- 已收到用户的 Songs／Outfits／Daily 三张同版截图，本地参考状态与静态区域对照见下。动态粒子位置、背景滚动相位和玩家余额不用于整屏逐像素相等判断。

## 本地审查构建

编辑器 `Void Eternity / Build Shop Review / Windows` 与 `Linux` 输出到独立 `Builds/Phase03A-Windows`、`Builds/Phase03A-Linux`；不覆盖已发布的 `Deliveries/0.1.0-alpha.1`。公开发行包未更新。

本次两个平台均构建成功，必要 Shader 构建后复查通过；输出中的商店数据、已修 Rating 字库、原始许可证哈希与工作区一致，README 署名为 Bingshuang412。结果见 `Validation/Shop/build-result.json`。实际流程检查运行在 Windows Unity 编辑器；新 Player 原生运行、Linux 桌面播放和完整视觉验收仍待审查。


## 12 月 11 日：商店对照与启动补全

- 按用户补充的五张参考图补齐启动顺序：实际本地资源分批加载（进度、百分比、原版随机 tips、随进度变色的顶部条）→ 光敏提示 → 已有片头／标题／主菜单。进度根据纹理、数据初始化及八段启动音频的实际完成数计算，未用计时器伪造百分比。`Tools/import_boot_menu.py` 同时导入 `loadingtips.txt` 到本地 `startup.json`。
- 光敏提示使用原文、原字库与原位置：1 秒淡入、4 秒保持、1 秒淡出；按键跳过提示不会在同一帧继续跳过片头。原版其后的联网提示留待网络系统接入，目前离线流程直接进入已有片头。
- Shop 增加原版六帧菱形／$／P 粒子：每 0.05 秒按粒子设置发射、原速度与两秒消退，在 GUI 后面绘制。`Tools/import_shop.py` 已纳入 `pt_dollar`。
- Shop 背景、符号粒子、商品框与半透明文字在原版 gamma 空间合成，避免 Unity Linear 混合提亮。标签与 Points 字色使用原字库含一像素外边距的顶点渐变。Shop 曲绘采用原生像素采样；人物仍为高清绘制。锁定歌曲提示按原版居中并保留完整换行。
- Unity Shop 实测增至 **21 项**，另存三张参考状态：全部已购的首首歌曲、Saturday Portrait／Future、Random 380 → 277 P（27% Off）。这些状态仅注入内存测试档，不会改动玩家购买记录、余额或每天实际推荐。
- Unity 启动／菜单实测增至 **25 项**：覆盖实际加载页、工作计数单调且完成后才进入提示、六秒时序、按键隔离，以及既有片头、视频、主菜单、Rating 零字形与进入／返回选曲流程。
- `python Tools/check_shop_reference.py <Songs图> <Outfits图> <Daily图> <Loading图> <Warning图>`：**13 项实际截图比较通过**。光敏提示原生 320×180 的所有文字覆盖像素一致（淡入时刻独立）；两页当前选中商品框与文字一致，等级文字颜色最多差 1/255。原版随机粒子、余额和后台滚动相位未固定；不宣称整屏动态逐像素验收完成。
- 本地证据：`Validation/BootMenu/00-loading*.png`、`00-photosensitivity.png`，`Validation/Shop/11-reference-songs.png`、`12-reference-outfits.png`、`13-reference-daily.png` 与 `reference-audit.json`。原图与导入资源继续不提交仓库。


## 主菜单过场高清绘制修正

用户指出原版主菜单进入选项时的动画按屏幕分辨率绘制。此前将 `o_menutrans` 的 GUI 背景、移动角块及旋转菱形错误接入了 320×180 的片元采样，动画出现放大的像素台阶。本次改为现有高清绘制路径，按实际输出像素计算几何覆盖；原贴图的点采样、图案与文字保持原样。标题／菜单间的白色旋转过场也走相同路径。普通菜单和游玩的像素图层沿用原路径。

Unity 启动／主菜单 **53 项检查通过**，覆盖全部 9 套过场图案，在 1920×1080 与 3840×2160 上验证真实 GPU 输出含逻辑像素内部的边缘变化，并以同一组 Shop 绘制指令强制切回旧路径，确认重现整块像素采样。旧的启动、选项进入、选曲进入及返回流程继续通过。证据为 `Validation/BootMenu/12-transition-*.png`、`13-shop-transition-scene.png`、`14-shop-transition-old-pixel-control.png`、`transition-hd-proof.json` 与 `result.txt`。这验证了绘制分辨率修复，尚无原版动画录像可作逐帧对照。
