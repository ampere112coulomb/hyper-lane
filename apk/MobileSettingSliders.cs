using Android.App;
using Android.Widget;

namespace HyperLane.Android;

internal sealed partial class GameSurface
{
    private static bool IsMobileSlider(int tab,int row) => tab==0?(row is >=0 and <=3 or 7):tab==1&&row is 0 or 1 or 2 or 4 or 6 or 7 or 8;
    private double MobileSliderValue(int tab,int row) => tab==0?row switch{0=>settings.NoteSpeed,1=>settings.BgmVolume,2=>settings.PreviewVolume,3=>settings.SeVolume,7=>settings.TouchHeight,_=>0}:row switch{0=>settings.LaneTransparency,1=>settings.BackgroundBrightness,2=>settings.PreviewBackgroundBrightness,4=>settings.FeverAuraBrightness,6=>settings.KeyBeamOpacity,7=>settings.KeyBeamLength,8=>settings.LaneCover,_=>0};
    private void SetMobileSlider(int tab,int row,double fraction)
    {
        int value=(int)Math.Round(fraction*100);
        if(tab==0)switch(row){case 0:settings.NoteSpeed=Math.Round(.5+Math.Round(fraction*190)*.05,2);break;case 1:settings.BgmVolume=value;break;case 2:settings.PreviewVolume=value;break;case 3:settings.SeVolume=value;break;case 7:settings.TouchHeight=value;break;}
        else switch(row){case 0:settings.LaneTransparency=value;break;case 1:settings.BackgroundBrightness=value;break;case 2:settings.PreviewBackgroundBrightness=value;break;case 4:settings.FeverAuraBrightness=value;break;case 6:settings.KeyBeamOpacity=value;break;case 7:settings.KeyBeamLength=value;break;case 8:settings.LaneCover=value;break;}
    }
    private void ShowMarginInput()
    {
        var input=new EditText(Context){Text=settings.StartMarginMs.ToString(),InputType=global::Android.Text.InputTypes.ClassNumber};input.SetSingleLine(true);
        new AlertDialog.Builder(Context!)!.SetTitle("開始前の余白（ms）")!.SetView(input)!.SetPositiveButton("適用",(_,_)=>{if(int.TryParse(input.Text,out int value)){settings.StartMarginMs=Math.Clamp(value,0,5000);settings.Save(Context!);Invalidate();}})!.SetNegativeButton("キャンセル",(_,_)=>{})!.Show();
    }
    private void ApplyMobileBuffer()
    {settings.AudioBufferFrames=Math.Clamp(settings.AudioBufferFrames,64,4096);player?.SetBufferFrames(settings.AudioBufferFrames);settings.Save(Context!);Invalidate();}
    private void ShowBufferInput()
    {
        var input=new EditText(Context){Text=settings.AudioBufferFrames.ToString(),InputType=global::Android.Text.InputTypes.ClassNumber};input.SetSingleLine(true);
        new AlertDialog.Builder(Context!)!.SetTitle("音声バッファ（64～4096 frames）")!.SetView(input)!.SetPositiveButton("適用",(_,_)=>{if(int.TryParse(input.Text,out int frames)){settings.AudioBufferFrames=frames;ApplyMobileBuffer();}})!.SetNegativeButton("キャンセル",(_,_)=>{})!.Show();
    }
}
