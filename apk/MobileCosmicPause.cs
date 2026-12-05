using Android.Graphics;
namespace HyperLane.Android;
internal sealed partial class GameSurface
{
    private void DrawPaused(Canvas canvas)
    {
        Fill(canvas,new(0,0,1920,1080),Color.Argb(174,2,4,14));using(var band=Polygon([-100,300,2020,300,1900,770,-220,770])){paint.Color=Color.Argb(205,7,8,24);canvas.DrawPath(band,paint);}
        ResultText(canvas,"HYPER LANE  /  BREAK",new(70,74,730,120),21,.65f);ResultText(canvas,"PAUSE",new(510,330,1410,410),64,1,Paint.Align.Center);ResultText(canvas,"一時停止",new(710,416,1210,451),23,.8f,Paint.Align.Center);
        string[] labels=["曲選択へ戻る","再開","リトライ"],icons=["⇥","▶","↻"];for(int i=0;i<3;i++){float x=430+i*380;ResultText(canvas,icons[i],new(x,495,x+300,600),76,1,Paint.Align.Center);ResultText(canvas,labels[i],new(x,618,x+300,670),30,1,Paint.Align.Center);}ScreenButton(canvas,"設定",new(1740,60,1850,190),25);
        if(session is {} s){ResultText(canvas,s.Song.Chart.Title,new(110,875,1400,950),42,1);ResultText(canvas,s.Difficulty.Name+" Lv."+s.Difficulty.DisplayLevel,new(110,950,1400,1000),26,.7f);}
    }
}
