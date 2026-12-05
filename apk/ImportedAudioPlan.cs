namespace HyperLane.Android;

internal static class ImportedAudioPlan
{
    private static readonly string[] Extensions=[".ogg",".wav",".mp3",".m4a",".wma"];
    internal static string[] Sources(IEnumerable<MobileSong> songs)
    {
        var sources=new HashSet<string>(StringComparer.Ordinal);
        foreach(var song in songs){
            string Resolve(string name){
                string root=Path.GetFullPath(song.Folder).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
                string path=string.IsNullOrWhiteSpace(name)?Directory.EnumerateFiles(song.Folder).FirstOrDefault(p=>Extensions.Contains(Path.GetExtension(p),StringComparer.OrdinalIgnoreCase))??"":Path.GetFullPath(Path.Combine(root,name.Replace('\\','/')));
                if(!path.StartsWith(root,StringComparison.Ordinal)||!File.Exists(path))throw new FileNotFoundException("音源が見つかりません: "+name);
                return path;
            }
            if(!string.IsNullOrWhiteSpace(song.Chart.Audio))sources.Add(Resolve(song.Chart.Audio));
            foreach(var diff in song.Chart.Difficulties)sources.Add(Resolve(song.Chart.AudioFor(diff)));
        }
        return sources.ToArray();
    }
}
