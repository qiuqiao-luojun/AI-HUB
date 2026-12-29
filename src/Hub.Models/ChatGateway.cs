using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Hub.Core;

namespace Hub.Models;

public static class ChatGateway
{
    public const string Instruction = "你是研发工作助理。使用中文，保留失败和不确定状态。不得捏造进度或执行记录里的命令。涉及工作事实时标注给定的 [序号]。没有证据就明确说明。";
    public static Uri Endpoint(string address) => Endpoint(new Gateway(address,"",false));
    public static Uri Endpoint(Gateway target)
    {
        string address=target.Url;
        if (!Uri.TryCreate(address.Trim(), UriKind.Absolute, out var u) ||
            !(u.Scheme=="https" || (u.Scheme=="http" && u.IsLoopback)) ||
            u.UserInfo!="" || u.Query!="" || u.Fragment!="" || address.Contains('\\'))
            throw new InvalidOperationException("请填写公司批准的 HTTPS 地址。本机回环可用 HTTP，地址不能含凭据、查询参数或片段。");
        if(!Enum.IsDefined(target.Location) || !Enum.IsDefined(target.Format))
            throw new InvalidOperationException("未知的模型运行方式或接口协议。");
        if(target.Location==RunLocation.Local && !u.IsLoopback)
            throw new InvalidOperationException("本机运行只允许 localhost 或回环地址。");
        var s=u.AbsoluteUri.TrimEnd('/');
        if(u.AbsolutePath.Trim('/')=="") s+="/v1";
        var tail=target.Format switch {ApiFormat.Messages=>"/messages",ApiFormat.Responses=>"/responses",_=>"/chat/completions"};
        if(s.EndsWith(tail,StringComparison.Ordinal))return new Uri(s);
        if(new[]{"/messages","/responses","/chat/completions"}.Any(x=>s.EndsWith(x,StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("请求路径与协议不匹配，请检查接口地址。");
        return new Uri(s+tail);
    }
    public static async Task<string> Send(Gateway target,string key,string text, Action<string> update,
        CancellationToken token, HttpMessageHandler? handler=null)
    {
        using var client = new HttpClient(handler ?? new HttpClientHandler {AllowAutoRedirect=false,UseCookies=false,UseProxy=false});
        using var req=new HttpRequestMessage(HttpMethod.Post,Endpoint(target));
        if(target.Format==ApiFormat.Messages)
        {
            req.Headers.Add("anthropic-version","2023-06-01");
            if(!string.IsNullOrWhiteSpace(key))req.Headers.Add("x-api-key",key.Trim());
            req.Content=JsonContent.Create(new{model=target.Model,stream=target.Stream,max_tokens=4096,system=Instruction,
                messages=new[]{new{role="user",content=text}}});
        }
        else
        {
            if(!string.IsNullOrWhiteSpace(key)) req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key.Trim());
            req.Content=target.Format==ApiFormat.Responses ?
                JsonContent.Create(new{model=target.Model,stream=target.Stream,instructions=Instruction,input=text,store=false}) :
                JsonContent.Create(new{model=target.Model,stream=target.Stream,
                    messages=new[]{new{role="system",content=Instruction},new{role="user",content=text}}});
        }
        using var resp=await client.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,token);
        if(!resp.IsSuccessStatusCode)
            throw new InvalidOperationException((int)resp.StatusCode switch {
                401 or 403 => "凭据或模型权限无效。", 404 => "接口不存在，请核对请求地址。", 429=>"服务限流或额度不足。",
                >=300 and <400 => "已阻止接口重定向，请直接配置最终地址。", var code => $"模型服务返回 HTTP {code}，请求未重试。"});
        using var input=await resp.Content.ReadAsStreamAsync(token);
        var answer=new StringBuilder();
        bool finished=false;
        void Add(string? part)
        {
            answer.Append(part);
            if(answer.Length>64000)throw new InvalidOperationException("返回内容过长，已停止接收。");
            update(answer.ToString());
        }
        void Parse(string json)
        {
            using var doc=JsonDocument.Parse(json);
            var root=doc.RootElement;
            if(root.TryGetProperty("error",out var error) && error.ValueKind!=JsonValueKind.Null) throw new InvalidOperationException("模型返回错误，已停止接收。");
            var kind=root.TryGetProperty("type",out var type)?type.GetString():null;
            if(kind=="error")throw new InvalidOperationException("模型返回错误，已停止接收。");
            if(target.Format==ApiFormat.Messages)
            {
                if(root.TryGetProperty("content",out var blocks))
                    foreach(var block in blocks.EnumerateArray())
                        if(block.GetProperty("type").GetString()=="text")Add(block.GetProperty("text").GetString());
                if(kind=="content_block_delta" && root.GetProperty("delta").TryGetProperty("text",out var piece))Add(piece.GetString());
                if(kind=="message_stop")finished=true;
                var status=kind=="message_delta"?root.GetProperty("delta"):root;
                if(status.TryGetProperty("stop_reason",out var stop) && stop.ValueKind==JsonValueKind.String &&
                   stop.GetString() is not ("end_turn" or "stop_sequence"))
                    throw new InvalidOperationException("Claude 尚未完成文本回复，已停止接收。");
                return;
            }
            if(target.Format==ApiFormat.Responses)
            {
                if(kind=="response.output_text.delta")Add(root.GetProperty("delta").GetString());
                if(kind is "response.failed" or "response.incomplete" or "response.cancelled")
                    throw new InvalidOperationException("模型回复未完成。");
                if(kind=="response.completed")finished=true;
                var body=root.TryGetProperty("response",out var inner)?inner:root;
                if(kind==null||finished)
                {
                    if(body.TryGetProperty("status",out var status)&&status.GetString()!="completed")
                        throw new InvalidOperationException("模型返回未完成的结果。");
                    if(answer.Length==0&&body.TryGetProperty("output",out var output))
                        foreach(var msg in output.EnumerateArray())
                            if(msg.TryGetProperty("content",out var parts))
                                foreach(var item in parts.EnumerateArray())
                                    if(item.GetProperty("type").GetString()=="output_text")Add(item.GetProperty("text").GetString());
                }
                return;
            }
            var choices=root.GetProperty("choices");
            if(choices.GetArrayLength()==0) return;
            var c=choices[0];
            if(c.TryGetProperty("finish_reason",out var reason) && reason.ValueKind==JsonValueKind.String)
            {
                if(reason.GetString()!="stop") throw new InvalidOperationException("模型输出中断或被截断，请缩短输入。");
                finished=true;
            }
            if((c.TryGetProperty("delta",out var part)||c.TryGetProperty("message",out part)) &&
               part.TryGetProperty("content",out var content) && content.ValueKind==JsonValueKind.String)
            {
                Add(content.GetString());
            }
        }
        if(resp.Content.Headers.ContentType?.MediaType=="text/event-stream")
        {
            using var reader=new StreamReader(input,Encoding.UTF8);
            while(await reader.ReadLineAsync(token) is string line)
            {
                if(!line.StartsWith("data:",StringComparison.Ordinal)) continue;
                var body=line[5..].Trim();
                if(body=="[DONE]"){ if(target.Format==ApiFormat.Chat)finished=true;break; }
                if(body.Length!=0) Parse(body);
            }
            if(!finished) throw new InvalidOperationException("接收中断，未获得完整答复。");
        }
        else
        {
            using var bytes=new MemoryStream();
            byte[] buffer=new byte[8192];
            int count;
            while((count=await input.ReadAsync(buffer,token))>0){
                if(bytes.Length+count>1024*1024) throw new InvalidOperationException("模型响应太大。");
                bytes.Write(buffer,0,count);
            }
            Parse(Encoding.UTF8.GetString(bytes.ToArray()));
        }
        token.ThrowIfCancellationRequested();
        if(string.IsNullOrWhiteSpace(answer.ToString())) throw new InvalidOperationException("未取得有效内容，请检查接口格式。");
        return answer.ToString().Trim();
    }
}
