using Android.Content;
using Android.Provider;
using System.Text.Json;

namespace HyperLane.Android;

internal sealed class AndroidSongFolders(ContentResolver resolver,string filesRoot)
{
    private string Registry=>Path.Combine(filesRoot,"song-folders.json");
    internal List<string> Sources()=>File.Exists(Registry)?JsonSerializer.Deserialize<List<string>>(File.ReadAllText(Registry))??[]:[];
    internal void Register(global::Android.Net.Uri uri)
    {
        var sources=Sources();string value=uri.ToString()!;if(!sources.Contains(value)){sources.Add(value);File.WriteAllText(Registry,JsonSerializer.Serialize(sources));}
    }
    internal int Sync(string source)
    {
        var tree=global::Android.Net.Uri.Parse(source)!;var files=new List<FolderSourceFile>();
        var seen=new HashSet<string>();
        void Walk(string parent,string path,int depth)
        {
            if(depth>32||!seen.Add(parent))throw new InvalidDataException("フォルダ構造が深すぎるか循環しています。");
            var children=DocumentsContract.BuildChildDocumentsUriUsingTree(tree,parent)!;
            using var cursor=resolver.Query(children,["document_id","_display_name","mime_type","_size","last_modified"],null,null,null)??throw new IOException("フォルダを読み込めません。");
            while(cursor.MoveToNext())
            {
                string id=cursor.GetString(0)!,name=cursor.GetString(1)!;
                if(name.Contains('/')||name.Contains('\\')||name is "." or "..")throw new InvalidDataException("Unsafe document name");
                string relative=path.Length==0?name:path+"/"+name;
                if(cursor.GetString(2)=="vnd.android.document/directory"){Walk(id,relative,depth+1);continue;}
                if(files.Count>=10000)throw new InvalidDataException("フォルダのファイルが多すぎます。");
                var document=DocumentsContract.BuildDocumentUriUsingTree(tree,id)!;
                files.Add(new(relative,cursor.IsNull(3)?-1:cursor.GetLong(3),cursor.IsNull(4)?0:cursor.GetLong(4),()=>resolver.OpenInputStream(document)??throw new IOException("ファイルを開けません: "+name)));
            }
        }
        Walk(DocumentsContract.GetTreeDocumentId(tree)!,"",0);
        return MobileFolderSync.Sync(filesRoot,source,files);
    }
}
