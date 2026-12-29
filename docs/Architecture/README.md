# 当前模块

桌面位于 Hub.Desktop，Journal.cs 处理工作记录，Tasks.cs 处理预览、授权、问答和草稿，Settings.cs 管理分身及连接。Hub.Core 的 Workspace.cs 定义资料和单次 Review，Hub.Storage 的 LocalJournal 负责 SQLite 并发版本校验。Hub.Models 的 ChatGateway 处理 Chat Completions 请求与流式返回。其余 Agent、连接器、独立权限提供器与记忆接口为下一阶段预留。

正式部署需要服务端校验。当前应用只在单机内检查项目、日期、类型、内容快照和接收目标，单次授权最长 5 分钟。聊天和草稿分别授权。模型调用取消只能中断后续接收，无法撤回已经发出的请求。
