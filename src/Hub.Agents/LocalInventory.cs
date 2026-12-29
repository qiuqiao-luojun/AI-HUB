namespace Hub.Agents;

public record LocalStatus(PackageSpec Item,string? Folder=null,bool External=false,bool Incomplete=false)
{
    public bool Found=>Folder!=null;
    public string Label=>Found?"已安装":Incomplete?"需修复":"未安装";
}

// File evidence only. No subprocess, registry credentials or service calls.
public static class LocalInventory
{
    static bool Present(string folder,string name)
    {
        var file=new FileInfo(Path.Combine(folder,name));
        return file.Exists && !file.Attributes.HasFlag(FileAttributes.ReparsePoint) && file.Length>0;
    }

    static bool Complete(PackageSpec item,string folder,bool external)
    {
        try{
            PackageCenter.GuardPath(folder);
            if(!Present(folder,item.Entry))return false;
            if(external){
                using var exe=File.OpenRead(Path.Combine(folder,item.Entry));
                return exe.ReadByte()=='M'&&exe.ReadByte()=='Z';
            }
            if(item.Model==null)return true;
            if(!Present(folder,"Start-Local.cmd")||!Present(folder,"model.gguf"))return false;
            using var stream=File.OpenRead(Path.Combine(folder,"model.gguf"));
            Span<byte> magic=stackalloc byte[4];
            stream.ReadExactly(magic);
            return magic.SequenceEqual("GGUF"u8);
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or NotSupportedException){return false;}
    }

    static IEnumerable<string> Candidates(PackageSpec item)
    {
        if(!OperatingSystem.IsWindows()||item.Model!=null)yield break;
        if(item.Id=="deepseek-harness"){
            // The generic deepseek.exe name alone could belong to an unrelated client.
            if(Environment.GetEnvironmentVariable("LOCALAPPDATA") is string baseDir)
                yield return Path.Combine(baseDir,"Programs","DeepSeek Harness");
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"DeepSeek Harness");
            yield break;
        }
        if(Environment.GetEnvironmentVariable("APPDATA") is string roaming){
            var npm=Path.Combine(roaming,"npm","node_modules");
            if(item.Id=="codex"){
                var root=Path.Combine(npm,"@openai","codex");
                const string bin=@"vendor\x86_64-pc-windows-msvc\bin";
                yield return Path.Combine(root,"node_modules","@openai","codex-win32-x64",bin);
                yield return Path.Combine(root,bin);
            }
            if(item.Id=="claude-code")yield return Path.Combine(npm,"@anthropic-ai","claude-code","bin");
        }
        if(Environment.GetEnvironmentVariable("USERPROFILE") is string home)yield return Path.Combine(home,".local","bin");
        if(item.Id=="ollama" && Environment.GetEnvironmentVariable("LOCALAPPDATA") is string local)
            yield return Path.Combine(local,"Programs","Ollama");
        foreach(var dir in (Environment.GetEnvironmentVariable("PATH")??"").Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase))
            yield return dir.Trim('"');
    }

    public static LocalStatus Check(PackageSpec item,string? recorded)
    {
        if(recorded!=null&&Complete(item,recorded,false))return new(item,recorded);
        foreach(var dir in Candidates(item))
            if(Complete(item,dir,true))return new(item,dir,true);
        return new(item,Incomplete:recorded!=null);
    }
}
