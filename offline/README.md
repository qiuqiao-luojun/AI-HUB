# 内网准备清单

以下操作只准备依赖，不构建、不启动软件、不执行测试。没有自动下载公网包的步骤。

1. 获取公司批准的 .NET 10 SDK。Windows 工作机需要 x64 SDK，Mac 按处理器选择 arm64 或 x64。若已由 IT 安装则跳过本地解压。仅安装运行时无法开发。
2. 准备完整 NuGet 离线源，包含以下直接引用及其全部传递依赖和目标平台原生资产。使用公司允许的渠道审核和传入。只复制以下四个文件通常不够。
3. 将已批准的 nupkg 放入 offline/packages，或通过 PackageDirectory 指向批准的离线目录。初次完整还原后核对所有 packages.lock.json。后续还原自动采用锁定模式。

| 直接引用 | 固定版本 |
|---|---|
| Avalonia | 12.2.2 |
| Avalonia.Desktop | 12.2.2 |
| Avalonia.Themes.Fluent | 12.2.2 |
| Microsoft.Data.Sqlite | 10.0.16 |

## Windows 本地 SDK 可选步骤

公司允许使用 ZIP 时，从可信清单独立取得 SHA-512，准备官方原文件名的 dotnet-sdk-10.0.xxx-win-x64.zip。在工程根目录执行以下命令，按提示提供路径和摘要。解压到工程的 .dotnet，不写系统目录，不覆盖已有目录。此方式仅供当前项目脚本和明确指定的 CLI 使用。

```powershell
.\scripts\Install-LocalSdk.ps1
```

## 准备依赖

在 Windows PowerShell 或 PowerShell 7 中任选一种。第一条使用本机已有 SDK 9，仅供无第三方包的练习。第二、三条需要 SDK 10，任选其一。

```powershell
.\scripts\Prepare.ps1 -Practice
.\scripts\Prepare.ps1
.\scripts\Prepare.ps1 -PackageDirectory 'D:\Approved\packages'
```

如果脚本执行受公司策略限制，遵守 IT 签名流程。Mac 已有 .NET 10 时也可在根目录直接执行 `dotnet restore AI-HUB-DJI.sln --configfile NuGet.Config`，需先放好本地包。

## 帮助 IT 收集传递依赖

只在获准的制包机及单独的干净工程副本上使用 scripts/Export-OfflinePackages.ps1。它需要 SDK 10，按提示输入批准的源目录或不含凭据的企业 HTTPS 源。输出位于 .local 下的独立目录，包含 packages 与 SHA256SUMS.txt。审核包许可、漏洞和锁文件后再进入内网。该工具未在本机执行。

SDK 9 的还原结果与 SDK 10 隔离，任何依赖缺失均应显式报告。修改包版本时先在制包副本里审核更新锁文件，避免绕过版本锁。
