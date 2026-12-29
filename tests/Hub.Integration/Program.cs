using System.Net;
using System.Text;
using Hub.Core;
using Hub.Models;
using Hub.Storage;
using Avalonia;

namespace Hub.Integration;

internal static partial class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        Console.OutputEncoding=Encoding.UTF8;
        if(args.Contains("--ui"))
            return AppBuilder.Configure<SmokeApp>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
        Checks().GetAwaiter().GetResult();return 0;
    }
    static void Pass(string name,bool ok)
    {
        if(!ok)throw new Exception("FAIL "+name);
        Console.WriteLine("PASS "+name);
    }
    static void Reject(string name,Action call)
    {
        try{call();}catch(Exception e) when(e is UnauthorizedAccessException or InvalidOperationException){Pass(name,true);return;}
        throw new Exception("Not denied: "+name);
    }
    static async Task Checks()
    {
        await More();
        var ws=Workspace.Example();
        var now=DateTimeOffset.UtcNow;
        var day=DateTime.Today;
        string id=ws.Entries[0].Id;
        Review One()=>new(ws,day,[id],false,"",now);
        var task=One();
        task.Approve(ws,true,now);
        Pass("no invented results",task.LocalReport().Contains("缺少测试证据")&&!task.Payload.Contains("Rev.B"));
        Reject("single use",()=>task.Approve(ws,true,now));
        Reject("denied",()=>One().Approve(ws,false,now));
        Reject("expired",()=>One().Approve(ws,true,now.AddMinutes(5)));
        Reject("revoked",()=>One().Approve(ws with {Person=ws.Person with{Allowed=[]}},true,now));
        Reject("project",()=>new Review(ws with{Person=ws.Person with{Project="other"}},day,[id],false,"",now));
        Reject("date",()=>new Review(ws,day.AddDays(-1),[id],false,"",now));
        Reject("empty",()=>new Review(ws,day,[],false,"",now));
        Reject("duplicate",()=>new Review(ws,day,[id,id],false,"",now));
        Reject("edited",()=>One().Approve(ws with {Entries=[ws.Entries[0] with{Text="different"}]},true,now));
        Reject("no model permission",()=>new Review(ws,day,[id],true,"",now));
        var target=new Gateway("https://test.invalid/v1","dummy",true){ChatAllowed=true,ReportAllowed=true,SourceMask=31};
        var enabled=ws with{Person=ws.Person with {CanSend=true},Target=target};
        Reject("recipient changed",()=>new Review(enabled,day,[id],true,"",now)
            .Approve(enabled with{Target=target with{Model="other"}},true,now));
        Reject("cleartext remote",()=>ChatGateway.Endpoint("http://test.invalid"));
        Reject("credentials in URL",()=>ChatGateway.Endpoint("https://test.invalid/v1?key=a"));
        Pass("local endpoint",ChatGateway.Endpoint("http://localhost:8080").AbsolutePath=="/v1/chat/completions");
        var folder=Directory.CreateTempSubdirectory("HubTest-");
        string path=Path.Combine(folder.FullName,"scratch.db");
        var db=new LocalJournal(path);
        db.Save(ws);
        var second=new LocalJournal(path);
        Pass("SQLite reload",second.Read<Workspace>()!.Entries[1]==ws.Entries[1]);
        db.Save(ws with{Reports=[new Report(id,ws.Person.Project,day,task.LocalReport(),[id],"template")]});
        Pass("report saved",new LocalJournal(path).Read<Workspace>()!.Reports.Single().Sources.Single()==id);
        Reject("stale grant",second.EnsureCurrent);
        Reject("stale update",()=>second.Save(ws));
        File.Delete(path);folder.Delete();
        var mock=new Mock("application/json","{\"choices\":[{\"message\":{\"content\":\"ok\"}}]}");
        var result=await ChatGateway.Send(target with{Stream=false},"dummy",task.Payload,_=>{},default,mock);
        Pass("JSON",result=="ok"&&mock.Valid);
        var sse="data: {\"choices\":[{\"delta\":{\"content\":\"a\"}}]}\n\ndata: {\"choices\":[{\"delta\":{\"content\":\"b\"}}]}\n\ndata: [DONE]\n";
        var updates=new List<string>();
        var stream=await ChatGateway.Send(target,"dummy","question",updates.Add,default,new Mock("text/event-stream",sse));
        Pass("SSE",stream=="ab" && updates.SequenceEqual(["a","ab"]));
        try{await ChatGateway.Send(target,"dummy","question",_=>{},default,new Mock("text/event-stream",sse[..sse.LastIndexOf("data:",StringComparison.Ordinal)]));throw new Exception("partial accepted");}
        catch(InvalidOperationException){Pass("reject partial response",true);}
    }
}
sealed class Mock(string type,string data):HttpMessageHandler
{
    public bool Valid;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
    {
        var raw=await request.Content!.ReadAsStringAsync(token);
        Valid=request.RequestUri!.AbsolutePath=="/v1/chat/completions" && request.Headers.Authorization?.Parameter=="dummy" && !raw.Contains("Rev.B");
        return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(data,Encoding.UTF8,type)};
    }
}
