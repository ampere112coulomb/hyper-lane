using System.Text.Json;

namespace HyperLane.Android;

internal sealed partial class GameSurface
{
    public sealed record MobileReplayInput(double Seconds,int Lane,bool Down);
    public sealed class MobileReplayFile
    {
        public string ChartHash { get; set; } = "";
        public double NoteSpeed { get; set; }
        public int Offset { get; set; }
        public List<MobileReplayInput> Inputs { get; set; } = new();
    }
    private readonly List<MobileReplayInput> mobileInputs=new();
    private MobileReplayFile? pendingMobileReplay,activeMobileReplay;
    private bool mobileReplaying;
    private int mobileReplayIndex;
    private (double Speed,int Offset,bool Auto)? mobileReplaySettings;
    private string MobileReplayPath(MobileSong song,MobileDifficulty diff)
    {
        string name=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(RatingKey(song,diff))));
        return System.IO.Path.Combine(Context!.FilesDir!.AbsolutePath,"replay",name+".json");
    }
    private void ResetMobileReplay()
    {
        RestoreMobileReplaySettings();
        activeMobileReplay=pendingMobileReplay;pendingMobileReplay=null;
        mobileReplaying=activeMobileReplay!=null;mobileReplayIndex=0;mobileInputs.Clear();
        if(activeMobileReplay!=null) {
            mobileReplaySettings=(settings.NoteSpeed,settings.AudioOffsetMs,settings.AutoPlay);
            settings.NoteSpeed=activeMobileReplay.NoteSpeed;settings.AudioOffsetMs=activeMobileReplay.Offset;settings.AutoPlay=false;
        }
    }
    private void RestoreMobileReplaySettings()
    {
        if(mobileReplaySettings is {} previous) { settings.NoteSpeed=previous.Speed;settings.AudioOffsetMs=previous.Offset;settings.AutoPlay=previous.Auto; }
        mobileReplaySettings=null;
    }
    private void RecordMobileInput(int lane,double seconds,bool down)
    { if(!practicePlaying&&!mobileReplaying&&!settings.AutoPlay)mobileInputs.Add(new(seconds,lane,down)); }
    private void AdvanceMobileReplay(double seconds)
    {
        if(!mobileReplaying||activeMobileReplay==null||session==null)return;
        while(mobileReplayIndex<activeMobileReplay.Inputs.Count&&activeMobileReplay.Inputs[mobileReplayIndex].Seconds<=seconds) {
            var input=activeMobileReplay.Inputs[mobileReplayIndex++];
            if(input.Down) { held.Add(input.Lane);session.Press(input.Lane,input.Seconds); }
            else { held.Remove(input.Lane);session.Release(input.Lane,input.Seconds); }
        }
    }
    private void SaveMobileReplay()
    {
        if(session==null||practicePlaying||mobileReplaying||settings.AutoPlay)return;
        try {
            string path=MobileReplayPath(session.Song,session.Difficulty);Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            var file=new MobileReplayFile{ChartHash=Hash(session.Song),NoteSpeed=settings.NoteSpeed,Offset=settings.AudioOffsetMs,Inputs=mobileInputs.OrderBy(i=>i.Seconds).ToList()};
            File.WriteAllText(path,JsonSerializer.Serialize(file));
        }catch(Exception error){message="リプレイ保存エラー: "+error.Message;}
    }
    private void StartMobileReplay()
    {
        if(SelectedSong==null||SelectedDifficulty==null)return;
        try {
            string path=MobileReplayPath(SelectedSong,SelectedDifficulty);
            if(!File.Exists(path)) { ShowMessage("この譜面のリプレイはありません");return; }
            var replay=JsonSerializer.Deserialize<MobileReplayFile>(File.ReadAllText(path));
            if(replay==null||replay.ChartHash!=Hash(SelectedSong)){ShowMessage("譜面が更新されているため再生できません");return;}
            pendingMobileReplay=replay;StartSelected();
        }catch(Exception error){ShowMessage("リプレイ読み込みエラー: "+error.Message);}
    }
}
