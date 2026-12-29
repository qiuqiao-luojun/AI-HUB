using Microsoft.Data.Sqlite;
using System.Text.Json;

namespace Hub.Storage;

// Only explicit saves reach the database. Reject stale writes from a second window.
public sealed class LocalJournal(string file)
{
    long revision;
    SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        var db = new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=file,Pooling=false,DefaultTimeout=3}.ToString());
        db.Open();
        return db;
    }
    public T? Read<T>()
    {
        if (!File.Exists(file)) return default;
        using var db=Open();
        using var cmd=db.CreateCommand();
        cmd.CommandText="SELECT revision, body FROM workspace WHERE id=1";
        using var result=cmd.ExecuteReader();
        if(!result.Read()) return default;
        var value=JsonSerializer.Deserialize<T>(result.GetString(1)) ?? throw new InvalidDataException();
        revision=result.GetInt64(0);
        return value;
    }
    public void EnsureCurrent()
    {
        if(!File.Exists(file) && revision==0) return;
        if(File.Exists(file))
        {
            using var db=Open();
            using var cmd=db.CreateCommand();
            cmd.CommandText="SELECT revision FROM workspace WHERE id=1";
            if(cmd.ExecuteScalar() is long actual && actual==revision)return;
        }
        throw new InvalidOperationException("本地资料或授权已在其他窗口更新，请重新打开应用。");
    }
    public void Save<T>(T value)
    {
        using var db=Open();
        using var cmd=db.CreateCommand();
        cmd.CommandText="PRAGMA secure_delete=ON; CREATE TABLE IF NOT EXISTS workspace(id INTEGER PRIMARY KEY,revision INTEGER NOT NULL,body TEXT NOT NULL)";
        cmd.ExecuteNonQuery();
        cmd.CommandText=revision==0 ? "INSERT OR IGNORE INTO workspace VALUES(1,1,$body)" :
            "UPDATE workspace SET revision=revision+1,body=$body WHERE id=1 AND revision=$rev";
        if(revision!=0) cmd.Parameters.AddWithValue("$rev",revision);
        cmd.Parameters.AddWithValue("$body",JsonSerializer.Serialize(value));
        if(cmd.ExecuteNonQuery()!=1) throw new InvalidOperationException("其他窗口已修改本地资料，请重开窗口后再操作。");
        revision++;
    }
}
