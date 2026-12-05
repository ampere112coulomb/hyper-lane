using Android.Graphics;
using Android.Views;
using Path=System.IO.Path;
namespace HyperLane.Android;
internal sealed partial class GameSurface
{
    private readonly MobileChapterMenu chapterMenu=new();
    private IReadOnlyList<MobileSong> allChapterSongs=[];
    private readonly Dictionary<string,Bitmap?> chapterArt=new();
    private float chapterTouchY;
    private void RefreshChapters(){chapterMenu.Refresh(DanPath("song"));foreach(var image in chapterArt.Values)image?.Dispose();chapterArt.Clear();}
    private void ApplyChapterSongs(bool all=false){songs=chapterMenu.Songs(allChapterSongs,all).ToArray();songIndex=difficultyIndex=0;selectionPosition=selectionTarget=0;selectionLoaded=null;}
    private void ActivateChapter(){var entry=chapterMenu.Entries[chapterMenu.Index];if(entry.Kind is "dan" or "practice"){ApplyChapterSongs(true);ChooseMobileMode(entry.Kind=="dan"?1:2);}else{chapterMenu.ActivateFilter();ApplyChapterSongs();ChooseMobileMode(0);}}
    private Bitmap? ChapterArt(int i,bool blur){var entry=chapterMenu.Entries[i];if(entry.Kind is "dan" or "practice")return null;string key=entry.Key+(blur?":blur":":sharp");if(chapterArt.TryGetValue(key,out var cached))return cached;using var original=File.Exists(entry.Image)?BitmapFactory.DecodeFile(entry.Image):menuBackground?.Copy(Bitmap.Config.Argb8888!,false);if(original==null)return chapterArt[key]=null;if(blur)return chapterArt[key]=MobileResultBackground.Create(original);var result=Bitmap.CreateBitmap(1200,650,Bitmap.Config.Argb8888!)!;using(var canvas=new Canvas(result)){float fit=Math.Max(1200f/original.Width,650f/original.Height);canvas.DrawBitmap(original,null,new RectF((1200-original.Width*fit)/2,(650-original.Height*fit)/2,(1200+original.Width*fit)/2,(650+original.Height*fit)/2),paint);}return chapterArt[key]=result;}
    private void DrawChapterMenu(Canvas canvas)
    {
        using(var strip=Polygon([200,0,1490,0,1652,1080,362,1080])){paint.SetStyle(Paint.Style.Fill);paint.Color=Color.Argb(105,2,4,14);canvas.DrawPath(strip,paint);}
        foreach(int i in chapterMenu.Visible()){var r=chapterMenu.Rect(i);float cut=r.Cut,e=chapterMenu.Expansion(i);bool active=i==chapterMenu.Index;int save=canvas.Save();using var shape=Polygon([r.X+cut,r.Y,r.X+r.Width+cut,r.Y,r.X+r.Width-cut,r.Y+r.Height,r.X-cut,r.Y+r.Height]);canvas.ClipPath(shape);Fill(canvas,new RectF(r.X-cut,r.Y,r.X+r.Width+cut,r.Y+r.Height),Color.Argb(220,1,2,7));
            if(ChapterArt(i,!active) is {} image){float left=r.X+r.Width*(.24f-.19f*e),width=r.Width*(.52f+.38f*e);int imageSave=canvas.Save();using var clip=Polygon([left+cut,r.Y,left+width+cut,r.Y,left+width-cut,r.Y+r.Height,left-cut,r.Y+r.Height]);canvas.ClipPath(clip);ResultImage(canvas,image,new RectF(left-cut,r.Y,left+width+cut,r.Y+r.Height),.42f+.58f*e);canvas.RestoreToCount(imageSave);}
            bool expanded=e>.5&&chapterMenu.Entries[i].Kind is not "dan" and not "practice";var text=expanded?new RectF(r.X+30,r.Y+r.Height-125,r.X+r.Width-80-cut,r.Y+r.Height-20):new RectF(r.X,r.Y,r.X+r.Width,r.Y+r.Height);ResultText(canvas,chapterMenu.Entries[i].Name,text,44+32*e,1,expanded?Paint.Align.Right:Paint.Align.Center);canvas.RestoreToCount(save);paint.Color=Color.Argb(active?245:145,255,255,255);paint.StrokeWidth=4;canvas.DrawLine(r.X+cut,r.Y,r.X-cut,r.Y+r.Height,paint);canvas.DrawLine(r.X+r.Width+cut,r.Y,r.X+r.Width-cut,r.Y+r.Height,paint);
        }
        ResultText(canvas,"←",new RectF(40,30,290,96),44,1,Paint.Align.Center);PostInvalidateDelayed(16);
    }
    private bool TouchChapters(MotionEvent e,float x,float y){if(e.ActionMasked==MotionEventActions.Down)chapterTouchY=y;if(e.ActionMasked!=MotionEventActions.Up)return true;if(Math.Abs(y-chapterTouchY)>45){chapterMenu.Move((int)Math.Round((chapterTouchY-y)/160));return true;}if(Hit(x,y,40,30,290,96)){BeginMenuTransition(Page.Title);return true;}foreach(int i in chapterMenu.Visible())if(chapterMenu.Rect(i).Contains(x,y)){if(i==chapterMenu.Index)ActivateChapter();else chapterMenu.Move(i-chapterMenu.Index);break;}Invalidate();return true;}
}
