using Android.Graphics;
using Android.Views;
using Android.Widget;
using System.Globalization;

namespace HyperLane.Android;

internal sealed partial class GameSurface
{
    private Bitmap? menuBackground, menuLogo, menuMist;
    private readonly Bitmap?[] menuParticleSprites = new Bitmap?[2];
    private readonly long menuStarted = Environment.TickCount64;
    private long frontStarted = Environment.TickCount64, menuTransitionStarted;
    private Page menuTransitionTarget;
    private bool menuTransitionSwitched, practiceMode, practicePlaying;
    private int modeIndex;
    private double practiceBeat, practiceViewBeat;
    private float practiceDownY;
    private double practiceDragStart;
    private bool practiceDragging;
    private MobilePracticeTiming PracticeTiming => SelectedSong is {} song && SelectedDifficulty is {} diff
        ? MobilePracticeTiming.At(song.Chart,diff,practiceBeat,settings.AudioOffsetMs) : default;
    private double PracticeAnchorChartSeconds => PracticeTiming.AnchorChart;
    private double PracticeStartRawSeconds => PracticeTiming.StartRaw;
    private bool PracticePreroll => practicePlaying && PracticeTiming.IsPreroll(ChartPlaybackSeconds);

    private void LoadFrontAssets()
    {
        Bitmap? Asset(string file) { try { using var stream = Context!.Assets!.Open(file); return BitmapFactory.DecodeStream(stream); } catch { return null; } }
        menuBackground = Asset("skin/background.png");
        menuLogo = Asset("skin/title_logo.png");
        if (menuLogo is {} logo)
        {
            using var small = Bitmap.CreateScaledBitmap(logo, 384, Math.Max(1, 384 * logo.Height / logo.Width), true);
            using var mistPaint = new Paint(PaintFlags.AntiAlias);
            using var blur = new BlurMaskFilter(8, BlurMaskFilter.Blur.Normal!);
            mistPaint.SetMaskFilter(blur);
            int[] offset = new int[2];
            using var mask = small!.ExtractAlpha(mistPaint, offset);
            if (mask != null)
            {
                menuMist = Bitmap.CreateBitmap(small.Width + 48, small.Height + 48, Bitmap.Config.Argb8888!)!;
                using var canvas = new Canvas(menuMist);
                mistPaint.SetMaskFilter(null); mistPaint.Color = Color.Argb(153, 255, 255, 255);
                canvas.DrawBitmap(mask, 24 + offset[0], 24 + offset[1], mistPaint);
            }
        }
        for (int i = 0; i < 2; i++)
        {
            var tint = i == 0 ? Color.Rgb(130,205,240) : Color.Rgb(185,150,240);
            var sprite = Bitmap.CreateBitmap(64,64,Bitmap.Config.Argb8888!)!;
            using var canvas = new Canvas(sprite);
            using var p = new Paint(PaintFlags.AntiAlias);
            using var gradient = new RadialGradient(32,32,32,
                [tint.ToArgb(), Color.Argb(41,tint.R,tint.G,tint.B).ToArgb(), Color.Transparent.ToArgb()], [0,.33f,1], Shader.TileMode.Clamp!);
            p.SetShader(gradient);canvas.DrawRect(0,0,64,64,p);menuParticleSprites[i]=sprite;
        }
    }

    private void DrawMenuBackground(Canvas canvas)
    {
        Fill(canvas,new RectF(0,0,1920,1080),Color.Rgb(8,12,23));
        if(menuBackground is {} image)
        {
            float fit=Math.Max(1920f/image.Width,1080f/image.Height), w=image.Width*fit,h=image.Height*fit;
            ResultImage(canvas,image,new RectF((1920-w)/2,(1080-h)/2,(1920+w)/2,(1080+h)/2),1);
        }
        double phase=(Environment.TickCount64%5000)/1000.0;
        double light=.25+(phase<2?.075*(1-Math.Cos(Math.PI*phase)):0);
        Fill(canvas,new RectF(0,0,1920,1080),Color.Argb((int)(255*(1-light)),0,0,0));
    }

    private void DrawMenuParticles(Canvas canvas)
    {
        double time=(Environment.TickCount64-menuStarted)/1000.0;
        for(int i=0;i<48;i++)
        {
            double age=(time/(16+i*17%15)+i*.61803398875)%1;
            double wave=time*(.55+i%5*.065)+i*2.399963;
            float x=(float)(1920*(.025+.95*((i*.7548776662)%1))+Math.Sin(wave)*1920*(.009+i%4*.003));
            float y=(float)(1080*(1.04-age*1.12)),r=(float)(1.3+i%5*.4);
            float alpha=(float)(95/255.0*Math.Max(0,Math.Min(1,Math.Min(age/.12,(1-age)/.18)))*(.8+.2*Math.Sin(wave*.7)));
            if(menuParticleSprites[i%3==0?0:1] is {} sprite)ResultImage(canvas,sprite,new RectF(x-r*3,y-r*3,x+r*3,y+r*3),alpha);
        }
    }

    private static double LogoOpacity(double seconds)
    {
        double phase=seconds%9.7;
        double Dip(double at,double width,double depth){double d=Math.Abs(phase-at)/width;return d>=1?0:depth*.5*(1+Math.Cos(Math.PI*d));}
        return Math.Clamp(.97-Dip(2.5,.38,.58)-Dip(3.18,.22,.32)-Dip(7.2,.62,.72),.2,1);
    }

    private void DrawFrontPage(Canvas canvas)
    {
        DrawMenuBackground(canvas);DrawMenuParticles(canvas);
        using(var wall=Polygon([0,0,1280,0,960,1080,0,1080]))
        {paint.Color=Color.Argb(30,12,3,23);paint.SetStyle(Paint.Style.Fill);canvas.DrawPath(wall,paint);}
        if(page==Page.Practice){DrawPracticePicker(canvas);PostInvalidateDelayed(33);return;}
        if(page==Page.Modes){DrawChapterMenu(canvas);return;}
        if(menuLogo is {} logo)
        {
            float w=1920*(page==Page.Title?.78f:.56f),h=w*logo.Height/logo.Width;
            float x=(1920-w)/2,y=(page==Page.Title?540:1080*.265f)-h/2;
            float opacity=(float)LogoOpacity((Environment.TickCount64-frontStarted)/1000.0);
            if(page==Page.Title&&menuMist is {} mist)
            {float scale=w/384;ResultImage(canvas,mist,new RectF(x-24*scale,y-24*scale,x-24*scale+mist.Width*scale,y-24*scale+mist.Height*scale),opacity);}
            ResultImage(canvas,logo,new RectF(x,y,x+w,y+h),opacity);
        }
        else ResultText(canvas,"Hyper Lane",new RectF(300,200,1620,600),150,1,Paint.Align.Center);
        if(page==Page.Title)ResultText(canvas,"PRESS ANY KEY",new RectF(0,988,1920,1053),30,1,Paint.Align.Center);
        else
        {
            Fill(canvas,new RectF(680,450,1240,452),Color.Argb(120,100,220,235));
            string[] labels=["free play","Dan mode","Practice Mode"];
            for(int i=0;i<3;i++)FrontButton(canvas,labels[i],new RectF(650,510+i*120,1270,606+i*120),i==modeIndex);
            FrontButton(canvas,"←",new RectF(40,30,290,96));
        }
        ResultText(canvas,"v0.6.9",new RectF(1500,994,1880,1044),20,.6f,Paint.Align.Center);
        PostInvalidateDelayed(33);
    }

    private void FrontButton(Canvas canvas,string text,RectF rect,bool active=false)
    {
        using var shape=Polygon([rect.Left+rect.Width()/10,rect.Top,rect.Right-rect.Width()/10,rect.Top,rect.Right,rect.CenterY(),rect.Right-rect.Width()/10,rect.Bottom,rect.Left+rect.Width()/10,rect.Bottom,rect.Left,rect.CenterY()]);
        paint.SetStyle(Paint.Style.Fill);paint.Color=active?Color.Argb(210,46,24,65):Color.Argb(160,7,3,13);canvas.DrawPath(shape,paint);
        paint.SetStyle(Paint.Style.Stroke);paint.StrokeWidth=2;paint.Color=active?Color.Rgb(180,125,245):Color.Argb(80,170,145,190);canvas.DrawPath(shape,paint);
        paint.SetStyle(Paint.Style.Fill);ResultText(canvas,text,rect,35,1,Paint.Align.Center);
    }

    private void BeginMenuTransition(Page target)
    {
        if(menuTransitionStarted!=0)return;
        StopSelectionPreview();
        menuTransitionTarget=target;menuTransitionStarted=Environment.TickCount64;menuTransitionSwitched=false;
        if(mobileLoadingSkin==null){using var stream=Context!.Assets!.Open("FusumaSkin.png");mobileLoadingSkin=BitmapFactory.DecodeStream(stream);}
        Invalidate();
    }
    private void AdvanceMenuTransition()
    {
        if(menuTransitionStarted==0)return;
        long elapsed=Environment.TickCount64-menuTransitionStarted;
        if(elapsed>=500&&!menuTransitionSwitched){page=menuTransitionTarget;frontStarted=Environment.TickCount64;menuTransitionSwitched=true;}
        if(elapsed>=1000)menuTransitionStarted=0;
    }
    private void DrawMenuTransition(Canvas canvas)
    {
        if(menuTransitionStarted==0)return;
        double elapsed=Environment.TickCount64-menuTransitionStarted;
        double p=elapsed<500?LoadingEase(elapsed/500):Math.Clamp((elapsed-500)/500,0,1);
        if(elapsed>=500)p=p*p*(3-2*p);
        float slant=134.4f,edge=(float)(-slant+(1920+slant*2)*p);
        int save=canvas.Save();
        using(var mask=elapsed<500?Polygon([0,0,edge+slant,0,edge-slant,1080,0,1080]):Polygon([edge+slant,0,1920,0,1920,1080,edge-slant,1080]))canvas.ClipPath(mask);
        Fill(canvas,new RectF(0,0,1920,1080),Color.Rgb(9,12,24));
        if(mobileLoadingSkin is {} image){float fit=Math.Max(1920f/image.Width,1080f/image.Height),w=image.Width*fit,h=image.Height*fit;ResultImage(canvas,image,new RectF((1920-w)/2,(1080-h)/2,(1920+w)/2,(1080+h)/2),1);}
        canvas.RestoreToCount(save);PostInvalidateOnAnimation();
    }

    private void ChooseMobileMode(int index)
    {
        modeIndex=index;
        danMode=index==1;danPlaying=false;
        if(danMode)LoadMobileDanCourses();
        practiceMode=index==2;practicePlaying=false;BeginMenuTransition(Page.Select);
    }
    internal bool HandleMenuKey(Keycode key)
    {
        if(menuTransitionStarted!=0)return true;
        if(key==Keycode.Back||key==Keycode.Escape){NavigateBack();return true;}
        if(page==Page.Title){BeginMenuTransition(Page.Modes);return true;}
        if(page==Page.Modes)
        {
            if(key==Keycode.DpadUp)chapterMenu.Move(-1);
            else if(key==Keycode.DpadDown)chapterMenu.Move(1);
            else if(key==Keycode.Enter)ActivateChapter();else return false;
            Invalidate();return true;
        }
        if(practicePlaying&&key==Keycode.R){StartSelected();return true;}
        return false;
    }
    internal void NavigateBack()
    {
        if(menuTransitionStarted!=0||page==Page.Loading||preparingMobilePlay)return;
        if(page==Page.Best30){CloseMobileBest30();return;}
        if(page==Page.DanResult){StopPlaying();return;}
        if(page==Page.Select)BeginMenuTransition(Page.Modes);
        else if(page==Page.Modes)BeginMenuTransition(Page.Title);
        else if(page==Page.Practice){page=Page.Select;Invalidate();}
        else if(page==Page.Settings){page=settingsReturn;Invalidate();}
        else if(practicePlaying)ReturnToPractice();
        else if(page==Page.Playing)PausePlaying();
        else if(page is Page.Paused or Page.Result)StopPlaying();
    }
    private bool TouchFrontPage(MotionEvent e,float x,float y)
    {
        if(page==Page.Practice)return TouchPracticePicker(e,x,y);
        if(page==Page.Modes)return TouchChapters(e,x,y);
        if(e.ActionMasked!=MotionEventActions.Up)return true;
        if(page==Page.Title)BeginMenuTransition(Page.Modes);
        else if(Hit(x,y,40,30,290,96))BeginMenuTransition(Page.Title);
        else for(int i=0;i<3;i++)if(Hit(x,y,650,510+i*120,1270,606+i*120))ChooseMobileMode(i);
        Invalidate();return true;
    }

    private void OpenPractice()
    {
        if(SelectedDifficulty==null)return;
        StopSelectionPreview();practiceBeat=practiceViewBeat=0;page=Page.Practice;Invalidate();
    }
    private void ReturnToPractice()
    {
        StopPlaying();page=Page.Practice;Invalidate();
    }
    private async Task SeekPracticeMedia()
    {
        if(player==null)return;
        long position=(long)(Math.Max(0,PracticeStartRawSeconds-(session?.Song.Chart.ChartOffset??0))*1000);
        if(position<=0)return;
        var ready=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler done=(_,_)=>ready.TrySetResult();player.SeekComplete+=done;
        try
        {
            player.SeekTo(position,global::Android.Media.MediaPlayerSeekMode.Closest);
            WithOptionalVideo(video=>video.SeekTo(position,global::Android.Media.MediaPlayerSeekMode.Closest));
            if(await Task.WhenAny(ready.Task,Task.Delay(10000))!=ready.Task)throw new TimeoutException("練習位置への音源移動に失敗しました。");
        }
        finally{player.SeekComplete-=done;}
    }
    private void UpdatePracticeVolume(double chartSeconds)
    {
        if(!practicePlaying||player==null)return;
        float volume=(float)(settings.BgmVolume/100.0*PracticeTiming.Gain(chartSeconds));
        player.SetVolume(volume,volume);
    }

    private void DrawPracticePicker(Canvas canvas)
    {
        FrontButton(canvas,"←",new RectF(40,30,290,96));
        ResultText(canvas,(SelectedSong?.Chart.Title??"")+" / "+DifficultyName(SelectedDifficulty?.Name??""),new RectF(410,25,1510,105),32,1,Paint.Align.Center);
        var rect=new RectF(650,130,1270,880);Fill(canvas,rect,Color.Argb(245,8,11,18));
        int lanes=SelectedDifficulty?.Lanes??6;float laneWidth=rect.Width()/lanes;
        float Y(double beat)=>(float)(rect.Bottom-(beat-practiceViewBeat)*58);
        for(int lane=0;lane<=lanes;lane++)Fill(canvas,new RectF(rect.Left+lane*laneWidth,rect.Top,rect.Left+lane*laneWidth+1,rect.Bottom),Color.Argb(75,110,115,135));
        for(double beat=Math.Ceiling(practiceViewBeat);beat<=practiceViewBeat+rect.Height()/58;beat++)
        {float y=Y(beat);Fill(canvas,new RectF(rect.Left,y,rect.Right,y+1),Color.Argb(75,110,115,135));ResultText(canvas,beat.ToString("0"),new RectF(580,y-14,640,y+14),14,.7f,Paint.Align.Right);}
        int save=canvas.Save();canvas.ClipRect(rect);
        if(SelectedDifficulty is {} diff)foreach(var note in diff.Notes)
        {
            if(note.EndBeat<practiceViewBeat||note.Beat>practiceViewBeat+rect.Height()/58)continue;
            int first=Math.Max(1,note.Lane),last=(int)Math.Min(lanes,(long)note.Lane+note.LaneSpan-1);if(last<first)continue;
            float x=rect.Left+(first-1)*laneWidth+3,w=(last-first+1)*laneWidth-6,y=Y(note.Beat),end=Y(note.EndBeat);
            Color color=note.Kind is 'H' or 'W'?Color.Rgb(212,167,39):note.Kind=='L'?Color.Rgb(188,140,255):note.Kind=='D'?Color.Rgb(248,81,73):note.Kind=='G'?Color.Rgb(16,185,129):note.LaneSpan>1?Color.Rgb(111,168,139):note.Lane%2==1?Color.White:Color.Rgb(88,166,255);
            if(!string.IsNullOrWhiteSpace(note.CustomColor))try{color=Color.ParseColor(note.CustomColor);}catch{}
            if(note.Kind is 'L' or 'G')Fill(canvas,new RectF(x,Math.Min(y,end),x+w,Math.Max(y,end)+5),Alpha(color,.4f));
            Fill(canvas,new RectF(x,y-5,x+w,y+5),color);
            if(note.Kind=='L')Fill(canvas,new RectF(x,end-5,x+w,end+5),note.HoldEnd?Color.Rgb(212,167,39):color);
        }
        float selected=Y(practiceBeat);Fill(canvas,new RectF(rect.Left,selected-1,rect.Right,selected+2),Color.Cyan);canvas.RestoreToCount(save);
        FrontButton(canvas,"▶",new RectF(42,950,252,1040));
        FrontButton(canvas,$"開始拍  {practiceBeat:0.####}",new RectF(290,950,770,1040));
        ResultText(canvas,"上下スワイプ：移動   タップ：開始拍\n8拍の余白から開始・スコアとリプレイは保存しません",new RectF(820,946,1900,1046),23,.8f);
    }
    private bool TouchPracticePicker(MotionEvent e,float x,float y)
    {
        if(e.ActionMasked==MotionEventActions.Down){practiceDownY=y;practiceDragStart=practiceViewBeat;practiceDragging=Hit(x,y,650,130,1270,880);}
        if(e.ActionMasked==MotionEventActions.Move&&practiceDragging){practiceViewBeat=Math.Max(0,practiceDragStart+(y-practiceDownY)/58);Invalidate();return true;}
        if(e.ActionMasked==MotionEventActions.Cancel){practiceDragging=false;return true;}
        if(e.ActionMasked!=MotionEventActions.Up)return true;
        bool dragged=practiceDragging&&Math.Abs(y-practiceDownY)>20;practiceDragging=false;
        if(Hit(x,y,40,30,290,96)){page=Page.Select;Invalidate();}
        else if(Hit(x,y,42,950,252,1040))StartSelected();
        else if(Hit(x,y,290,950,770,1040))
        {
            var input=new EditText(Context){Text=practiceBeat.ToString("0.####",CultureInfo.InvariantCulture),InputType=global::Android.Text.InputTypes.ClassNumber|global::Android.Text.InputTypes.NumberFlagDecimal};
            new global::Android.App.AlertDialog.Builder(Context!)!.SetTitle("練習の開始拍")!.SetView(input)!.SetPositiveButton("決定",(_,_)=>{if(double.TryParse(input.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out double beat)&&double.IsFinite(beat)){practiceBeat=practiceViewBeat=Math.Max(0,beat);Invalidate();}})!.SetNegativeButton("キャンセル",(_,_)=>{})!.Show();
        }
        else if(!dragged&&Hit(x,y,650,130,1270,880)){practiceBeat=Math.Max(0,Math.Round((practiceViewBeat+(880-y)/58)*4)/4);Invalidate();}
        return true;
    }
}
