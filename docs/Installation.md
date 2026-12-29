# 安装中心 · 管理员指引

## 员工体验

「模型设置 → 安装中心」读取本机 %ProgramFiles%\AI-HUB-DJI\Approved 下的公司已审包。模型库或安装中心里已上架的条目可选「安装」，填写或浏览安装父目录，再点「确认安装」。在所选位置下创建“包名-版本”目录。缺少审核包时，点安装会显示所需文件。不会从公网直接拉取。已有包损坏时，选择新目录重新安装。

使用「刷新」重新检查。Windows 版优先检查本应用记录的安装目录。模型包需要非空的推理程序和启动脚本，以及带 GGUF 文件头的权重文件。不会遍历全盘或将第三方管理的权重当成本平台的安装包。也会检查 Codex CLI、Claude Code 和 Ollama 在常见 npm、用户目录、默认目录或本机 PATH 下的 Windows 可执行文件。DeepSeek Harness 只检查本应用安装记录以及名为 DeepSeek Harness 的默认程序目录。独立安装只显示文件所在位置，不运行工具、不读取密钥。非标准位置或目录链接可能无法识别。检测不证明程序可用或完整可信，仍需用户确认来源和服务状态。

## 制包及上架

本版本适用 Windows x64 便携包。请由企业管理员核对供应方、许可、依赖、内容、哈希及架构，完成内部审批。不要把安装向导、外部下载器、需要联网的脚本、账号或密钥打包。审核通过后取得完整 ZIP 及对应的 SHA-256。

| 包 ID | ZIP 根目录要求 |
|---|---|
| codex | codex.exe 和完整依赖 |
| claude-code | claude.exe 和完整依赖 |
| ollama | ollama.exe 和配套运行文件，需另外准备模型 |
| deepseek-harness | deepseek.exe 和完整依赖，入口名称是本应用的打包约定 |
| deepseek、qwen、glm、llama、custom | 每份包包含单文件 model.gguf 和匹配的 llama-server.exe 及 DLL |

使用随附 New-ApprovedPackage.ps1 在受信任制包机生成一个新的暂存目录。参数为包 ID、版本、审核人、经过审核的 ZIP 位置、从审批记录取得的 SHA-256、尚不存在的暂存目录。以下示例中的路径及人员信息均为占位，脚本不下载安装文件。运行版脚本在 admin，源码版在 scripts。

```powershell
.\New-ApprovedPackage.ps1 -Id qwen -Version 1.0 -Reviewer '审核人或审批单号' -Archive 'D:\ApprovedInput\model.zip' -ReviewedSha256 (Read-Host 'Approved SHA-256') -Destination 'D:\Staging\qwen-1.0'
```

IT 将输出的 qwen.zip 和 qwen.json 通过内网分发至上述 Approved 目录。先放 ZIP 再放 JSON，撤回时先撤 JSON。请确保普通员工对目录及内容只有读取权限。客户端信任管理员控制的该目录，校验清单和哈希，拒绝覆盖、异常路径及目录链接。哈希验证用于核对完整性，不能替代签名、企业审核或权限隔离。正式推广前需补充受信任的签名发布和管理体系。安装过的独立工具不会随目录撤回而自动禁用。

## 运行

- 安装不自动执行程序，Agent 的账号、模型、命令执行及文件权限不与 AI-HUB-DJI 共享。应用中的 Codex 接口模板不会调用 Codex CLI。
- 本地推理包不应包含 Start-Local.cmd，此文件由安装器生成。员工确认后在安装目录内双击它，服务绑定 127.0.0.1:8080。只在可信单用户环境运行，一次只启动一个模型，确认端口空闲。关闭终端停止服务。点「查看位置 → 配置本机连接」即可预填接口和模型 ID；自定义包使用 local-model。请测试连接，设置用途和资料权限后再使用。
- 包内不附带第三方 Agent、模型权重或推理运行库。请按实际引擎、模型许可及内存要求测试，不能假定第三方工具自身一定离线。
