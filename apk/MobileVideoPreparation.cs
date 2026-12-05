using Android.Media;

namespace HyperLane.Android;

internal sealed partial class GameSurface
{
    private void WithOptionalVideo(Action<MediaPlayer> action)
    {
        if(videoPlayer is not { } video)return;
        try{action(video);}catch(Exception error){
            global::Android.Util.Log.Warn("HyperLaneVideo","Using static background: "+error);
            StopVideo();
        }
    }
    // Video is optional: a codec/surface failure must never cancel music or the chart.
    private async Task PrepareOptionalVideo(string path)
    {
        if(!settings.PreferMusicVideo||path.Length==0||gpu.VideoSurface is not { } surface)return;
        MediaPlayer? candidate=null;
        try{
            candidate=new MediaPlayer();
            var completion=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var preparing=candidate;
            candidate.Prepared+=(_,_)=>completion.TrySetResult(true);
            candidate.Error+=(_,error)=>{
                error.Handled=true;
                global::Android.Util.Log.Warn("HyperLaneVideo",$"MediaPlayer error {error.What}/{error.Extra}");
                if(!completion.TrySetResult(false))Post(()=>{
                    if(ReferenceEquals(videoPlayer,preparing)){StopVideo();Invalidate();}
                });
            };
            // Pass an open descriptor rather than relying on media-service path access.
            using(var input=new Java.IO.FileInputStream(path))candidate.SetDataSource(input.FD);
            candidate.SetSurface(surface);
            candidate.SetVolume(0,0);
            candidate.PrepareAsync();
            bool ready=await completion.Task.WaitAsync(TimeSpan.FromSeconds(15));
            if(ready){videoPlayer=candidate;candidate=null;}
        }catch(Exception error){
            global::Android.Util.Log.Warn("HyperLaneVideo","Using static background: "+error);
        }finally{
            if(candidate!=null){try{candidate.Release();}catch(Exception){}candidate.Dispose();}
        }
    }
}
