using Android.Graphics;
namespace HyperLane.Android;
internal sealed partial class GameSurface
{
    private void DrawNativeResult(Canvas c)
    {
        if(session is not {} s)return;double t=(Environment.TickCount64-resultStartedAt)/1000d;float Phase(double at,double d)=>(float)Math.Clamp((t-at)/d,0,1);float a=Phase(.15,.65);
        Fill(c,new(0,0,1920,1080),Color.Rgb(8,12,29));if(resultBlur is {} blur)ResultImage(c,blur,new(0,0,1920,1080),.55f);DrawCosmicSky(c,t,a);
        void Panel(float x,float y,float w,float h,float opacity){Fill(c,new(x,y,x+w,y+h),Alpha(Color.Argb(128,12,13,32),opacity));Line(c,x,y,x+w,y,Alpha(Color.Rgb(104,91,159),opacity),2);}
        Panel(90,170,680,700,a);Panel(810,170,1020,300,a);Panel(810,490,1020,100,Phase(.3,.5));Panel(810,610,1020,260,Phase(.45,.5));
        ResultText(c,"RESULT",new(98,95,500,140),30,a);ResultText(c,s.Difficulty.Name+" Lv."+s.Difficulty.DisplayLevel,new(1400,100,1800,150),30,a,Paint.Align.Right);
        if(jacket is {} image)ResultImage(c,image,new(130,200,730,760),a);Line(c,130,790,710,790,Alpha(Color.Rgb(70,180,235),a),4);
        ResultText(c,s.Song.Chart.Title,new(135,792,730,844),42,a);ResultText(c,s.Song.Chart.Composer,new(135,842,730,875),24,a);ResultText(c,"DESIGNER: "+s.Song.Chart.DesignerFor(s.Difficulty),new(98,895,760,935),22,a);
        ResultText(c,"SCORE",new(865,215,1300,260),30,a);ResultText(c,((int)(s.Score*(1-Math.Pow(1-Phase(.5,1),3)))).ToString("D7"),new(865,280,1420,405),96,a);
        float rp=Phase(.8,.65),size=304*(1+.3f*(1-rp));if(ResultSprite("rank_box.png") is {} box)ResultImage(c,box,CenteredRect(1620,320,size),rp);if(MobileRank(s.Score,HyperLane.RankRules.IsFullCombo(s.Counts)) is {} rank)ResultImage(c,rank,CenteredRect(1620,320,size*.74f),rp);
        DrawRankSky(c,Phase(1,.8),s.Score>=1000000?Color.Rgb(255,222,115):HyperLane.RankRules.IsFullCombo(s.Counts)?Color.Rgb(153,223,255):Color.Rgb(172,168,244));
        int total=s.Counts.Sum();double accuracy=total==0?100:100d*(s.Counts[0]+s.Counts[1]*.75+s.Counts[2]*.5+s.Counts[3]*.25)/total;
        ResultText(c,"MAX COMBO  "+s.MaxCombo,new(865,510,1320,570),33,a);ResultText(c,$"ACCURACY  {accuracy:0.00}%",new(1370,510,1760,570),33,a,Paint.Align.Right);
        string[] labels=["PERFECT","GREAT","GOOD","BAD","MISS"];for(int i=0;i<5;i++){float x=865+i*180;ResultText(c,labels[i],new(x,630,x+150,680),24,Phase(.65+i*.06,.3),Paint.Align.Center);ResultText(c,s.Counts[i].ToString(),new(x,680,x+150,730),32,a,Paint.Align.Center);}
        int[] bins=new int[12];foreach(double offset in s.TimingOffsets)bins[Math.Clamp((int)Math.Floor((120-offset)/20),0,11)]++;int max=Math.Max(1,bins.Max());for(int i=0;i<12;i++){float h=96f*bins[i]/max*Phase(.9,.6);Fill(c,new(875+i*21,838-h,895+i*21,838),i<6?Color.Rgb(255,142,100):Color.Rgb(88,216,220));}Line(c,872,839,1145,839,Color.Gray,1);ResultText(c,"LATE       FAST",new(910,839,1140,865),18,a);
        string[] actions=["曲選択","リトライ","見返す"];for(int i=0;i<3;i++){float x=850+i*235;using var path=Polygon([x+24,960,x+220,960,x+196,1040,x,1040]);paint.Color=Alpha(Color.Argb(210,12,13,32),a);c.DrawPath(path,paint);ResultText(c,actions[i],new(x,960,x+220,1040),32,a,Paint.Align.Center);}
        DrawMobileUserName(c,true);DrawBadgeOverlay(c);PostInvalidateDelayed(16);
    }
    private void DrawCosmicSky(Canvas c,double seconds,float opacity)
    {
        foreach(var link in CosmosScene.Links){float alpha=CosmosScene.LinkOpacity(link,seconds,out float reveal)*opacity;if(alpha<=0)continue;var a=CosmosScene.Stars[link.A];var b=CosmosScene.Stars[link.B];Line(c,a.X,a.Y,a.X+(b.X-a.X)*reveal,a.Y+(b.Y-a.Y)*reveal,Color.Argb((int)(85*alpha),145,182,242),.85f);}
        paint.SetStyle(Paint.Style.Fill);foreach(var star in CosmosScene.Stars){double pulse=.5+.5*Math.Sin(seconds*star.Speed+star.Phase);paint.Color=Color.Argb((int)(210*opacity*(.19+.65*pulse)),194,215,255);c.DrawCircle(star.X,star.Y,star.Radius,paint);if(star.Radius<1.4)continue;paint.Color=Color.Argb((int)(26*opacity),150,173,255);c.DrawCircle(star.X,star.Y,star.Radius*4,paint);}
    }
    private void DrawRankSky(Canvas c,float opacity,Color color){float[] points=[1464,278,1501,204,1590,190,1716,216,1784,302,1744,410,1647,449,1510,421,1458,352];for(int i=0;i<points.Length/2;i++){float x=points[i*2],y=points[i*2+1];if(i>0)Line(c,points[i*2-2],points[i*2-1],x,y,Alpha(color,opacity*.55f),1.1f);paint.Color=Alpha(color,opacity*.8f);c.DrawCircle(x,y,2.5f,paint);}}
}
