using Android.Graphics;
namespace HyperLane.Android;
internal sealed partial class GameSurface
{
    private long danFailureAt,danReturnWhiteAt;
    private double danFailureSongSeconds;
    private bool UpdateDanFailure(double seconds)
    {
        if(danFailureAt==0){danFailureSongSeconds=seconds;danFailureAt=Environment.TickCount64;danEligible=false;held.Clear();fingers.Clear();StopSeScheduler();player?.BeginDanFailure();}
        if(Environment.TickCount64-danFailureAt<3000)return false;
        player?.Stop();StopVideo();playbackClock.Stop();danPlaying=false;danLife=null;danFailureAt=0;session=null;page=Page.Select;danReturnWhiteAt=Environment.TickCount64;
        return true;
    }
    private void DrawDanFailureOverlay(Canvas c)
    {
        double age=danFailureAt!=0?(Environment.TickCount64-danFailureAt)/1000d:0;
        if(danFailureAt!=0){double strength=Math.Clamp(age/3,0,1);for(int i=0;i<24;i++){float y=(float)(CosmosScene.Random(i,(int)(age*24))*1080),w=(float)(80+strength*1300),x=(float)(CosmosScene.Random(i,7)*1920);Fill(c,new(x,y,x+w,y+3+i%9),Color.Argb((int)(100*strength),i%2==0?200:80,220,255));}Fill(c,new(0,0,1920,1080),Color.Argb((int)(255*strength),255,255,255));}
        else if(danReturnWhiteAt!=0){double white=Math.Clamp(1-(Environment.TickCount64-danReturnWhiteAt)/1000d,0,1);Fill(c,new(0,0,1920,1080),Color.Argb((int)(255*white),255,255,255));if(white==0)danReturnWhiteAt=0;else PostInvalidateOnAnimation();}
    }
}
