# 开发与验证

使用 .NET 10 SDK。正式包版本见 Directory.Packages.props 与各个 packages.lock.json。源码包不含 SDK 和第三方缓存。工作机可直接复用已有 .local/packages。其他机器请按 offline/README.md 提供经批准的完整离线包目录。

在解决方案根目录的 PowerShell 运行以下命令。

```powershell
$cli = 'dotnet'
if (Test-Path "$HOME\.dotnet\dotnet.exe") { $cli = "$HOME\.dotnet\dotnet.exe" }
if (Test-Path ".\.dotnet\dotnet.exe") { $cli = ".\.dotnet\dotnet.exe" }
& $cli --version
.\scripts\Prepare.ps1
& $cli build AI-HUB-DJI.sln --no-restore -m:1
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
& $cli run --project tests/Hub.Checks --no-build
& $cli run --project tests/Hub.Integration --no-build
& $cli run --project tests/Hub.Integration --no-build -- --ui
& $cli run --project src/Hub.Desktop --no-build
```

如使用外部离线源，准备命令加 -PackageDirectory 指定文件夹。UI 测试自动打开并操作测试窗口，使用独立临时数据库与模拟响应，不接触个人资料。请在图形桌面会话中运行。macOS 使用匹配架构的 .NET 10 和 dotnet 命令，在配置离线源后使用 dotnet restore AI-HUB-DJI.sln --locked-mode。

在 Windows 私有 x64 SDK 环境下，Debug 客户端会在输出旁准备 _dotnet，使双击可用。发布版仍需单独验证签名、系统依赖和更新策略。
