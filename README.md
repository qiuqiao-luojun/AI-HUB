# AI-HUB-DJI 1.0 · Windows x64 预览版

运行 AI-HUB-DJI.exe。需要 Windows 10/11 x64 和 .NET Framework 4.8。程序未签名，未捆绑第三方 CLI。可自行审阅和编译随包源码。

## 首次使用

1. 点击「快速配置示例成员」。OpenAI 和 DeepSeek 各填一把 API Key，留空的服务不更新。示例中两个 DeepSeek 地址会共用你填写的 DeepSeek Key。请直接在软件输入，勿粘贴进聊天或日志。相关服务可能按用量收费。
2. 点击「保存并检查引擎」后，在引擎管理窗口点「一键配置本群所需引擎」。已有的 CLI 会先被发现，缺失时会联网下载安装。请等候版本及本机桥接检查。状态“已检测到”仅说明找到了入口。标为“本机通信已验证”需要收到模拟回复，不代表上游 API 可用。
3. 每个成员点「编辑」→「测试连接」，使用当前设置通过所选引擎实际调用模型一次。自定义平台在这里分别改地址、协议、模型 ID 和密钥。切换地址后原密钥不会发送到新地址。测试后点保存才写入。
4. 右侧 @ 按钮会插入完整名字。可以输入 @Claude @DeepSeek Harness 分别提出两条改进建议。名字后请加空格。无点名、@all 或 @所有人 均发给全群。无效点名会拦截发送。Enter 发送，Shift + Enter 换行。
5. 可先点名单个已就绪的成员测试。如果全员中有未配置者，先在群设置取消勾选，配置好后可重新入群。群设置影响成员关系，编辑一位 Agent 的配置会同步影响它所在的其他群。删除成员保留历史发言。
6. 左栏新建群聊可隔离不同议题；右上角「导出」保存完整 Markdown 记录。密钥不会作为配置写入导出文件，聊天中自己粘贴的内容会保留。

## 示例绑定与引擎边界

| 群昵称 | 运行方式 | 实际上游 |
| --- | --- | --- |
| ChatGPT | 内置文字 Agent，直接请求 Responses | OpenAI / gpt-6.3-astra |
| DeepSeek Harness | @deepseek-ai/dsh 的 headless 配置 | DeepSeek / deepseek-flash |
| Claude | @anthropic-ai/claude-code 的非交互模式 | DeepSeek / deepseek-flash |

ChatGPT 为昵称，内置 Agent 不会登录或操作 ChatGPT 网页，也不会调用个人 GPT 或沿用 ChatGPT 的记忆。若想使用 OpenAI 外部 CLI，可在成员编辑中选择 Codex CLI（@openai/codex）。deepseek-flash 是 DeepSeek 官方的可变别名，实际版本由服务商决定。自定义 API 请使用平台提供的精确模型 ID。

内置 Agent 与三个外部运行器均可分别搭配 Chat Completions、Responses 或 Anthropic Messages 文本接口。示例地址包括 https://api.openai.com/v1 、https://api.deepseek.com 、https://api.anthropic.com 以及 http://127.0.0.1:11434/v1 。除本机以外要求 HTTPS。兼容接口需支持标准非流式 JSON 文本返回，不能仅提供流式输出。暂不支持任意新 CLI 的自动适配。

CLI 每次在单独的临时目录启动，通过 127.0.0.1 随机端口和一次性凭据与应用通信。应用提取 CLI 的系统指令和用户文本，按所选模型及协议向上游发起请求。CLI 内部协议标识（如 sonnet、gpt-5.4 或 DSH 默认名称）仅供对应 CLI 生成请求，不决定实际发给上游的模型 ID。桥接不转发工具声明、工具调用、附件、原生会话状态或模型私有推理。为避免重复计费，每次发言仅代理一次主文字生成，其他后台请求不发往上游，桥接事件中的用量为兼容占位，准确用量以服务商账单为准。外部 CLI 不能运行时会报错，不会自动改用内置 Agent。第三方 CLI 的升级、许可、管理策略、参数和协议变化可能影响使用。仅在信任对应发布包时安装和使用。

## 群聊规则

- 并行回答使用同一份历史，不看本轮彼此的答案。顺序发言按 @ 顺序或群成员列表依次追加答案。
- 交叉互评先独立作答，再让成功回答的成员阅读第一轮答案并逐一点评。至少两人成功才启动第二轮。三名成员通常共六次主调用。仅评价已有发言，可点「请全员互评」后发送，或单独 @ 一名成员。
- 点名只控制谁答，不是私聊。后发言的成员可读本群先前的公开内容，包括新加入的成员。提交的近期记录可能被多个不同服务商接收。每次最近历史预算约 52,000 个序列化字符，单条历史最多取前 10,000 字符。界面显示近期 120 条，导出包含全部记录。外部引擎会附加自己的上下文。不要在群里提交机密或密钥。
- 支持中途停止。已发出的请求可能计费。某一成员失败时保留其他成功回答，失败信息不再提供给模型。

## 本地存储与安装

数据目录为 %LOCALAPPDATA%\AI-HUB-DJI 。hub.json 包含明文群聊和使用 Windows 当前用户 DPAPI 保护的密钥。第三方 CLI 的临时工作目录在 sessions，完成时尝试清除，异常退出可能残留。runtime 存放应用专用运行时、缓存和安装包。已存在的系统 CLI 不由本应用更新或删除。

从 PATH、当前用户 npm 目录和应用私有目录查找程序，缺少时调用 npm 安装所选官方包及依赖。若未找到适用的 Node.js 22+ 和 npm，尝试从 nodejs.org 下载 Node.js 24 x64 并校验 SHA-256。需要访问 npm 注册表及对应包的下载站点。如果下载受限，请在允许访问相关服务的网络中重新运行配置。回环连接需获本机环境允许，CLI 需有读写自身临时目录的权限。遇到 401/403 检查密钥和模型授权，404 检查端点和模型名，429 检查限流与余额。

## 验证与源码

源码在 src，使用 .NET SDK 9 Roslyn 和 .NET Framework 4.8 开发包。用 PowerShell 切到 src 执行 .\build.ps1 即可在该目录生成程序。可在空白可写测试目录中用 --selftest 启动 EXE，结果输出到当前目录 check 子目录。加 --probe 可对已安装的 CLI 发起本机模拟请求，测试不使用真实密钥。

随包附离线测试记录。开发环境对外连和本机回环均有限制，未完成 DSH 在线安装、真实 CLI 到本机桥接和付费模型全链路实测。Claude Code 和 Codex CLI 均成功读取版本号。Claude Code 模拟通信超时，Codex 在当前受限环境中未能访问临时配置目录。文本桥接报文以内存流验证。示例图为软件离线渲染，互评截图中的文字为测试数据。

参考链接
- https://developers.openai.com/api/docs/models/gpt-6.3-astra
- https://api-docs.deepseek.com/quick_start/pricing/
- https://github.com/deepseek-ai/deepseek-harness/tree/master/packages/bundle/headless
- https://code.claude.com/docs/en/cli-reference
- https://developers.openai.com/codex/config-advanced/
