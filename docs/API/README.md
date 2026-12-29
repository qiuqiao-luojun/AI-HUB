# 模型接口

实现见 Hub.Models/ChatGateway.cs。支持 Chat Completions。空路径补 /v1/chat/completions，版本路径补 /chat/completions，完整路径直接使用。只发送 system 与 user 两段文本，响应支持 choices[0].message.content 或 SSE 的 delta.content。超时 90 秒。默认禁止自动重定向、代理和 Cookie，API Key 只进入 Bearer 请求头。
