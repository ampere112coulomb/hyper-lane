using Android.App;
using Android.Content;
namespace HyperLane.Android;

public sealed partial class MainActivity
{
    private bool importingPreparedZip;
    private async Task ImportPreparedZip(global::Android.Net.Uri uri)
    {
        if(importingPreparedZip||syncingFolders||library==null||surface==null)return;
        importingPreparedZip=true;syncingFolders=true;
        var currentLibrary=library;var app=ApplicationContext!;
        string temporaryDirectory=Path.Combine(CacheDir!.AbsolutePath,"zip-imports");Directory.CreateDirectory(temporaryDirectory);
        string temporary=Path.Combine(temporaryDirectory,Guid.NewGuid().ToString("N")+".zip");
        string name=uri.LastPathSegment??"song.zip";IReadOnlyList<MobileSong>? scanned=null;bool extracted=false;
        using var progress=new AlertDialog.Builder(this)!.SetTitle("曲ZIPを準備中")!.SetMessage("ZIPを展開し、再生用PCM音源を用意します。初回のみ時間がかかります。")!.SetCancelable(false)!.Create()!;progress.Show();
        try{
            await Task.Run(()=>{
                // Read-only SAF access; never delete the user's original document.
                using(var input=ContentResolver!.OpenInputStream(uri)??throw new IOException("ZIPを開けません。"))
                using(var output=File.Create(temporary)){
                    byte[] buffer=new byte[131072];int count;long total=0;while((count=input.Read(buffer,0,buffer.Length))>0){total+=count;if(total>1_073_741_824L)throw new InvalidDataException("ZIPが1GiBを超えています。");output.Write(buffer,0,count);}
                }
                string importedRoot;using(var zip=File.OpenRead(temporary))importedRoot=currentLibrary.ImportZip(zip,name);extracted=true;
                scanned=currentLibrary.Scan();string prefix=Path.GetFullPath(importedRoot)+Path.DirectorySeparatorChar;
                var imported=scanned.Where(s=>Path.GetFullPath(s.ChartPath).StartsWith(prefix,StringComparison.Ordinal)).ToArray();
                if(imported.Length==0)throw new InvalidDataException("ZIPに読み込める譜面がありません。");
                var sources=ImportedAudioPlan.Sources(imported);
                for(int i=0;i<sources.Length;i++){
                    int index=i+1;string label=Path.GetFileName(sources[i]);RunOnUiThread(()=>{if(!IsFinishing&&!IsDestroyed)progress.SetMessage($"PCM音源を準備中 {index}/{sources.Length}\n{label}");});
                    UnifiedAudioPlayer.PrepareAudioFile(app,sources[i]);
                }
                // All charts/audio prepared successfully. Only our unique staged ZIP is removed.
                File.Delete(temporary);
            });
            if(IsFinishing||IsDestroyed)return;
            surface.SetSongs(scanned!);
            new AlertDialog.Builder(this)!.SetTitle("取り込み完了")!.SetMessage("曲の展開とPCM音源の準備が完了しました。アプリ内の作業用ZIPは削除しました。元のZIPは変更していません。")!.SetPositiveButton("OK",(_,_)=>{})!.Show();
        }catch(Exception error){
            if(!IsFinishing&&!IsDestroyed){if(extracted)surface.SetSongs(currentLibrary.Scan());new AlertDialog.Builder(this)!.SetTitle("準備を完了できませんでした")!.SetMessage(error.Message+"\n元のZIPと、アプリ内の展開済みデータ・作業用ZIPは残しています。空き容量などを確認して再試行してください。")!.SetPositiveButton("OK",(_,_)=>{})!.Show();}
        }finally{if(!IsDestroyed)progress.Dismiss();importingPreparedZip=false;syncingFolders=false;}
    }
}
