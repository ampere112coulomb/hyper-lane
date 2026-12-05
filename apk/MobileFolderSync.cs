using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace HyperLane.Android;

internal sealed record FolderSourceFile(string RelativePath, long Size, long Modified, Func<Stream> Open);

// All paths here are private app-cache paths. The selected source is read-only.
internal static class MobileFolderSync
{
    internal static string SourceKey(string uri) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(uri))).ToLowerInvariant()[..24];
    internal static string SafePath(string root,string relative)
    {
        if(string.IsNullOrWhiteSpace(relative)||Path.IsPathRooted(relative)||relative.Split('/','\\').Any(p=>p is "" or "." or ".."))throw new InvalidDataException("Unsafe folder path");
        string full=Path.GetFullPath(Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar)));
        if(!full.StartsWith(Path.GetFullPath(root)+Path.DirectorySeparatorChar,StringComparison.Ordinal))throw new InvalidDataException("Unsafe folder path");
        return full;
    }
    internal static int Sync(string filesRoot,string uri,IReadOnlyList<FolderSourceFile> files)
    {
        if(files.Count>10000||files.Sum(f=>Math.Max(0,f.Size))>1_073_741_824L)throw new InvalidDataException("フォルダは1GiB・10,000ファイル以内にしてください。");
        if(!files.Any(f=>f.RelativePath.EndsWith(".2d",StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("選択したフォルダに譜面（.2d）がありません。");
        string key=SourceKey(uri),target=Path.Combine(filesRoot,"song","folder-"+key),statePath=Path.Combine(filesRoot,"folder-state-"+key+".json");
        var old=File.Exists(statePath)?JsonSerializer.Deserialize<Dictionary<string,long[]>>(File.ReadAllText(statePath))??new():new Dictionary<string,long[]>();
        var next=new Dictionary<string,long[]>(StringComparer.Ordinal);
        string stage=Path.Combine(filesRoot,"folder-stage-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);
        long copied=0;int charts=0;
        var pending=new List<string>();
        try
        {
            foreach(var file in files)
            {
                string destination=SafePath(target,file.RelativePath);
                if(!next.TryAdd(file.RelativePath,[file.Size,file.Modified]))throw new InvalidDataException("Duplicate folder file path");
                bool chart=file.RelativePath.EndsWith(".2d",StringComparison.OrdinalIgnoreCase);if(chart)charts++;
                // Always refresh charts, even if the provider does not update timestamps.
                if(!chart&&file.Modified>0&&file.Size>=0&&old.TryGetValue(file.RelativePath,out var prior)&&prior.Length==2&&prior[0]==file.Size&&prior[1]==file.Modified&&File.Exists(destination)&&new FileInfo(destination).Length==file.Size)continue;
                string temporary=SafePath(stage,file.RelativePath);Directory.CreateDirectory(Path.GetDirectoryName(temporary)!);
                using var input=file.Open();using var output=File.Create(temporary);byte[] buffer=new byte[65536];int count;
                while((count=input.Read(buffer,0,buffer.Length))>0){copied+=count;if(copied>1_073_741_824L)throw new InvalidDataException("Folder exceeds 1GiB");output.Write(buffer,0,count);}
                if(file.Size>=0&&output.Length!=file.Size)throw new IOException("フォルダ内のファイルが変更されました。もう一度更新してください。");
                pending.Add(file.RelativePath);
            }
            // Do not expose new charts until every source file has been read successfully.
            foreach(string relative in pending.OrderBy(p=>p.EndsWith(".2d",StringComparison.OrdinalIgnoreCase)?1:0))
            {
                string destination=SafePath(target,relative);Directory.CreateDirectory(Path.GetDirectoryName(destination)!);File.Move(SafePath(stage,relative),destination,true);
            }
            foreach(string relative in old.Keys.Where(p=>!next.ContainsKey(p))){string stale=SafePath(target,relative);if(File.Exists(stale))File.Delete(stale);}
            string stateNew=statePath+".new";File.WriteAllText(stateNew,JsonSerializer.Serialize(next));File.Move(stateNew,statePath,true);
            return charts;
        }
        finally{Directory.Delete(stage,true);}
    }
}
