# void/eternity 0.1.0-alpha.2

2026-12-11，Windows / Linux x86_64 发行文件。

## 本次更新

- 补齐资源加载、光敏提示、片头、视频标题与初始主菜单。启动期间按一次 Enter，待必要资源加载完成后直接到标题开屏；不会把同一次按键继续传给主菜单。
- 主菜单过场按实际输出分辨率绘制，保留原贴图像素；曲包页打开／关闭时背景同步渐暗／恢复，进出 Boundary Shatter 黑底时也平滑过渡。
- 接入 stop-motion 的 103 帧、RAM 的 24 帧及 Unsigned Amalgam 的 2 帧原始动态曲绘。选曲与确认的大曲绘按当前原版选曲时钟循环；只保留当前选择的动画序列，换歌释放。
- 新增 Song Shop：55 首歌曲、25 套立绘、Daily 折扣和 Points 购买；余额、前置条件、重复购买与写盘失败均有保护。
- 曲包选择改为原版彩色卡片，带说明及 FC／AC／总分。Boundary Shatter 紧接 Favorites，选曲页使用黑底；Shop Collection 收录实际 55 首商品曲目。
- 修正 Rating 小数点覆盖后继数字的问题；署名显示为 Bingshuang412，原始许可文本与上游链接保留。

## 使用

Windows：完整解压 ZIP，运行 void-eternity.exe。Linux：完整解压 tar.gz，执行 ./run.sh。

保留可执行文件旁的 _Data、UnityPlayer 及其余运行库。运行不需要 Unity Editor 或原版安装目录。

Enter 确认／进歌；E／F／J／I 轨道；Esc 暂停；F11 全屏。W 打开曲包，E 收藏，S 排序／长按筛选，D 反序。Tab／Shift+Tab 切歌曲详情。Shop 左右／Tab 切页、上下选商品，Enter 购买／游玩。

## 验证与现有限制

发行前通过 39 项实际 Unity 启动跳过、曲包渐暗、三套动态曲绘 GPU 帧变化、确认播放和动画资源释放检查；另有 53 项启动／主菜单检查、17 项曲包交互检查，以及既有普通菜单、724 张谱面的曲库流程和背景 GPU 检查。压缩包逐文件核对导入内容和 SHA-256，Linux 启动脚本与 Player 保留执行权限。

包含 724 张已导入谱面；特殊演出中的完整代理合成、脚本回调、Boss 与视频仍不完整，相关试玩使用独立成绩键。完整剧情、成长、角色装备和网络尚未接入。Daily 的同日随机流尚未与原引擎完全核准。已有阶段 02 档保留全曲审查权限，新档按实际购买记录开放商品曲目。

实际图形／输入检查运行于 Windows Unity 编辑器；本版独立 Player 和 Linux 桌面尚未做完整实机验收。

原版音乐、谱面、图片与字体不属于 VE 的 MIT 授权范围；参见 THIRD_PARTY_NOTICES.md。Infinity/Creating 改编署名为 Bingshuang412；原始版权与 MIT 许可副本在 StreamingAssets/Notices/InfinityCreating-LICENSE.txt。
