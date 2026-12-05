using MediaPlayer = Android.Media.MediaPlayer;

namespace HyperLane.Android;

internal sealed partial class GameSurface
{
    private MediaPlayer? selectionPreviewPlayer;
    private int selectionPreviewRequest;
    private double selectionPreviewStart,selectionPreviewEnd;
    private long selectionPreviewStarted;
    private void StopSelectionPreview()
    {
        selectionPreviewRequest++;
        selectionPreviewDifficulty="\u0000";
        selectionPreviewPlayer?.Release();selectionPreviewPlayer?.Dispose();selectionPreviewPlayer=null;
    }
    private async void StartSelectionPreview()
    {
        int request=++selectionPreviewRequest;
        var song=SelectedSong;var diff=SelectedDifficulty;
        if(song==null||diff==null||page!=Page.Select)return;
        var previous=selectionPreviewPlayer;selectionPreviewPlayer=null;
        if(previous!=null) {
            for(int i=1;i<=8;i++){try{float volume=settings.PreviewVolume/100f*(1-i/8f);previous.SetVolume(volume,volume);}catch{}await Task.Delay(25);}
            previous.Release();previous.Dispose();
        }
        await Task.Delay(200);
        if(request!=selectionPreviewRequest||page!=Page.Select)return;
        string path=string.IsNullOrWhiteSpace(diff.Audio)?FindMedia(song.Folder,song.Chart.Audio,".ogg",".wav",".mp3",".m4a"):song.Chart.DifficultyAudioPath(song.Folder,diff);if(path.Length==0||!File.Exists(path))return;
        MediaPlayer? next=null;
        try {
            next=new MediaPlayer();next.SetDataSource(path);await Task.Run(()=>next.Prepare());
            if(request!=selectionPreviewRequest||page!=Page.Select){next.Release();next.Dispose();return;}
            selectionPreviewStart=Math.Clamp(song.Chart.OffsetFor(diff)+MobileChart.BeatSeconds(diff,song.Chart.Bpm,song.Chart.PreviewStartFor(diff)),0,next.Duration/1000.0);
            selectionPreviewEnd=Math.Clamp(song.Chart.OffsetFor(diff)+MobileChart.BeatSeconds(diff,song.Chart.Bpm,song.Chart.PreviewEndFor(diff)),selectionPreviewStart,next.Duration/1000.0);
            if(selectionPreviewEnd<=selectionPreviewStart){selectionPreviewEnd=next.Duration/1000.0;}
            selectionPreviewPlayer=next;next.SeekTo((int)(selectionPreviewStart*1000));next.SetVolume(0,0);next.Start();selectionPreviewStarted=Environment.TickCount64;
            PostInvalidateOnAnimation();
        }catch{next?.Release();next?.Dispose();}
    }
    private void UpdateSelectionPreview()
    {
        if(selectionPreviewPlayer is not {} player)return;
        try {
            double seconds=player.CurrentPosition/1000.0;
            if(seconds>=selectionPreviewEnd||!player.IsPlaying){player.SeekTo((int)(selectionPreviewStart*1000));player.Start();selectionPreviewStarted=Environment.TickCount64;}
            double duration=Math.Max(.08,Math.Min(.8,(selectionPreviewEnd-selectionPreviewStart)/3));
            float volume=(float)(settings.PreviewVolume/100.0*Math.Clamp(Math.Min((Environment.TickCount64-selectionPreviewStarted)/1000.0/duration,(selectionPreviewEnd-seconds)/duration),0,1));
            player.SetVolume(volume,volume);
        }catch{}
    }
}
