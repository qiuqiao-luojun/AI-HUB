using System;
using System.Net;
using System.Net.Sockets;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Map=System.Collections.Generic.Dictionary<string,object>;
namespace Hub {
// An invocation-scoped loopback adaptor. Only text is allowed through in both directions.
class Bridge : IDisposable {
 readonly TcpListener listener=new TcpListener(IPAddress.Loopback,0);
 public readonly string Token="sk-"+J.Id();
 public string Url;public string Problem,Answer;
 readonly Func<string,string,Task<string>> invoke;
 readonly object gate=new object();
 Task<string> once;
 readonly CancellationTokenSource stop=new CancellationTokenSource();
 public Bridge(Func<string,string,Task<string>> call){
  invoke=call;listener.Start();Url="http://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port;
  _=Accept();
 }
 public void Dispose(){stop.Cancel();listener.Stop();}
 async Task Accept(){
  try{while(!stop.IsCancellationRequested){var c=await listener.AcceptTcpClientAsync();_=Task.Run(()=>Handle(c));}}catch(Exception){}
 }
 static string Line(Stream s){
  var b=new List<byte>();int x;
  while((x=s.ReadByte())!=10){if(x<0||b.Count>16384)throw new IOException();if(x!=13)b.Add((byte)x);}
  return Encoding.ASCII.GetString(b.ToArray());
 }
 static void Take(Stream s,MemoryStream buf,int n){
  if(n<0||n+buf.Length>8*1024*1024)throw new IOException();
  byte[] b=new byte[8192];while(n>0){int cnt=s.Read(b,0,Math.Min(n,b.Length));if(cnt==0)throw new IOException();buf.Write(b,0,cnt);n-=cnt;}
 }
 internal static string Body(Stream s,Dictionary<string,string> h){
  var b=new MemoryStream();
  if(h.TryGetValue("Transfer-Encoding",out string te)&&te.ToLowerInvariant()=="chunked"){
   for(;;){int n=Convert.ToInt32(Line(s).Split(';')[0],16);if(n==0)break;Take(s,b,n);Line(s);}
  }else Take(s,b,int.Parse(h["Content-Length"]));
  return Encoding.UTF8.GetString(b.ToArray());
 }
 static void Write(Stream s,string body,bool stream=false,int code=200){
  var bytes=Encoding.UTF8.GetBytes(body);
  var head=Encoding.ASCII.GetBytes("HTTP/1.1 "+code+(code==200?" OK":" Error")+"\r\nContent-Type: "+(stream?"text/event-stream":"application/json")+"; charset=utf-8\r\nConnection: close\r\nContent-Length: "+bytes.Length+"\r\n\r\n");
  s.Write(head,0,head.Length);s.Write(bytes,0,bytes.Length);s.Flush();
 }
 async Task Handle(TcpClient c){
  using(c)using(stop.Token.Register(c.Close)){
   try{
    c.ReceiveTimeout=15000;await Exchange(c.GetStream());
   }catch(Exception e){if(!stop.IsCancellationRequested&&Problem==null)Problem="本地桥接异常 · "+e.Message;}
  }
 }
 internal async Task Exchange(Stream s){
    var first=Line(s).Split(' ');var path=first[1].Split('?')[0];
    var h=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    for(int i=0;i<128;i++){var l=Line(s);if(l=="")break;int p=l.IndexOf(':');h[l.Substring(0,p)]=l.Substring(p+1).Trim();}
    if(!(h.TryGetValue("x-api-key",out var k)&&k==Token||h.TryGetValue("authorization",out var auth)&&auth=="Bearer "+Token)){Write(s,"{}",false,403);return;}
    if(path.EndsWith("/models")){Write(s,"{\"data\":[],\"object\":\"list\"}");return;}
    if(first[0]!="POST"){Write(s,"{}",false,404);return;}
    if(h.ContainsKey("Expect")){var raw=Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");s.Write(raw,0,raw.Length);}
    string body=Body(s,h);
    if(path.EndsWith("/count_tokens")){Write(s,J.S(new{input_tokens=body.Length/3+1}));return;}
    bool codex=path.EndsWith("/responses");
    if(!codex&&!path.EndsWith("/messages")){Write(s,"{}",false,404);return;}
    string answer;
    var request=J.Read<Map>(body);
    try{answer=await Process(request,codex);}catch(Exception ex){Problem=ex.Message;Write(s,"{\"type\":\"error\",\"error\":{\"type\":\"invalid_request_error\",\"message\":\"Hub upstream failed\"}}",false,400);return;}
    bool stream=true.Equals(request.Get("stream"));
    Write(s,Pack(codex,stream,request.Str("model"),answer),stream);
 }
 static string Plain(object data)=>data as string??string.Join("\n",data.Items().Select(x=>x.Str("text")).Where(t=>t!=""));
 internal async Task<string> Process(Map req,bool codex){
  string system=Plain(req.Get(codex?"instructions":"system"));
  var input=req.Get(codex?"input":"messages");
  var user=new List<string>();
  if(input is string st)user.Add(st);
  foreach(var it in input.Items()){
   string t=Plain(it.Get("content"));
   if(it.Str("role")=="developer"||it.Str("role")=="system")system+="\n"+t;
   else if(it.Str("role")=="user")user.Add(t);
  }
  var prompt=string.Join("\n",user);
  // Never bill background title, classification or model probing calls.
  if(!prompt.Contains("AI-HUB-DJI"))return "OK";
  system+="\nYou are participating in a text-only AI-HUB-DJI meeting. Answer directly as the assigned member. No tool use.";
  Task<string> tsk;lock(gate){tsk=once??(once=invoke(system,prompt));}
  return Answer=await tsk;
 }
 internal static string Pack(bool codex,bool stream,string model,string result){
  var b=new StringBuilder();int seq=0;
  Action<object> emit=obj=>{string j=J.S(obj);var type=J.Read<Map>(j).Str("type");b.Append("event: "+type+"\ndata: "+j+"\n\n");};
  if(!codex){
   var msg=new{type="message",role="assistant",id="msg_"+J.Id(),model,content=new[]{new{type="text",text=result}},stop_reason="end_turn",stop_sequence=(string)null,usage=new{input_tokens=1,output_tokens=1}};
   if(!stream)return J.S(msg);
   emit(new{type="message_start",message=new{msg.id,msg.type,msg.role,model,content=new object[0],stop_reason=(string)null,stop_sequence=(string)null,usage=new{input_tokens=1,output_tokens=0}}});
   emit(new{type="content_block_start",index=0,content_block=new{type="text",text=""}});
   emit(new{type="content_block_delta",index=0,delta=new{type="text_delta",text=result}});
   emit(new{type="content_block_stop",index=0});
   emit(new{type="message_delta",delta=new{stop_reason="end_turn",stop_sequence=(string)null},usage=new{output_tokens=1}});
   emit(new{type="message_stop"});
  }else{
   string id="resp_"+J.Id(),mid="msg_"+J.Id();
   var part=new{type="output_text",text=result,annotations=new object[0]};
   var item=new{type="message",id=mid,status="completed",role="assistant",content=new[]{part}};
   var response=new{id,@object="response",created_at=DateTimeOffset.UtcNow.ToUnixTimeSeconds(),status="completed",model,output=new[]{item},usage=new{input_tokens=1,output_tokens=1,total_tokens=2}};
   if(!stream)return J.S(response);
   emit(new{type="response.created",sequence_number=seq++,response=new{id,@object="response",status="in_progress",model,output=new object[0],response.created_at}});
   emit(new{type="response.output_item.added",sequence_number=seq++,output_index=0,item=new{item.id,item.type,item.role,status="in_progress",content=new object[0]}});
   emit(new{type="response.content_part.added",sequence_number=seq++,output_index=0,item_id=mid,content_index=0,part=new{type="output_text",text="",part.annotations}});
   emit(new{type="response.output_text.delta",sequence_number=seq++,item_id=mid,output_index=0,content_index=0,delta=result});
   emit(new{type="response.output_text.done",sequence_number=seq++,item_id=mid,output_index=0,content_index=0,text=result});
   emit(new{type="response.content_part.done",sequence_number=seq++,item_id=mid,output_index=0,content_index=0,part});
   emit(new{type="response.output_item.done",sequence_number=seq++,output_index=0,item});
   emit(new{type="response.completed",sequence_number=seq++,response});
  }
  return b.ToString();
 }
}
}
