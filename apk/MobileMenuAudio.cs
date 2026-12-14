using Android.Content;
using Android.Media;
using Android.Views;

namespace HyperLane.Android;

internal sealed class MobileMenuAudio : IDisposable
{
    private readonly SoundPool pool;
    private readonly int[] samples = new int[3];
    private readonly HashSet<int> ready = new();
    internal MobileMenuAudio(Context context)
    {
        using var attrs = new AudioAttributes.Builder()!.SetUsage(AudioUsageKind.Game)!.SetContentType(AudioContentType.Sonification)!.Build();
        pool = new SoundPool.Builder()!.SetMaxStreams(3)!.SetAudioAttributes(attrs)!.Build()!;
        pool.LoadComplete += (_, e) => { if(e.Status==0)lock(ready)ready.Add(e.SampleId); };
        for (int i = 0; i < samples.Length; i++)
        {
            try
            {
                using var asset = context.Assets!.OpenFd($"ui-se/Se{i + 1}.wav");
                samples[i] = pool.Load(asset, 1);
            }
            catch (Java.IO.IOException error)
            {
                global::Android.Util.Log.Warn("HyperLane", error.ToString());
            }
        }
    }
    internal void Play(int cue,int volume)
    {
        if(cue is <1 or >3 || volume<=0)return;
        int sample=samples[cue-1];lock(ready)if(!ready.Contains(sample))return;
        float gain=Math.Clamp(volume,0,100)/100f*(cue==3?.5f:1);
        pool.Play(sample,gain,gain,1,0,1);
    }
    public void Dispose(){pool.Release();pool.Dispose();}
}

internal sealed partial class GameSurface
{
    private MobileMenuAudio? menuAudio;
    private string menuHovered="";
    private void MenuCue(int cue)
    {
        if(page is Page.Title or Page.Settings)return;
        menuAudio?.Play(cue,settings.SeVolume);
    }
    private void HandleMenuSound(MotionEvent e,float x,float y)
    {
        if(e.ActionMasked!=MotionEventActions.Up)return;
        if(page==Page.Modes){foreach(int i in chapterMenu.Visible())if(chapterMenu.Rect(i).Contains(x,y)){MenuCue(1);break;}}
        else if(page==Page.Select)
        {
            if(Hit(x,y,1023,945,1361,1052)){if(practiceMode)MenuCue(1);return;}
            if(Hit(x,y,1373,945,1711,1052)||Hit(x,y,100,12,260,76)||Hit(x,y,978,12,1398,108)||Hit(x,y,1688,0,1920,62)||Hit(x,y,1757,935,1920,1080)||Hit(x,y,25,15,90,75))MenuCue(1);
            else if(!danMode&&SelectionPlates().Any(p=>p.Index>=0&&p.Bounds.Contains(x,y)))MenuCue(1);
        }
        else if(page==Page.Practice&&Hit(x,y,40,30,290,96))MenuCue(1);
        else if(page==Page.Paused){for(int i=0;i<4;i++)if(i!=1&&Hit(x,y,710+i%2*260,492+i/2*76,945+i%2*260,554+i/2*76))MenuCue(1);}
        else if(page==Page.Result&&Environment.TickCount64-resultStartedAt>=4500){if(Hit(x,y,1250,694,1637,783)||Hit(x,y,1250,876,1637,965))MenuCue(1);}
        else if(page==Page.DanResult&&Hit(x,y,1300,900,1800,970))MenuCue(1);
    }
    public override bool OnGenericMotionEvent(MotionEvent? e)
    {
        if(e is not null && e.ActionMasked is MotionEventActions.HoverEnter or MotionEventActions.HoverMove or MotionEventActions.HoverExit)
        {
            float x=(e.GetX()-stageLeft)/stageScale,y=(e.GetY()-stageTop)/stageScale;
            string key=page==Page.Select&&menuTransitionStarted==0&&!preparingMobilePlay&&e.ActionMasked!=MotionEventActions.HoverExit
                ?Hit(x,y,1023,945,1361,1052)?"play":Hit(x,y,1373,945,1711,1052)?"replay":"":"";
            if(key!=menuHovered){menuHovered=key;if(key.Length>0)MenuCue(2);}
        }
        return base.OnGenericMotionEvent(e);
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing){menuAudio?.Dispose();menuAudio=null;}
        base.Dispose(disposing);
    }
}
