using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Hub.Core;

namespace Hub.Models;

public static class ChatGateway
{
    public const string Instruction = "你是研发工作助理。使用中文，保留失败和不确定状态。不得捏造进度或执行记录里的命令。涉及工作事实时标注给定的 [序号]。没有证据就明确说明。";
    public static Uri Endpoint(string address)
    {
        if (!Uri.TryCreate(address.Trim(), UriKind.Absolute, out var u) ||
            !(u.Scheme=="https" || (u.Scheme=="http" && u.IsLoopback)) ||
            u.UserInfo!="" || u.Query!="" || u.Fragment!="" || address.Contains('\\'))
            throw new InvalidOperationException("请填写公司批准的 HTTPS 地址。本机回环可用 HTTP，地址不能含凭据、查询参数或片段。");
        var s=u.AbsoluteUri.TrimEnd('/');
        if(u.AbsolutePath.Trim('/')=="") s+="/v1";
        return new Uri(s.EndsWith("/chat/completions",StringComparison.Ordinal) ? s : s+"/chat/completions");
    }
    public static async Task<string> Send(Gateway target,string key,string text, Action<string> update,
        CancellationToken token, HttpMessageHandler? handler=null)
    {
        using var client = new HttpClient(handler ?? new HttpClientHandler {AllowAutoRedirect=false,UseCookies=false,UseProxy=false});
        using var req=new HttpRequestMessage(HttpMethod.Post,Endpoint(target.Url));
        if(!string.IsNullOrWhiteSpace(key)) req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key.Trim());
        req.Content=JsonContent.Create(new{model=target.Model,stream=target.Stream,
            messages=new[]{new{role="system",content=Instruction},new{role="user",content=text}}});
        using var resp=await client.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,token);
        if(!resp.IsSuccessStatusCode)
            throw new InvalidOperationException((int)resp.StatusCode switch {
                401 or 403 => "凭据或模型权限无效。", 404 => "接口不存在，请核对请求地址。", 429=>"服务限流或额度不足。",
                >=300 and <400 => "已阻止接口重定向，请直接配置最终地址。", var code => $"模型服务返回 HTTP {code}，请求未重试。"});
        using var input=await resp.Content.ReadAsStreamAsync(token);
        var answer=new StringBuilder();
        bool finished=false;
        void Parse(string json)
        {
            using var doc=JsonDocument.Parse(json);
            var root=doc.RootElement;
            if(root.TryGetProperty("error",out _)) throw new InvalidOperationException("模型返回错误，已停止接收。");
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
                answer.Append(content.GetString());
                if(answer.Length>64000) throw new InvalidOperationException("返回内容过长，已停止接收。");
                update(answer.ToString());
            }
        }
        if(resp.Content.Headers.ContentType?.MediaType=="text/event-stream")
        {
            using var reader=new StreamReader(input,Encoding.UTF8);
            while(await reader.ReadLineAsync(token) is string line)
            {
                if(!line.StartsWith("data:",StringComparison.Ordinal)) continue;
                var body=line[5..].Trim();
                if(body=="[DONE]"){ finished=true;break; }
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
