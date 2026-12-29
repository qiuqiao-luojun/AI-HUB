using Hub.Agents;
using Hub.Core;
using Hub.Models;
using System.Text;
using System.IO.Compression;
using System.Text.Json;
using System.Security.Cryptography;
using System.Net;

namespace Hub.Integration;
internal static partial class Program
{
    internal static Approval Fixture(string folder,PackageSpec item,bool unsafePath=false)
    {
        Directory.CreateDirectory(folder);
        var path=PackageCenter.Archive(folder,item);
        using(var archive=ZipFile.Open(path,ZipArchiveMode.Create))
        {
            void Write(string name,string body){
                var f=archive.CreateEntry(name);
                using var s=f.Open();s.Write(Encoding.UTF8.GetBytes(body));
            }
            Write(item.Entry,"NON EXECUTABLE TEST DATA");
            if(item.Model!=null)Write("model.gguf","GGUF TEST ONLY");
            if(unsafePath)Write("../outside","test");
        }
        string hash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        var record=new Approval(item.Id,"1.0",hash,"Fixture","win-x64");
        File.WriteAllText(Path.Combine(folder,item.Id+".json"),JsonSerializer.Serialize(record));
        return record;
    }
    public static async Task More()
    {
        var ws=Workspace.Example();
        var a=new Gateway("https://first.invalid","one",false){Provider="Claude",Format=ApiFormat.Messages,Id="a",ChatAllowed=true};
        var b=new Gateway("https://second.invalid","two",false){Provider="ChatGPT",Format=ApiFormat.Responses,Id="b",ReportAllowed=true};
        var state=ws.Choose(a).Choose(b).Choose(a);
        Pass("two saved connections",state.Connections().Length==2 && state.Others.Single()==b && state.Forget("a").Target==b);
        state=state with{Person=state.Person with{CanSend=true}};
        var date=DateTime.Today;
        var now=DateTimeOffset.UtcNow;
        string[] ids=[ws.Entries[0].Id];
        Reject("model cannot draft",()=>new Review(state,date,ids,true,"",now));
        Reject("model cannot read records",()=>new Review(state,date,ids,true,"question",now));
        var task=new Review(state,date,[],true,"question",now);
        Reject("switch revokes grant",()=>task.Approve(state.Choose(b),true,now));
        Reject("local cannot use external HTTPS",()=>ChatGateway.Endpoint(a with {Location=RunLocation.Local}));
        Reject("protocol mismatch",()=>ChatGateway.Endpoint(a with{Url="https://service.invalid/v1/responses"}));
        foreach(var item in new[]{a,b})foreach(var stream in new[]{false,true})
        {
            var response=await ChatGateway.Send(item with{Stream=stream},"fake","query",_=>{},default,new Reply(item.Format,stream));
            Pass(item.Format+(stream?" stream":" JSON"),response=="ok");
        }
        var legacy=JsonSerializer.Deserialize<Workspace>("""{"Person":{"Name":"A","Project":"B","Role":"C","Allowed":[],"CanSend":true},"Target":{"Url":"https://server.invalid","Model":"test","Stream":true},"Entries":[],"Reports":[]}""")!;
        Pass("legacy config retained with no model permissions",legacy.Connections().Length==1 && !legacy.Target.ChatAllowed&&!legacy.Target.ReportAllowed&&legacy.Target.SourceMask==0);
        var root=Directory.CreateDirectory(Path.Combine(Environment.CurrentDirectory,".local","HubInstall-"+Guid.NewGuid().ToString("N"))).FullName;
        var folder=Path.Combine(root,"catalog");var output=Path.Combine(root,"out");
        var agent=PackageCenter.Tools.Single(x=>x.Id=="codex");var local=PackageCenter.Tools.Single(x=>x.Id=="qwen");
        var tool=Fixture(folder,agent);var llm=Fixture(folder,local);
        var installed=await PackageCenter.Install(folder,agent,tool,output,null,default);
        Pass("agent extracted",File.Exists(Path.Combine(installed.Folder,agent.Entry)));
        try{await PackageCenter.Install(folder,agent,tool,output,null,default);throw new Exception("overwritten");}
        catch(InvalidOperationException){Pass("no overwrite",true);}
        var result=await PackageCenter.Install(folder,local,llm,output,null,default);
        Pass("model + runtime",File.ReadAllText(Path.Combine(result.Folder,"Start-Local.cmd")).Contains("127.0.0.1")&&File.Exists(Path.Combine(result.Folder,"model.gguf")));
        Pass("installed package",LocalInventory.Check(local,result.Folder).Found);
        File.WriteAllText(Path.Combine(result.Folder,"model.gguf"),"XXXX");
        Pass("invalid weights",LocalInventory.Check(local,result.Folder).Incomplete);
        File.Delete(Path.Combine(result.Folder,"model.gguf"));
        Pass("missing weights",!LocalInventory.Check(local,result.Folder).Found);
        Pass("uninstalled package",LocalInventory.Check(local,null).Label=="未安装");
        var blocked=PackageCenter.Tools.First(x=>x.Id=="glm");
        var record=Fixture(folder,blocked,true);
        try{await PackageCenter.Install(folder,blocked,record,output,null,default);throw new Exception("unsafe path");}
        catch(InvalidDataException){Pass("unsafe entry refused",!File.Exists(Path.Combine(output,"outside")));}
        File.AppendAllText(PackageCenter.Archive(folder,blocked),"changed");
        try{await PackageCenter.Install(folder,blocked,record,output,null,default);throw new Exception("tamper");}
        catch(InvalidDataException){Pass("corrupt archive refused",!Directory.Exists(Path.Combine(output,"glm-1.0")));}
        Pass("missing approval",PackageCenter.Inspect(folder,PackageCenter.Tools.Last())==null);
        foreach(var file in Directory.GetFiles(root,"*",SearchOption.AllDirectories))File.Delete(file);
        foreach(var dir in Directory.GetDirectories(root,"*",SearchOption.AllDirectories).OrderByDescending(x=>x.Length))Directory.Delete(dir);
        Directory.Delete(root);
    }
}

sealed class Reply(ApiFormat format, bool streamed):HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
    {
        using var data=JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
        var doc=data.RootElement;
        var path=request.RequestUri!.AbsolutePath;
        bool messages=format==ApiFormat.Messages;
        bool valid=messages
            ? path=="/v1/messages" && request.Headers.GetValues("x-api-key").Single()=="fake" && request.Headers.Authorization==null &&
               doc.TryGetProperty("max_tokens",out _) && doc.GetProperty("messages").GetArrayLength()==1
            : path=="/v1/responses" && request.Headers.Authorization?.Parameter=="fake" &&
              !doc.GetProperty("store").GetBoolean() && doc.GetProperty("input").GetString()=="query";
        if(!valid) throw new Exception("Invalid protocol");
        var body=messages?"""{"type":"message","content":[{"type":"text","text":"ok"}],"stop_reason":"end_turn"}""":
                          """{"status":"completed","error":null,"output":[{"content":[{"type":"output_text","text":"ok"}]}]}""";
        if(streamed)body=messages?"data: {\"type\":\"content_block_delta\",\"delta\":{\"type\":\"text_delta\",\"text\":\"ok\"}}\n\ndata: {\"type\":\"message_stop\"}\n":
            "data: {\"type\":\"response.output_text.delta\",\"delta\":\"ok\"}\n\ndata: {\"type\":\"response.completed\",\"response\":{\"status\":\"completed\"}}\n";
        return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(body,Encoding.UTF8,streamed?"text/event-stream":"application/json")};
    }
}
