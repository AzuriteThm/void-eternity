# Windows / Linux 共用目录

已识别本机 `Projects` NTFS 分区，UUID 为 `6C3A5B063A5ACD28`。建议把完整工作区放在此盘的 `vividstasis` 目录。当前会话未看到该盘挂载，调用桌面磁盘服务返回 `Operation not permitted`；会话允许写入的范围也不包含新磁盘，因此**当前仍在原目录，迁移尚未执行**。

迁移工具、Linux 路径适配与 Windows 构建入口已写入当前工程。它们不修改磁盘格式或 fstab。

## 执行一次迁移

关闭正在使用本工程的 Unity 编辑器，在 Linux **普通桌面终端**运行：

```bash
python3 /home/azurite-theorem/vividstasis/visionstarchasers/Tools/migrate_shared.py
```

脚本按 UUID 寻找 Projects；尚未挂载时通过桌面磁盘服务挂载。目标为该分区下的 `vividstasis`，通常是 `/media/azurite-theorem/Projects/vividstasis`，以脚本成功输出为准。若桌面挂载也失败，先在文件管理器中点开 Projects 磁盘，再重跑相同命令。

也可以显式指定已挂载的共享目录：

```bash
python3 /home/azurite-theorem/vividstasis/visionstarchasers/Tools/migrate_shared.py --destination '/实际共享盘路径/vividstasis'
```

脚本迁移整个工作区的 `origin`、`visionstarchasers`、原有验证记录和已有构建／交付快照，总计约 8.84 GiB。Unity 的 Library、Temp、Logs、obj、UserSettings、IDE 缓存和生成的工程文件不复制；源码、所有 Assets 和 .meta、Packages、ProjectSettings、Tools、Docs、Builds 与 Deliveries 保留。原版目录完整复制，方便 Windows 直接运行原件。

每个文件在复制时计算 SHA-256，再读取目标校验；全部完成后以不覆盖目标的原子重命名完成迁移。原目录保留作为备份。中断时可重复同一命令恢复带标记的暂存副本；已有目标目录会拒绝覆盖。成功后的 `MIGRATION-RECEIPT.json` 保存所有文件的大小与散列。

## 在两边打开

成功后，在 ChatGPT/Codex 中把脚本输出的**新工作区目录**打开，后续开发在新位置继续；旧工作区不会自动切换。两边 Unity Hub 都打开其 `visionstarchasers` 子目录，使用 `6000.6.9f1`。Windows 在资源管理器中找到名为 Projects 的盘，再打开 `vividstasis\visionstarchasers`，无需假定它的盘符。

首次打开或切换操作系统后，Unity 可能重新导入平台缓存，等待完成再运行。游戏的成绩和键位仍由各操作系统的用户目录保存，目录迁移不自动合并两边成绩。

| 系统 | 在 visionstarchasers 目录内构建 | 产物 |
| --- | --- | --- |
| Linux | `bash Tools/build_linux.sh` | `Builds/Phase02H2-Linux/visionstarchasers.x86_64` |
| Windows PowerShell | `powershell -ExecutionPolicy Bypass -File .\Tools\build_windows.ps1` | `Builds/Phase02H2-Windows/visionstarchasers.exe` |

Unity 编辑器内也可使用 `Vision → Starchasers → Build Linux Review / Build Windows Review`。Windows 脚本默认寻找 Program Files 下对应版本的 Unity Hub 安装位置，自定义安装可传 `-Editor '实际Unity.exe路径'`。Linux 支持 `UNITY_EDITOR` 指定安装路径。两平台输出目录分开保存，平台构建模块以本机 Unity 安装为准。

迁移完整性／恢复／拒绝覆盖检查通过，编辑器构建入口对安装的 Unity 程序集编译通过；Windows PowerShell 脚本仅作源码审查，本环境没有 PowerShell 和 Windows Editor，尚未执行 Windows Player 构建。
