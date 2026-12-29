# AI-HUB-DJI 公开版本库

当前仓库从留存的源码和发版文件重建。提交时间表示归档时间。最早的 prototype-v1.0 是独立群聊原型，starter-v0.1 是授权流程示例。个人桌面版从 v0.1.0 开始，接着是 v0.1.1 和 v0.1.2。开发分支为 main。

## 发布已有版本

在个人联网 Windows 电脑上将发布包完整解压到新目录。需要 Git for Windows 自带的 Git Credential Manager 及 Python 3.10 或更新版本。双击 Upload.cmd。首次需要时请在 GitHub 窗口确认个人账号。程序只向已指定的公开仓库 https://github.com/qiuqiao-luojun/AI-HUB发送数据。请勿使用公司账号或在内网机器上运行。

脚本会从本地 Git bundle 还原工程，核对五个标签和预存附件摘要，核对公开仓库和登录账号，推送源码及标签，发布对应 Releases。起步工程和 v0.1.0 仅有源码。遇到仓库地址或可见性变化、同名冲突或服务器校验失败时停止。上传中断可重试，已匹配的附件会跳过。最后应显示线上版本列表地址。未看到成功输出请核对远程页面。

## 后续版本

1. 在包含这套 Git 历史的工程里开发。按原工程说明准备 Windows x64 私有 .NET 10 SDK 和审核过的离线依赖。发布包不含 NuGet 缓存。使用原工程的 offline/packages 即可。
2. 更新 Directory.Build.props 中的 VersionPrefix 和界面版本号，检查变更并提交到 main。仅提交源码和经过确认的示例资料。不要把真实工作数据、公司代码、内部域名、授权包和凭证放进仓库。
3. 双击工程根目录的 Publish-Version.cmd。它从当前提交构建，执行测试，打包源码与 Windows 应用，在工程同级的 outputs 下留存，自动打标签、推送并发布。失败可对同一提交重试。普通调试、修改文件和打开软件不会触发联网。
4. 仅检查老版本时运行 python -B scripts/publish.py --check。检查新版本打包但不联网时运行 python -B scripts/publish.py --new --check。离线检查不验证远端权限和网络。

GitHub 登录由 Git Credential Manager 处理，凭据不会写入工程。脚本做常见密钥模式检查，无法替代发布前的人工审查。运行包也可能包含敏感信息，请坚持使用干净的构建环境。
