# Phase 02F.1 — Shader 编译与卡 Loading 修复

用户截图及本机日志确认两处复刻版回归：02F 构建日志中，背景 Shader 在 glcore/Vulkan 均因 HLSL 保留字 `point` 编译失败；Player 启动背景初始化失败后仍可返回选曲，进歌又访问空的背景对象，协程抛出异常，状态停在 Loading。它不是在等待谱面或音乐下载。相关最小诊断摘录见 `Validation/regression-phase02f.log`。

修正：

- HLSL 变量改名为 `sampleOffset`。新增使用 Unity 随附 DXC 的实际 HLSL 核心编译检查，同时验证旧 `point` 版本必须失败；原有离屏 GLSL 数学对照继续保留。DXC 核心编译与完整 Unity ShaderLab/平台编译的范围明确区分。
- 背景 Shader 不支持、缺失或离屏表面失败时，释放 GPU 特效资源并使用普通纹理显示已合成的基本背景，游玩继续；Background 设置页显示当前状态。必要谱面/资源初始化未完成时，不允许进入选曲后再触发空引用。
- 进歌协程用 `GuardedEnumerator` 包装，覆盖等待音频前后以及准备背景、调度播放时的异常；失败时退出 Loading、停止音乐并显示可返回的错误。音频请求加 30 秒超时，Loading 中可按 Esc 取消，并显示读取谱面、加载音频、准备画面的当前步骤。
- 构建前后检查 Shader 错误，命令行额外扫描构建日志，禁止 Unity 报告构建成功却夹带 `Vision/` Shader 编译错误。已用用户实际失败的 02F 构建日志验证拦截。
- 本机 Unity 构建流程增加“强制无 Shader”的基本背景原生测试；它在有授权的实际构建中运行。助手环境仍无法启动 Editor，此项尚未在助手侧执行，不宣称完整 Player 已验收。

已通过：2442 项托管断言、运行时及编辑器源码编译、DXC 正/负编译案例、原有离屏 GPU 数学对照。新加的 16 项加载检查覆盖第一次 yield 前后故障、超时异常、取消、替换旧任务和清理故障。完整 Unity 平台 Shader 编译及 Player 启动仍需本机构建确认。

当前卡住的旧 Player 不会自行恢复，可以关闭。工作区源码已更新，重新构建：

```bash
bash /home/azurite-theorem/vividstasis/visionstarchasers/Tools/build_linux.sh
```

输出为 `Builds/Phase02F1-Linux/visionstarchasers.x86_64`，旧 02F 保留用于追溯。修复包覆盖 02F 即可；此前 02E+02F 内容均保留。
