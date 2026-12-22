# FairyDesk

## 是什么

FairyDesk 是一款在 Windows 上离线运行的中文朗读工具。粘贴文字就能听，也可以让支持 SAPI5 的软件调用 Fairy，或让 Codex 在任务结束、需要工具审批、上下文压缩完成时播放语音提醒。

- **桌面朗读**支持中英文混读、变速、暂停、停止和重播。用 `行[hang2]` 指定读音，用 `[停顿=350]` 插入 350 毫秒停顿。
- **本地合成**使用 Fairy v2 的 ONNX 版，BERT 和 GPT 部分算子采用 INT8 量化。CPU 按需推理，合成后退出。三条固定提示音由完整版预先生成，播放时无需加载模型。
- **Codex 提醒**可选固定提示、朗读要点或回复。工具审批提醒初始关闭，可在面板勾选。普通问答选择框不会触发审批提示。上下文压缩提醒同时支持自动和手动压缩。

## 怎么用

需要 Windows 10/11 x64、支持 AVX2 的 CPU 和 64 位 PowerShell 7。建议预留 2 GiB 磁盘空间。无需 Python 或独立显卡。

**[下载 Windows 压缩版](https://github.com/futuer-szd/FairyDesk/releases/download/v1.0.0/FairyDesk-1.0.0-win-x64.zip)** · [发布页](https://github.com/futuer-szd/FairyDesk/releases/tag/v1.0.0) · [安装脚本](Install.ps1)

**交给 Agent 安装**　复制下面整段，发给能操作本机的 Agent。

```text
请在我的 Windows 电脑上安装 FairyDesk v1.0.0，项目 https://github.com/futuer-szd/FairyDesk 。
1. 检查 Windows x64、AVX2、64 位 PowerShell 7 和至少 2 GiB 可用空间。缺少依赖时先告诉我，不要自行提权或关闭安全防护。
2. 从 https://github.com/futuer-szd/FairyDesk/releases/download/v1.0.0/FairyDesk-1.0.0-win-x64.zip 下载到新建的临时目录。用 Get-FileHash -Algorithm SHA256 核对以下值，不一致就停止。
8FCB053F40E14DDAF0E85131361297467D04B0202B31AE63A10692972D252056
3. 查看安装脚本，在当前用户的 LocalAppData 下新建 FairyDesk 目录并安全解压。目录已存在或检测到已有 Fairy 注册时，不要覆盖，先告诉我。保留模型和程序的相对路径。
4. 在解压目录以普通用户运行 pwsh -NoProfile -File .\Install.ps1 -CheckOnly。通过后，按本机授权规则执行 pwsh -NoProfile -File .\Install.ps1，仅为当前用户注册 32/64 位 SAPI5 组件和语音。不改默认语音、OneCore、开机启动或全机设置。
5. 检查静音合成和注册结果，成功后打开 FairyDesk.exe。告诉我安装位置、测试结果和失败原因（如有）。除非我另行要求，不配置 Codex，不改钩子信任设置。
```

**手动安装**　核对上面的 SHA-256，将发布包完整解压到固定的个人目录。在该目录用普通用户 PowerShell 7 执行 `.\Install.ps1`，成功后打开 `FairyDesk.exe`。只测试、不注册时执行 `.\Install.ps1 -CheckOnly`。请勿移动已注册的目录。GitHub 自动生成的源码压缩包不含模型和运行库。

**可选功能**

- **Windows 语音列表**　部分传统软件只枚举全机条目。确有需要时，先完成当前用户安装，再单独以管理员身份运行 [PublishVoice.ps1](PublishVoice.ps1)。其他账户也可能看到名称，组件仍只为安装账户注册。
- **Codex**　安装后用 PowerShell 7.5 或更高版本执行 [`.\Enable-Codex.ps1`](Enable-Codex.ps1)。它会合并当前用户的 `hooks.json`，已有文件会先保留备份。用 `/hooks` 逐项审核 Stop、PermissionRequest 和 PostCompact。可只信任需要的事件。播报过程中遇到新事件会跳过。切换至朗读要点或回复时请留意周围的人可能听到敏感内容。
- **修复旧版 Codex 提醒**　v1.0.0 压缩包中的脚本会生成 PowerShell 无法直接执行的带引号路径。请将仓库中的最新版 [Enable-Codex.ps1](Enable-Codex.ps1) 保存到原 `FairyDesk.exe` 所在目录，用 PowerShell 7.5 或更高版本重新执行 `.\Enable-Codex.ps1`。脚本只迁移指向当前程序的旧版命令，保留其他钩子和信任设置。路径含空格时，需确保 Codex 能通过 PATH 找到 `pwsh`。在 `/hooks` 中重新审核已更改的命令，然后完全退出并重启 Codex。
- **自行编译**　[build.ps1](build.ps1) 使用 Visual Studio 2022 C++ 工具链、Windows SDK 和 .NET Framework 编译器。按本机版本调整脚本顶部路径。运行还需发布包中的 data、models 和 onnxruntime.dll。

## 声明

这是非官方社区项目，与《绝区零》、米哈游、OpenAI 和微软无隶属或合作关系。请尊重角色、声音及相关素材的权利，勿用于冒充、欺骗或未经授权的商业用途。合成结果可能出现错音、漏读和不自然的停顿。

模型来自[白菜工厂1145号员工](https://huggingface.co/baicai1145/GPT-SoVITS-STAR)的 [Fairy 社区镜像](https://huggingface.co/UnlimitedBurst/GPT-SoVITS)。感谢 GPT-SoVITS、GPT-SoVITS-RS、ONNX Runtime 和中英文词典项目。各组件适用各自的许可，详见[来源及修改说明](licenses/SOURCES.md)与[许可文件](licenses/)。
