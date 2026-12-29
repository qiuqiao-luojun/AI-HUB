# 模型连接

支持 Chat Completions、OpenAI Responses 和 Claude Messages 的文本 JSON 或 SSE 回复。DeepSeek 等服务通过 Chat Completions 兼容网关，ChatGPT 与 Codex 预选 Responses，Claude 预选 Messages。模板可切换协议。所有模型均需使用用户获准的实际服务地址和模型 ID。ChatGPT 网页账户不用于鉴权。没有预置公网地址、自动回退或自动重试。

HTTPS 地址空路径会补 /v1，随后按协议补 /chat/completions、/responses 或 /messages。填写完整请求地址时按原路径使用。本机模式只接受回环地址。仅回环允许 HTTP。Chat 和 Responses 使用 Bearer，Messages 使用 x-api-key。密钥按连接 ID 在当前会话隔离，不写入数据库。

通过 Review 逐项核验用途、资料、分身权限、项目、日期与任务确认。普通问答可以不带工作记录；启用了日报用途还需至少一种已授权的资料。分身职责和本次问题会出现在确认预览。API 设置中的测试走固定内容，需单独确认。
