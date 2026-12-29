using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using Map=System.Collections.Generic.Dictionary<string,object>;
namespace Hub {
class Checks {
 static string path;
 static void Log(string text)=>File.AppendAllText(path,text+"\r\n");
 static void Ok(bool b,string text){if(!b)throw new Exception(text);Log("PASS "+text);}
 static void Shot(Desk w,string name){
  var panel=(FrameworkElement)w.Content;w.Content=null;var page=new System.Windows.Controls.ContentControl{Content=panel,FontFamily=w.FontFamily,FontSize=14};page.Measure(new Size(1200,760));page.Arrange(new Rect(0,0,1200,760));page.UpdateLayout();
  var b=new RenderTargetBitmap(1200,760,96,96,PixelFormats.Pbgra32);b.Render(page);
  var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(b));using(var f=File.Create(Path.Combine(State.Root,name+".png")))e.Save(f);
 }
 public static void Test(Application app){
  State.Root=Path.Combine(Environment.CurrentDirectory,"check");Directory.CreateDirectory(State.Root);
  path=Path.Combine(State.Root,"test.log");File.WriteAllText(path,"");
  try{
   var s=State.Sample();var t=s.People;var r=s.Rooms[0];
   Ok(Meeting.Targets("@DeepSeek Harness @Claude 评价",t).Count==2&&Meeting.Targets("@all 问题",t).Count==3&&Meeting.Targets("@chatgpt hi",t).Single()==t[0],"mentions, aliases and multi-word names");
   bool refused=false;try{Meeting.Targets("@missing 未知",t);}catch{refused=true;}Ok(refused,"never bill all on unknown mention");
   Shot(new Desk(s),"empty");
   var hist=new List<string>();
   Func<Member,string,CancellationToken,Task<string>> ask=(m,input,ct)=>{hist.Add(input);return Task.FromResult("测试回复 / "+m.Name+" · "+m.Model);};
   Action<int> run=mode=>Meeting.Run(r,t,"@all 评审方案",mode,ask,_=>{},()=>{},CancellationToken.None).GetAwaiter().GetResult();
   run(2);Ok(hist.Count==6&&hist.Take(3).All(x=>!x.Contains("测试回复"))&&hist.Skip(3).All(x=>t.All(y=>x.Contains("测试回复 / "+y.Name))),"independent fanout and cross review");
   Shot(new Desk(s),"review");hist.Clear();r.Log.Clear();run(1);
   Ok(!hist[0].Contains("测试回复")&&hist[1].Contains("测试回复 / ChatGPT")&&hist[2].Contains("测试回复 / DeepSeek"),"sequential visibility");
   var other=new Room();Ok(!Meeting.Prompt(other,t[2],other.Log,"new",false).Contains("测试回复"),"group isolation");
   try{t[0].Secret=J.Protect("local-test-123");s.Save();s.Save();Ok(!File.ReadAllText(State.PathDb).Contains("local-test-123")&&J.Open(State.Load().People[0].Secret)=="local-test-123","DPAPI and atomic storage");}
   catch(System.Security.Cryptography.CryptographicException ex){Log("BLOCK DPAPI "+ex.Message);}
   Ok(Provider.Parse("{\"output\":[{\"content\":[{\"text\":\"yes\"}]}]}")=="yes"&&Provider.Parse("{\"choices\":[{\"message\":{\"content\":\"OK\"}}]}")=="OK"&&Provider.Parse("{\"content\":[{\"text\":\"OK\"}]}")=="OK","three provider response codecs");
   foreach(var a in t)Log(a.Engine+" "+Engines.Find(a.Engine));
   foreach(var e in Member.Engines.Skip(1)){
    if(Engines.Find(e)==null){Log("MISSING "+e);continue;}
    try{Log(e+" "+Engines.Version(e,new CancellationTokenSource(10000).Token).GetAwaiter().GetResult());}catch(Exception ex){Log("BLOCK "+ex.Message);}
   }
   using(var b=new Bridge((sys,txt)=>Task.FromResult("success"))){
    var m=J.Read<Map>("{\"system\":[{\"type\":\"text\",\"text\":\"Agent\"}],\"messages\":[{\"role\":\"user\",\"content\":\"AI-HUB-DJI 你好\"}]}");
    Ok(b.Process(m,false).Result=="success"&&Bridge.Pack(false,true,"x","你好").Contains("message_stop")&&Bridge.Pack(true,true,"x","OK").Contains("response.completed"),"bridge extraction and SSE serialization");
   }
   
   if(Environment.GetCommandLineArgs().Contains("--probe")){
    foreach(var engine in Member.Engines.Skip(1)){
     if(Engines.Find(engine)==null)continue;
     var member=t[1].Copy();member.Engine=engine;
     try{
      using(var cts=new CancellationTokenSource(18000)){
       var reply=Engines.Cli(member,"AI-HUB-DJI offline integration probe. Reply OK.",(sys,question)=>Task.FromResult("TEST-OK"),cts.Token).GetAwaiter().GetResult();
       Ok(reply.Contains("TEST-OK"),engine+" local CLI");
      }
     }catch(Exception err){Log("BLOCK "+engine+" "+err.Message);}
    }
   }
   
   var failed=new Room();Meeting.Run(failed,t,"review",2,(a,inbox,c)=>a==t[1]?Task.FromException<string>(new Exception("expected")):Task.FromResult("answer"),_=>{},()=>{},CancellationToken.None).GetAwaiter().GetResult();
   Ok(failed.Log.Count==6&&failed.Log.Count(m=>m.Error)==1&&failed.Log.Count(m=>m.Tag.StartsWith("互评"))==2,"partial failures isolated and successful peers review");
   using(var cts=new CancellationTokenSource()){
    var cancelled=new Room();try{Meeting.Run(cancelled,t,"test",0,(a,inbox,c)=>{cts.Cancel();return Task.FromResult("unwanted");},_=>{},()=>{},cts.Token).GetAwaiter().GetResult();}catch(OperationCanceledException){}
    Ok(cancelled.Log.Count==1,"cancellation does not append late answers");
   }
   using(var bridge=new Bridge((sys,msg)=>{if(!sys.Contains("Codex")||!msg.Contains("测评"))throw new Exception("wrong text");return Task.FromResult("已收到");})){
    var body=J.Read<Map>(J.S(new{instructions="Codex",input=new[]{new{role="user",content=new[]{new{type="input_text",text="AI-HUB-DJI 测评"}}}}}));
    Ok(bridge.Process(body,true).Result=="已收到","Codex Responses request to API text");
    Ok(bridge.Process(new Map(),true).Result=="OK","background requests not billed");
   }
   var ms=new MemoryStream(Encoding.ASCII.GetBytes("2\r\nab\r\n3\r\n123\r\n0\r\n\r\n"));
   Ok(Bridge.Body(ms,new Dictionary<string,string>{{"Transfer-Encoding","chunked"}})=="ab123","chunked body");
   Ok(t[1].Endpoint()=="https://api.deepseek.com/chat/completions"&&t[0].Endpoint()=="https://api.openai.com/v1/responses","service URLs");
   var fake=Path.Combine(State.Root,"fixture");var pkg=Path.Combine(fake,"node_modules","@deepseek-ai","dsh");Directory.CreateDirectory(pkg);
   File.WriteAllText(Path.Combine(pkg,"package.json"),"{\"bin\":{\"dsh\":\"boot.mjs\"}}");File.WriteAllText(Path.Combine(pkg,"boot.mjs"),"");
   Ok(Engines.PkgBin(fake,"DeepSeek Harness")==Path.Combine(pkg,"boot.mjs"),"npm entry point discovery (fixture)");
   
   foreach(var codex in new[]{true,false}){
    int calls=0;
    using(var b=new Bridge((sys,prompt)=>{calls++;return Task.FromResult("测试文字");})){
     foreach(bool authorized in new[]{false,true,true}){
      string body=codex?"{\"stream\":true,\"input\":\"AI-HUB-DJI 请评审\"}":"{\"stream\":true,\"messages\":[{\"role\":\"user\",\"content\":[{\"type\":\"text\",\"text\":\"AI-HUB-DJI 请评审\"}]}]}";
      var header="POST /v1/"+(codex?"responses":"messages?beta=true")+" HTTP/1.1\r\n"+(codex?"Authorization: Bearer ":"X-Api-Key: ")+(authorized?b.Token:"invalid")+"\r\nContent-Length: "+Encoding.UTF8.GetByteCount(body)+"\r\n\r\n";
      var bytes=Encoding.UTF8.GetBytes(header+body);
      var wire=new MemoryStream();wire.Write(bytes,0,bytes.Length);wire.Position=0;
      b.Exchange(wire).GetAwaiter().GetResult();
      var output=Encoding.UTF8.GetString(wire.ToArray()).Substring(authorized?(header+body).Length:header.Length);
      if(authorized?!output.Contains("测试文字")||!output.Contains(codex?"response.completed":"message_stop"):!output.StartsWith("HTTP/1.1 403"))throw new Exception("bridge protocol "+output.Clip(1700));
     }
     Ok(calls==1,"HTTP "+(codex?"Responses":"Messages")+" auth, UTF-8, reply and retry deduplication (memory streams)");
    }
   }
   Log("FINISHED");
  }catch(Exception ex){Log("FAIL "+ex);Environment.ExitCode=2;}
 }
}
}
