using Android.Content;
using Android.Graphics;
using Android.Views;
namespace HyperLane.Android;
internal sealed partial class GameSurface
{
    private Bitmap? externalLinkIcon;
    private void DrawExternalSongLink(Canvas c){if(SelectedSong?.Chart.LinkFor(SelectedDifficulty) is not {Length:>0})return;if(externalLinkIcon==null){using var stream=Context!.Assets!.Open("external-link.png");externalLinkIcon=BitmapFactory.DecodeStream(stream);}Fill(c,new(1664,96,1720,152),Color.Argb(165,8,12,29));if(externalLinkIcon is {} icon)ResultImage(c,icon,new(1664,96,1720,152),1);}
    private bool TouchExternalSongLink(MotionEvent e,float x,float y){if(!Hit(x,y,1664,96,1720,152)||SelectedSong?.Chart.LinkFor(SelectedDifficulty) is not {Length:>0} url)return false;if(e.ActionMasked==MotionEventActions.Up){try{Context!.StartActivity(new Intent(Intent.ActionView,global::Android.Net.Uri.Parse(url)));}catch(Exception ex){message="リンクを開けません: "+ex.Message;}}return true;}
}
