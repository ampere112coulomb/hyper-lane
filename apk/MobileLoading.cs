using Android.Graphics;

namespace HyperLane.Android;

internal sealed partial class GameSurface
{
    private long mobileLoadingStarted, mobileLoadingExit;
    private bool mobileLoadingReady;
    private Bitmap? mobileLoadingSkin, mobileLoadingSnapshot;
    private void BeginMobileLoading()
    {
        mobileLoadingSnapshot?.Dispose();
        mobileLoadingSnapshot = Bitmap.CreateBitmap(1920,1080,Bitmap.Config.Argb8888!)!;
        using(var snapshot = new Canvas(mobileLoadingSnapshot)) DrawSelect(snapshot);
        if(mobileLoadingSkin==null) { using var stream=Context!.Assets!.Open("FusumaSkin.png");mobileLoadingSkin=BitmapFactory.DecodeStream(stream); }
        mobileLoadingStarted=Environment.TickCount64;mobileLoadingExit=0;mobileLoadingReady=false;page=Page.Loading;
        PostInvalidateOnAnimation();
    }
    private static double LoadingEase(double p) => (1-Math.Pow(2,-10*Math.Clamp(p,0,1)))/(1-Math.Pow(2,-10));
    private void DrawMobileLoading(Canvas canvas)
    {
        long now=Environment.TickCount64;double elapsed=now-mobileLoadingStarted;
        if(mobileLoadingReady&&elapsed>=2000&&mobileLoadingExit==0)mobileLoadingExit=now;
        double exit=mobileLoadingExit==0?0:Math.Clamp((now-mobileLoadingExit)/500.0,0,1);
        if(exit>=1) { page=Page.Playing;RevealMobileDanTrack();playbackClock.Restart();mobileLoadingSnapshot?.Dispose();mobileLoadingSnapshot=null;PostInvalidateOnAnimation();return; }
        if(elapsed<500&&mobileLoadingSnapshot!=null)ResultImage(canvas,mobileLoadingSnapshot,new RectF(0,0,1920,1080),1);
        int saved=canvas.Save();float slant=1920*.07f;
        double wipe=mobileLoadingExit==0?LoadingEase(elapsed/500):exit*exit*(3-2*exit);
        float edge=(float)(-slant+(1920+2*slant)*wipe);
        using(var mask=mobileLoadingExit==0?Polygon([0,0,edge+slant,0,edge-slant,1080,0,1080]):Polygon([edge+slant,0,1920,0,1920,1080,edge-slant,1080]))canvas.ClipPath(mask);
        Fill(canvas,new RectF(0,0,1920,1080),Color.Rgb(9,12,24));
        if(mobileLoadingSkin!=null) {
            float fit=Math.Max(1920f/mobileLoadingSkin.Width,1080f/mobileLoadingSkin.Height),w=mobileLoadingSkin.Width*fit,h=mobileLoadingSkin.Height*fit;
            ResultImage(canvas,mobileLoadingSkin,new RectF((1920-w)/2,(1080-h)/2,(1920+w)/2,(1080+h)/2),1);
        }
        var rect=new RectF(230.4f,226.8f,856.8f,853.2f);
        if(elapsed>500&&jacket!=null) {
            int js=canvas.Save();float spread=(float)(626.4*LoadingEase((elapsed-500)/300)),cx=rect.CenterX(),cy=540,reach=1252.8f;
            using(var mask=Polygon([cx-reach-spread,cy-reach,cx-reach+spread,cy-reach,cx+reach+spread,cy+reach,cx+reach-spread,cy+reach]))canvas.ClipPath(mask);
            int crop=Math.Min(jacket.Width,jacket.Height);paint.Color=Color.White;paint.FilterBitmap=true;
            canvas.DrawBitmap(jacket,new Rect((jacket.Width-crop)/2,(jacket.Height-crop)/2,(jacket.Width+crop)/2,(jacket.Height+crop)/2),rect,paint);
            Stroke(canvas,rect,DifficultyColor(SelectedDifficulty?.Name??""),4);
            canvas.RestoreToCount(js);
        }
        var chart=SelectedSong?.Chart;
        string[] lines=[chart?.Title??"",chart?.Composer??"","DESIGNER: "+(chart?.DesignerFor(SelectedDifficulty)??""),SelectedDifficulty==null?"":DifficultyName(SelectedDifficulty.Name)+" Lv."+SelectedDifficulty.DisplayLevel];
        float[] sizes=[56.16f,35.64f,31.32f,38.88f];
        for(int i=0;i<lines.Length;i++) {
            double p=(elapsed-800-i*100)/100;if(p<=0)continue;
            var tr=new RectF(979.2f,1080*(.29f+i*.105f),1804.8f,1080*(.385f+i*.105f));
            paint.SetTypeface(Typeface.Default);paint.TextSize=sizes[i];float reveal=Math.Min(tr.Width(),paint.MeasureText(lines[i])+4);
            int ts=canvas.Save();canvas.ClipRect(tr.Left,tr.Top,tr.Left+(float)(reveal*LoadingEase(p)),tr.Bottom);
            ResultText(canvas,lines[i],tr,sizes[i],1);canvas.RestoreToCount(ts);
        }
        canvas.RestoreToCount(saved);PostInvalidateOnAnimation();
    }
}
