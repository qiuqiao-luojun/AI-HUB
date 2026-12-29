using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Hub.Agents;

public record PackageSpec(string Id,string Title,string Entry,string? Model=null);
public record Approval(string Id,string Version,string Sha256,string Reviewer,string Platform);
public record InstallInfo(string Id,string Folder,string Version,string Hash);

public static class PackageCenter
{
    public static readonly PackageSpec[] Tools=[
        new("codex","Codex CLI","codex.exe"),
        new("claude-code","Claude Code","claude.exe"),
        new("deepseek-harness","DeepSeek Harness","deepseek.exe"),
        new("ollama","Ollama","ollama.exe"),
        new("deepseek","DeepSeek","llama-server.exe","deepseek"),
        new("qwen","通义千问","llama-server.exe","qwen"),
        new("glm","智谱 GLM","llama-server.exe","glm"),
        new("llama","Llama","llama-server.exe","llama"),
        new("custom","自定义 GGUF","llama-server.exe","local-model")
    ];
    public static string Catalog => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"AI-HUB-DJI","Approved");
    private static readonly Regex Device=new(@"^(con|prn|aux|nul|com[0-9]|lpt[0-9])(\.|$)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    public static string Archive(string root,PackageSpec p)=>Path.Combine(root,p.Id+".zip");
    public static Approval? Inspect(string root, PackageSpec p)
    {
        if(!Tools.Contains(p))throw new InvalidDataException();
        string file=Path.Combine(root,p.Id+".json");
        if(!File.Exists(file)||!File.Exists(Archive(root,p)))return null;
        if(new FileInfo(file).Length>8192)throw new InvalidDataException();
        var m=JsonSerializer.Deserialize<Approval>(File.ReadAllText(file))??throw new InvalidDataException();
        if(m.Id!=p.Id || m.Platform!="win-x64" || string.IsNullOrWhiteSpace(m.Reviewer) ||
           string.IsNullOrWhiteSpace(m.Version) || !Regex.IsMatch(m.Version,@"^[A-Za-z0-9][A-Za-z0-9._-]{0,46}[A-Za-z0-9]$") ||
           m.Sha256==null || !Regex.IsMatch(m.Sha256,@"\A[0-9a-fA-F]{64}\z"))throw new InvalidDataException();
        return m;
    }
    internal static void GuardPath(string path)
    {
        if(!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\",StringComparison.Ordinal) ||
            path.StartsWith("//",StringComparison.Ordinal))throw new InvalidOperationException("请使用本机绝对路径。");
        var root=Path.GetPathRoot(Path.GetFullPath(path))!;
        if(OperatingSystem.IsWindows()&&new DriveInfo(root).DriveType!=DriveType.Fixed)
            throw new InvalidOperationException("请选择本机固定磁盘目录。");
        for(var d=new DirectoryInfo(path);d!=null;d=d.Parent)
            if(d.Exists && (d.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("请勿使用目录链接。");
    }
    public static async Task<InstallInfo> Install(string root,PackageSpec p,Approval approval,string parent,
        IProgress<string>? progress,CancellationToken token)
    {
        if(Inspect(root,p)!=approval)throw new InvalidOperationException("审核记录已变化，请刷新。");
        GuardPath(parent);
        string folder=Path.Combine(Path.GetFullPath(parent),p.Id+"-"+approval.Version);
        if(Directory.Exists(folder)||File.Exists(folder))throw new InvalidOperationException("目标已存在，未覆盖。请选择其他目录。");
        using var archive=File.Open(Archive(root,p),FileMode.Open,FileAccess.Read,FileShare.Read);
        progress?.Report("正在核对安装包 SHA-256…");
        var digest=Convert.ToHexString(await SHA256.HashDataAsync(archive,token));
        if(!digest.Equals(approval.Sha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
        archive.Position=0;
        using var zip=new ZipArchive(archive,ZipArchiveMode.Read);
        if(zip.Entries.Count is 0 or > 8192)throw new InvalidDataException();
        var files=new Dictionary<string,ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        long total=0;
        foreach(var entry in zip.Entries)
        {
            var name=entry.FullName.Replace('\\','/');
            var parts=name.TrimEnd('/').Split('/');
            if(name.Length>225||parts.Any(s=>s is "" or "." or ".." || s.EndsWith(' ')||s.EndsWith('.')||Device.IsMatch(s)||
                s.Any(c=>c<' '||"<>:\"|?*".Contains(c))) || (entry.ExternalAttributes & 0x400)!=0 ||
                ((entry.ExternalAttributes>>16)&0xf000)==0xa000)throw new InvalidDataException();
            if(name.EndsWith('/'))continue;
            if(!files.TryAdd(name,entry) || entry.Length>128L*1024*1024*1024)throw new InvalidDataException();
            total=checked(total+entry.Length);
            if(total>160L*1024*1024*1024)throw new InvalidDataException();
        }
        if(!files.TryGetValue(p.Entry,out var exe)||exe.Length==0||
            p.Model!=null&&(!files.TryGetValue("model.gguf",out var model)||model.Length<4))
            throw new InvalidOperationException("包内缺少必需的入口文件或模型权重。");
        if(new DriveInfo(Path.GetPathRoot(folder)!).AvailableFreeSpace<total+1048576)
            throw new InvalidOperationException("安装目录所在磁盘的可用空间不足。");
        Directory.CreateDirectory(parent);GuardPath(parent);
        string temp=Path.Combine(Path.GetFullPath(parent),".hub-install-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        var created=new List<string>();var dirs=new HashSet<string>{temp};
        try{
            long done=0;int last=-1;
            var buffer=new byte[131072];
            foreach(var (name,entry) in files)
            {
                token.ThrowIfCancellationRequested();
                var path=Path.GetFullPath(Path.Combine(temp,name));
                if(!path.StartsWith(temp+Path.DirectorySeparatorChar,StringComparison.Ordinal))throw new InvalidDataException();
                var dir=Path.GetDirectoryName(path)!;
                Directory.CreateDirectory(dir);
                for(var d=dir;d!=temp;d=Path.GetDirectoryName(d)!)dirs.Add(d);
                GuardPath(dir);
                using var input=entry.Open();
                using var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072,true);
                created.Add(path);
                long size=0;
                int n;
                while((n=await input.ReadAsync(buffer,token))>0){
                    size+=n;
                    if(size>entry.Length)throw new InvalidDataException();
                    await output.WriteAsync(buffer.AsMemory(0,n),token);
                    done+=n;
                    int percent=(int)(done*100/total);
                    if(percent!=last){progress?.Report($"正在安装   {percent}%");last=percent;}
                }
                if(size!=entry.Length)throw new InvalidDataException();
            }
            if(p.Model!=null){
                using var f=File.OpenRead(Path.Combine(temp,"model.gguf"));
                byte[] header=new byte[4];f.ReadExactly(header);
                if(!header.AsSpan().SequenceEqual("GGUF"u8))throw new InvalidDataException();
                var start=Path.Combine(temp,"Start-Local.cmd");
                using var script=new StreamWriter(new FileStream(start,FileMode.CreateNew,FileAccess.Write),System.Text.Encoding.ASCII);
                created.Add(start);
                script.WriteLine("@echo off");
                script.WriteLine("cd /d \"%~dp0\" || exit /b 1");
                script.WriteLine($"\"%~dp0llama-server.exe\" -m \"%~dp0model.gguf\" --host 127.0.0.1 --port 8080 --alias {p.Model}");
            }
            token.ThrowIfCancellationRequested();
            if(Inspect(root,p)!=approval)throw new InvalidOperationException("审核已变化，已取消安装。");
            GuardPath(temp);
            Directory.Move(temp,folder);
            return new InstallInfo(p.Id,folder,approval.Version,digest);
        }catch{
            foreach(var path in created)try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
            foreach(var d in dirs.OrderByDescending(d=>d.Length))try{Directory.Delete(d,false);}catch(IOException){}catch(UnauthorizedAccessException){}
            throw;
        }
    }
}
