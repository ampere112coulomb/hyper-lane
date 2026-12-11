using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Webkit;
using Android.Provider;
using Java.Interop;
using System.Text.Json;
using Uri=Android.Net.Uri;
namespace HyperLane.Editor.Android;

[Activity(Label="Hyper Lane Editor",Icon="@drawable/editor_icon",MainLauncher=true,Theme="@android:style/Theme.Material.NoActionBar",ScreenOrientation=ScreenOrientation.Landscape,ConfigurationChanges=ConfigChanges.Orientation|ConfigChanges.ScreenSize|ConfigChanges.KeyboardHidden)]
public sealed class MainActivity:Activity
{
    private const string Host="appassets.androidplatform.net";
    private WebView? web;
    private IValueCallback? chooser;
    private Uri? chartUri;
    private string pendingSave="";
    private byte[]? pendingPng;
    private bool saving;
    private Uri? audioUri;
    private string requestedSong="";
    protected override void OnCreate(Bundle? state)
    {
        base.OnCreate(state);Window?.SetFlags(WindowManagerFlags.Fullscreen,WindowManagerFlags.Fullscreen);Window?.AddFlags(WindowManagerFlags.KeepScreenOn);
        web=new WebView(this);web.SetBackgroundColor(global::Android.Graphics.Color.Rgb(13,17,23));
        web.Settings.JavaScriptEnabled=true;web.Settings.DomStorageEnabled=true;web.Settings.MediaPlaybackRequiresUserGesture=false;
        web.Settings.AllowFileAccess=false;web.Settings.AllowContentAccess=true;web.Settings.SetSupportZoom(false);
        web.AddJavascriptInterface(new Bridge(this),"AndroidEditor");web.SetWebViewClient(new AssetClient(this));web.SetWebChromeClient(new ChromeClient(this));SetContentView(web);
        web.LoadUrl($"https://{Host}/editor.html");
        HideSystemBars();
    }
    // Reapply after returning from a picker or regaining focus. Edge swipes
    // can still reveal Android navigation temporarily.
#pragma warning disable CS0618
    private void HideSystemBars()
    {
        if(Window?.DecorView is not { } decor)return;
        decor.SystemUiVisibility=(StatusBarVisibility)(SystemUiFlags.ImmersiveSticky|SystemUiFlags.Fullscreen|SystemUiFlags.HideNavigation|SystemUiFlags.LayoutStable|SystemUiFlags.LayoutFullscreen|SystemUiFlags.LayoutHideNavigation);
    }
#pragma warning restore CS0618
    public override void OnWindowFocusChanged(bool hasFocus)
    {
        base.OnWindowFocusChanged(hasFocus);
        if(hasFocus)HideSystemBars();
    }
    private void Eval(string script)=>web?.EvaluateJavascript(script,null);
    private static string MobileAudioHtml(string html)=>html
        .Replace("const LANE_WIDTH = 50;","let LANE_WIDTH = 50;")
        .Replace("function saveEditorBackupNow() {","function saveEditorBackupNow() { return;")
        .Replace("setTimeout(restoreEditorBackupIfNeeded, 300);", "// Android: backup restore disabled")
        .Replace("new (window.AudioContext || window.webkitAudioContext)()","new (window.AudioContext || window.webkitAudioContext)({latencyHint:'interactive'})")
        .Replace("new (window.AudioContext||window.webkitAudioContext)()","new (window.AudioContext||window.webkitAudioContext)({latencyHint:'interactive'})")
        .Replace("const TEST_PLAY_SYNC_OFFSET_SECONDS = -0.096;","const TEST_PLAY_SYNC_OFFSET_SECONDS = 0;")
        .Replace("(audioCtx.currentTime - startTime) * playbackRate","(mobileOutputTime(audioCtx) - startTime) * playbackRate")
        .Replace("((audioCtx?.currentTime||testPlay.clockAt) - testPlay.clockAt)","((audioCtx ? mobileOutputTime(audioCtx) : testPlay.clockAt) - testPlay.clockAt)");
    private void Alert(string text)=>new AlertDialog.Builder(this)!.SetTitle("Hyper Lane Editor")!.SetMessage(text)!.SetPositiveButton("OK",(_,_)=>{})!.Show();
    private void PickChart()
    {
        var intent=new Intent(Intent.ActionOpenDocument);intent.AddCategory(Intent.CategoryOpenable);intent.SetType("*/*");
        intent.AddFlags(ActivityFlags.GrantReadUriPermission|ActivityFlags.GrantWriteUriPermission|ActivityFlags.GrantPersistableUriPermission);StartActivityForResult(intent,10);
    }
    private void SaveChart(string text,string name)
    {
        if(saving)return;pendingSave=text;
        if(chartUri!=null){try{WriteChart(chartUri);return;}catch(Exception e){Alert("元のファイルに保存できません。保存先を選択してください。\n"+e.Message);}}
        saving=true;var intent=new Intent(Intent.ActionCreateDocument);intent.AddCategory(Intent.CategoryOpenable);intent.SetType("application/octet-stream");intent.PutExtra(Intent.ExtraTitle,System.IO.Path.GetFileName(name));StartActivityForResult(intent,11);
    }
    private void WriteChart(Uri uri)
    {
        using var output=ContentResolver!.OpenOutputStream(uri,"wt")??throw new IOException("保存先を開けません。");
        var bytes=System.Text.Encoding.UTF8.GetBytes(pendingSave);output.Write(bytes);output.Flush();chartUri=uri;
        Eval("markEditorSaved();mobileStatus('保存しました');");
    }
    private void Receive(string json)
    {
        try{using var doc=JsonDocument.Parse(json);var root=doc.RootElement;string type=root.GetProperty("type").GetString()??"";
            if(type=="open-chart")PickChart();
            else if(type=="save-chart")SaveChart(root.GetProperty("text").GetString()??"",root.GetProperty("filename").GetString()??"chart.2d");
            else if(type=="save-overview-png"){
                if(pendingPng!=null)return;
                string encoded=root.GetProperty("base64").GetString()??"";if(encoded.Length>33554432)throw new IOException("PNGが大きすぎます。");
                var bytes=Convert.FromBase64String(encoded);if(bytes.Length<8||!bytes.AsSpan(0,8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}))throw new IOException("PNGが不正です。");
                var intent=new Intent(Intent.ActionCreateDocument);intent.AddCategory(Intent.CategoryOpenable);intent.SetType("image/png");
                intent.PutExtra(Intent.ExtraTitle,Path.GetFileName(root.GetProperty("filename").GetString()??"chart.png"));pendingPng=bytes;
                try{StartActivityForResult(intent,14);}catch{pendingPng=null;throw;}
            }
            else if(type=="finish")Finish();
            else if(type=="resolve-song")ResolveSong(root.GetProperty("name").GetString()??"");
            else if(type=="difficulty-audio")ResolveSong(root.GetProperty("filename").GetString()??"");
            else if(type=="choose-difficulty-audio")Eval("chooseMobileDifficultyAudio();");
            else if(type=="load-se")Eval("fetch('SE.ogg').then(r=>r.arrayBuffer()).then(b=>audioCtx.decodeAudioData(b)).then(b=>{seBuffer=b;}).catch(e=>console.warn(e));");
        }catch(Exception e){Alert(e.Message);}
    }
    private bool TrySong(Uri tree)
    {
        var root=DocumentsContract.GetTreeDocumentId(tree)!;
        var chartId=chartUri==null?"":DocumentsContract.GetDocumentId(chartUri);
        var parent=chartId?.Contains('/')==true?chartId[..chartId.LastIndexOf('/')]:root;
        var song=requestedSong.Replace('\\','/').Trim('"');
        if(song.StartsWith('/')||song.Split('/').Any(p=>p==".."))return false;
        foreach(var directory in new[]{parent,root}.Distinct())try{
            var candidate=DocumentsContract.BuildDocumentUriUsingTree(tree,directory+(directory.EndsWith(':')?"":"/")+song)!;
            using var probe=ContentResolver!.OpenInputStream(candidate);
            if(probe==null)continue;
            audioUri=candidate;Eval($"mobileLoadChartAudio({JsonSerializer.Serialize(song)});");return true;
        }catch{}
        return false;
    }
    private void ResolveSong(string name)
    {
        requestedSong=name;audioUri=null;
        if(string.IsNullOrWhiteSpace(name))return;
        foreach(var grant in ContentResolver!.PersistedUriPermissions)if(grant.IsReadPermission&&grant.Uri is {} uri&&DocumentsContract.IsTreeUri(uri)&&TrySong(uri))return;
        mobileFolderPicker();
    }
    private void mobileFolderPicker()
    {
        new AlertDialog.Builder(this)!.SetTitle("音源フォルダの許可")!.SetMessage("譜面と音源が入っているフォルダを選択してください。一度許可したフォルダは次回から自動で読み込みます。")!.SetPositiveButton("選択",(_,_)=>{
            var intent=new Intent(Intent.ActionOpenDocumentTree);intent.AddFlags(ActivityFlags.GrantReadUriPermission|ActivityFlags.GrantPersistableUriPermission);StartActivityForResult(intent,13);
        })!.SetNegativeButton("キャンセル",(_,_)=>{})!.Show();
    }
    private sealed class Bridge(MainActivity owner):Java.Lang.Object
    {
        [JavascriptInterface,Export("postMessage")]
        public void PostMessage(string json)=>owner.RunOnUiThread(()=>owner.Receive(json));
    }
    private sealed class AssetClient(MainActivity owner):WebViewClient
    {
        public override WebResourceResponse? ShouldInterceptRequest(WebView? view,IWebResourceRequest? request)
        {
            if(request?.Url?.Host!=Host)return new WebResourceResponse("text/plain","UTF-8",new MemoryStream());
            string name=request.Url.Path?.TrimStart('/')??"";
            if(name=="chart-audio")try{return new WebResourceResponse("application/octet-stream",null,owner.ContentResolver!.OpenInputStream(owner.audioUri!));}catch{return new WebResourceResponse("text/plain","UTF-8",new MemoryStream());}
            if(name is not ("editor.html" or "mobile-editor.js" or "mobile-editor.css" or "overview-core.js" or "mobile-overview.js" or "SE.ogg"))return new WebResourceResponse("text/plain","UTF-8",new MemoryStream());
            try{
                Stream stream=owner.Assets!.Open(name);
                if(name=="editor.html"){using var reader=new StreamReader(stream);string html=MobileAudioHtml(reader.ReadToEnd()).Replace("<head>","<head><meta name=\"viewport\" content=\"width=device-width,initial-scale=1,maximum-scale=1\">").Replace("</head>","<link rel=\"stylesheet\" href=\"mobile-editor.css\"></head>").Replace("</body>","<script src=\"mobile-editor.js\"></script><script src=\"overview-core.js\"></script><script src=\"mobile-overview.js\"></script></body>");stream=new MemoryStream(System.Text.Encoding.UTF8.GetBytes(html));}
                string mime=name.EndsWith(".html")?"text/html":name.EndsWith(".js")?"application/javascript":name.EndsWith(".css")?"text/css":"audio/ogg";
                return new WebResourceResponse(mime,"UTF-8",stream);
            }catch{return new WebResourceResponse("text/plain","UTF-8",new MemoryStream());}
        }
        public override bool ShouldOverrideUrlLoading(WebView? view,IWebResourceRequest? request)=>request?.Url?.Host!=Host;
    }
    private sealed class ChromeClient(MainActivity owner):WebChromeClient
    {
        public override bool OnShowFileChooser(WebView? view,IValueCallback? callback,FileChooserParams? parameters)
        {
            owner.chooser?.OnReceiveValue(null);owner.chooser=callback;
            var intent=new Intent(Intent.ActionOpenDocument);intent.AddCategory(Intent.CategoryOpenable);intent.SetType("*/*");intent.AddFlags(ActivityFlags.GrantReadUriPermission);owner.StartActivityForResult(intent,12);return true;
        }
    }
#pragma warning disable CS0672,CS0618
    protected override void OnActivityResult(int request,Result result,Intent? data)
    {
        base.OnActivityResult(request,result,data);
        if(request==14){var bytes=pendingPng;pendingPng=null;if(result==Result.Ok&&data?.Data!=null&&bytes!=null)try{using var output=ContentResolver!.OpenOutputStream(data.Data,"wt")??throw new IOException("保存先を開けません。");output.Write(bytes);output.Flush();Eval("mobileStatus('PNGを保存しました');");}catch(Exception e){Alert(e.Message);}return;}
        if(request==12){chooser?.OnReceiveValue(result==Result.Ok&&data?.Data!=null?new Uri[]{data.Data}:null);chooser=null;return;}
        if(request==11)saving=false;
        if(result!=Result.Ok||data?.Data==null)return;
        try{
            if(request==13){
                ContentResolver!.TakePersistableUriPermission(data.Data,ActivityFlags.GrantReadUriPermission);
                if(!TrySong(data.Data))Eval("mobileStatus('指定された音源が見つかりません。メニューから音源を選択してください');");
                return;
            }
            if(request==10){
                using var input=ContentResolver!.OpenInputStream(data.Data)!;using var reader=new StreamReader(input);string text=reader.ReadToEnd();
                if(text.Length>16_777_216)throw new IOException("譜面が大きすぎます。");
                try{ContentResolver.TakePersistableUriPermission(data.Data,data.Flags&(ActivityFlags.GrantReadUriPermission|ActivityFlags.GrantWriteUriPermission));}catch{}
                chartUri=data.Data;Eval($"audioBuffer=null;waveformData=[];document.getElementById('meta-song').value='';importChartText({JsonSerializer.Serialize(text)},'chart.2d');mobileStatus('譜面を読み込みました');AndroidEditor.postMessage(JSON.stringify({{type:'resolve-song',name:effectiveAudioFile()}}));");
            }else if(request==11)WriteChart(data.Data);
        }catch(Exception e){Alert("ファイル操作に失敗しました。\n"+e.Message);}
    }
    public override void OnBackPressed()=>Eval("mobileBack();");
#pragma warning restore CS0672,CS0618
    protected override void OnPause(){Eval("if(testPlay.active)exitTestPlay();if(isPlaying)togglePlayback();");web?.OnPause();base.OnPause();}
    protected override void OnResume(){base.OnResume();web?.OnResume();HideSystemBars();}
    protected override void OnDestroy(){chooser?.OnReceiveValue(null);web?.RemoveJavascriptInterface("AndroidEditor");web?.Destroy();base.OnDestroy();}
}
