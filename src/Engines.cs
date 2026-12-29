using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Linq;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using Map=System.Collections.Generic.Dictionary<string,object>;
namespace Hub {
class ChildJob:IDisposable {
 [DllImport("kernel32.dll")]static extern IntPtr CreateJobObject(IntPtr sa,string name);
 [DllImport("kernel32.dll")]static extern bool AssignProcessToJobObject(IntPtr j,IntPtr p);
 [DllImport("kernel32.dll")]static extern bool TerminateJobObject(IntPtr j,int code);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr j);
 IntPtr h=CreateJobObject(IntPtr.Zero,null);
 public void Add(Process p){if(h!=IntPtr.Zero)AssignProcessToJobObject(h,p.Handle);}
 public void Dispose(){if(h!=IntPtr.Zero){TerminateJobObject(h,1);CloseHandle(h);h=IntPtr.Zero;}}
}
class Engines {
 public static string Base=>Path.Combine(State.Root,"runtime");
 public static string Package(string e)=>e=="DeepSeek Harness"?"@deepseek-ai/dsh":e=="Claude Code"?"@anthropic-ai/claude-code":e=="Codex CLI"?"@openai/codex":"";
 static string Bin(string e)=>e=="DeepSeek Harness"?"dsh":e=="Claude Code"?"claude":"codex";
 static IEnumerable<string> Dirs()=> (Environment.GetEnvironmentVariable("PATH")??"").Split(';').Select(d=>d.Trim('"',' ')).Where(d=>d.Length>3&&d[1]==':').Concat(new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".local","bin"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"npm")}).Distinct();
 static string Node()=>new[]{Path.Combine(Base,"node")}.Concat(Dirs()).Select(d=>Path.Combine(d,"node.exe")).FirstOrDefault(p=>File.Exists(p)&&FileVersionInfo.GetVersionInfo(p).FileMajorPart>=22&&File.Exists(Npm(p)));
 static string Npm(string node)=>Path.Combine(Path.GetDirectoryName(node),"node_modules","npm","bin","npm-cli.js");
 internal static string PkgBin(string root,string e){
  try{
   var dir=Path.Combine(root,"node_modules",Package(e));var path=Path.Combine(dir,"package.json");
   if(!File.Exists(path))return null;
   var bin=J.Read<Map>(File.ReadAllText(path)).Get("bin");
   string rel=bin as string??bin.Str(Bin(e));
   string full=Path.GetFullPath(Path.Combine(dir,rel));
   return File.Exists(full)&&full.StartsWith(Path.GetFullPath(dir)+"\\",StringComparison.OrdinalIgnoreCase)?full:null;
  }catch{return null;}
 }
 static string Private(string e)=>Path.Combine(Base,Bin(e));
 public static string Find(string e){
  if(Package(e)=="")return "内置";
  var dirs=Dirs().ToList();var node=Node();
  foreach(var d in new[]{Private(e)}.Concat(dirs)){
   var f=PkgBin(d,e);
   if(f!=null&&(node!=null||f.EndsWith(".exe")))return f;
   var exe=Path.Combine(d,Bin(e)+".exe");if(File.Exists(exe))return exe;
  }
  return null;
 }
 static SemaphoreSlim mutex=new SemaphoreSlim(1,1);
 static async Task PrepareNode(Action<string> report,CancellationToken ct){
  if(Node()!=null)return;
  report("正在下载 Node.js 24 x64 和校验清单…");
  const string uri="https://nodejs.org/dist/latest-v24.x/";
  var checks=await Provider.Client.GetStringAsync(uri+"SHASUMS256.txt");
  var match=Regex.Match(checks,@"(?im)^([a-f0-9]{64})\s+(node-v24\.\d+\.\d+-win-x64\.zip)\s*$");
  if(!match.Success)throw new Exception("Node.js 校验清单不匹配。");
  var stage=Path.Combine(Base,J.Id());Directory.CreateDirectory(stage);
  var zip=Path.Combine(stage,"node.zip");var name=match.Groups[2].Value;
  using(var r=await Provider.Client.GetAsync(uri+name,ct))using(var file=File.Create(zip)){r.EnsureSuccessStatusCode();await r.Content.CopyToAsync(file);}
  using(var sha=SHA256.Create())using(var file=File.OpenRead(zip)){
   if(!BitConverter.ToString(sha.ComputeHash(file)).Replace("-","").Equals(match.Groups[1].Value,StringComparison.OrdinalIgnoreCase))throw new Exception("Node 下载校验失败。");
  }
  ct.ThrowIfCancellationRequested();ZipFile.ExtractToDirectory(zip,stage);File.Delete(zip);
  Directory.Move(Path.Combine(stage,Path.GetFileNameWithoutExtension(name)),Path.Combine(Base,"node"));
 }
 public static async Task Setup(string e,Action<string> report,CancellationToken ct){
  await mutex.WaitAsync(ct);
  try{
   if(Package(e)=="")return;
   Directory.CreateDirectory(Base);
   if(Find(e)==null){
    await PrepareNode(report,ct);var node=Node();if(node==null)throw new Exception("未找到 Node.js 运行时。");
    report("正在从 npm 安装 "+Package(e)+" …");
    var stage=Path.Combine(Base,J.Id());Directory.CreateDirectory(stage);
    var psi=Start(node,Q(Npm(node))+" install --no-audit --no-fund --no-save --fetch-retries=1 --registry=https://registry.npmjs.org --prefix "+Q(stage)+" "+Package(e)+"@latest",stage);
    psi.EnvironmentVariables["PATH"]=Path.GetDirectoryName(node)+";"+psi.EnvironmentVariables["PATH"];
    psi.EnvironmentVariables["npm_config_cache"]=Path.Combine(Base,"cache");
    await Run(psi,"",ct);
    if(PkgBin(stage,e)==null)throw new Exception("npm 安装后没有找到入口，请检查版本。");
    if(!Directory.Exists(Private(e)))Directory.Move(stage,Private(e));
   }
   report("检查 "+e+" 版本…");await Version(e,ct);
   report("检查 "+e+" 的本机文字桥接，不使用你的密钥…");
   using(var check=CancellationTokenSource.CreateLinkedTokenSource(ct)){
    check.CancelAfter(TimeSpan.FromSeconds(45));
    var member=new Member{Engine=e};
    try{
     string result=await Cli(member,"AI-HUB-DJI 本机测试，请只回复 OK。",(sys,prompt)=>Task.FromResult("HUB-TEST-OK"),check.Token);
     if(!result.Contains("HUB-TEST-OK"))throw new Exception("未收到测试响应。");
    }catch(OperationCanceledException){throw new Exception("引擎已安装，但本地通信测试超时。请检查 127.0.0.1 连接权限和 CLI 版本。");}
   }
  }finally{mutex.Release();}
 }
 static string Q(string x)=>"\""+x+"\"";
 static ProcessStartInfo Start(string file,string args,string dir){
  Directory.CreateDirectory(dir);
  var p=new ProcessStartInfo(file,args){WorkingDirectory=dir,CreateNoWindow=true,UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
  foreach(string k in p.EnvironmentVariables.Keys.Cast<string>().ToArray())
    if(Regex.IsMatch(k,@"(?i)(TOKEN|SECRET|PASSW|API_?KEY|^CLAUDE|^CODEX|^DSH_|^ANTHROPIC|^OPENAI|^DEEPSEEK|^NODE_OPTIONS|^NODE_PATH)"))p.EnvironmentVariables.Remove(k);
  return p;
 }
 static ProcessStartInfo Make(string e,string args,string dir){
  var file=Find(e);if(file==null)throw new Exception(e+" 尚未安装，请点击「配置引擎」。");
  if(file.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))return Start(file,args,dir);
  var p=Start(Node(),Q(file)+" "+args,dir);
  p.EnvironmentVariables["PATH"]=Path.GetDirectoryName(p.FileName)+";"+p.EnvironmentVariables["PATH"];return p;
 }
 static async Task<string> Run(ProcessStartInfo psi,string input,CancellationToken ct){
  ct.ThrowIfCancellationRequested();
  using(var job=new ChildJob())using(var p=Process.Start(psi)){
   job.Add(p);
   using(ct.Register(()=>{try{p.Kill();}catch{}})){
    var output=p.StandardOutput.ReadToEndAsync();var errors=p.StandardError.ReadToEndAsync();
    try{var buf=Encoding.UTF8.GetBytes(input);await p.StandardInput.BaseStream.WriteAsync(buf,0,buf.Length,ct);p.StandardInput.Close();}catch(IOException){}
    await Task.Run(()=>p.WaitForExit());ct.ThrowIfCancellationRequested();
    string stdout=await output,err=await errors;
    if(p.ExitCode!=0)throw new Exception("进程退出 "+p.ExitCode+" · "+Regex.Replace((err.Length==0?stdout:err).Clip(380),@"sk-[a-zA-Z0-9_-]+","***"));
    return stdout.Trim();
   }
  }
 }
 public static Task<string> Version(string e,CancellationToken ct){
  var dir=Path.Combine(Base,"probe");var p=Make(e,"--version",dir);
  p.EnvironmentVariables["CODEX_HOME"]=dir;p.EnvironmentVariables["DSH_HOME"]=dir;p.EnvironmentVariables["CLAUDE_CONFIG_DIR"]=dir;
  return Run(p,"",ct);
 }
 public static async Task<string> Ask(Member a,string prompt,CancellationToken token){
  if(a.Check()!="")throw new Exception(a.Check());
  if(!a.Local&&a.Secret=="")throw new Exception("尚未配置 API Key。");
  using(var src=CancellationTokenSource.CreateLinkedTokenSource(token)){
   src.CancelAfter(TimeSpan.FromMinutes(6));var ct=src.Token;
   if(Package(a.Engine)=="")return await Provider.Call(a,"You are "+a.Name+". "+a.Role+" Answer as a text-only meeting participant.",prompt,ct);
   return await Cli(a,prompt,(sys,t)=>Provider.Call(a,sys,t,ct),ct);
  }
 }
 internal static async Task<string> Cli(Member a,string prompt,Func<string,string,Task<string>> call,CancellationToken ct){
  var dir=Path.Combine(State.Root,"sessions",J.Id());Directory.CreateDirectory(dir);
  string result=Path.Combine(dir,"answer.txt");
  var profile=Path.Combine(dir,"profile");Directory.CreateDirectory(profile);
  using(var b=new Bridge(call)){
   var e=a.Engine;
   var p=Make(e,e=="Claude Code"?"--bare -p --output-format text --tools \"\" --strict-mcp-config --no-session-persistence --max-turns 1 --model sonnet":
     e=="Codex CLI"?"exec --skip-git-repo-check --ephemeral --sandbox read-only -o "+Q(result)+" -":"--profile headless --permission-mode read-only -",dir);
   var env=p.EnvironmentVariables;env["NO_PROXY"]="localhost,127.0.0.1";env["NO_COLOR"]="1";
   if(e=="Claude Code"){
    env["ANTHROPIC_API_KEY"]=b.Token;env["ANTHROPIC_BASE_URL"]=b.Url;env["CLAUDE_CONFIG_DIR"]=profile;
    env["CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC"]="1";env["DISABLE_AUTOUPDATER"]="1";
   }else if(e=="Codex CLI"){
    env["CODEX_HOME"]=profile;env["DJI_BRIDGE_KEY"]=b.Token;
    File.WriteAllText(Path.Combine(profile,"config.toml"),"model_provider = \"hub\"\nmodel = \"gpt-5.4\"\n[model_providers.hub]\nname = \"Hub\"\nbase_url = \""+b.Url+"/v1\"\nenv_key = \"DJI_BRIDGE_KEY\"\nwire_api = \"responses\"\n",new UTF8Encoding(false));
   }else{
    env["DSH_HOME"]=profile;env["DEEPSEEK_API_KEY"]=b.Token;env["DEEPSEEK_BASE_URL"]=b.Url;env["DSH_TELEMETRY_DISABLED"]="1";
   }
   try{
    string answer=await Run(p,prompt,ct);
    if(b.Problem!=null&&b.Answer==null)throw new Exception(b.Problem);
    if(b.Answer==null)throw new Exception(e+" 未向本地桥接发出有效会议请求。请检查 CLI 版本和本机回环访问。");
    if(File.Exists(result))answer=File.ReadAllText(result).Trim();
    if(!answer.Contains(b.Answer.Trim()))throw new Exception(e+" 的输出与桥接返回不一致，请检查 CLI 版本。");
    return answer;
   }catch(Exception ex){ct.ThrowIfCancellationRequested();throw new Exception((b.Problem??ex.Message).Replace(b.Token,"***"));}
   finally{
    // Only the unique temporary session under this app's own directory.
    try{if(Path.GetDirectoryName(dir)==Path.Combine(State.Root,"sessions")&&Regex.IsMatch(Path.GetFileName(dir),"^[a-f0-9]{32}$"))Directory.Delete(dir,true);}catch{}
   }
  }
 }
}
}
