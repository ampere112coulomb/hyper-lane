using Android.Content;
using Android.Media;
using Android.OS;

namespace HyperLane.Android;

// One PCM stream owns music, scheduled SE, manual SE and the presentation clock.
internal sealed class UnifiedAudioPlayer : IDisposable
{
    private readonly Context context;
    private readonly object gate=new();
    private readonly Handler ui=new(Looper.MainLooper!);
    private readonly AudioTimestamp outputStamp=new();
    private AudioTrack? track;
    private Thread? worker;
    private bool disposed,playing,completed;
    private string path="";
    private short[] music=[],effect=[];
    private static readonly object EffectGate=new();
    private static int cachedEffectRate;
    private static short[]? cachedEffect;
    private int rate=48000,cursor,seekFrame,nextEvent,generation;
    private int requestedBufferFrames=512;
    internal string BufferStatus => track is null ? "次の曲開始時に適用" : $"実測 {track.BufferSizeInFrames} frames / {track.BufferSizeInFrames*1000.0/rate:0.00} ms";
    internal void SetBufferFrames(int frames)
    {
        lock(gate){requestedBufferFrames=Math.Clamp(frames,64,4096);track?.SetBufferSizeInFrames(requestedBufferFrames);}
    }
    private long[] events=[];
    private bool scheduled;
    private float musicVolume=1,seVolume=1;
    private HyperLane.DanFailureDsp? failureDsp;
    private int failureRemaining;
    internal void BeginDanFailure(){lock(gate){failureDsp=new(rate,2,musicVolume);failureRemaining=rate*3;voices.Clear();scheduled=false;}}
    private readonly List<(int Frame,float Gain)> voices=[];
    internal event EventHandler? Completion;
    internal event EventHandler? SeekComplete;
    internal int Duration => (int)((long)music.Length*1000/(2*rate));
    internal bool IsPlaying { get {lock(gate)return playing;} }
    internal int CurrentPosition => (int)(PositionSeconds*1000);
    internal double PositionSeconds
    {
        get
        {
            lock(gate)
            {
                if(track is null)return seekFrame/(double)rate;
                long frames=(uint)track.PlaybackHeadPosition;
                if(playing&&track.GetTimestamp(outputStamp))
                {
                    double elapsed=(Java.Lang.JavaSystem.NanoTime()-outputStamp.NanoTime)/1e9;
                    if(elapsed>=0&&elapsed<.5)frames=(long)(outputStamp.FramePosition+elapsed*rate);
                }
                return Math.Clamp(seekFrame+frames,seekFrame,cursor)/(double)rate;
            }
        }
    }
    internal UnifiedAudioPlayer(Context context){this.context=context;}
    internal void SetDataSource(string value)=>path=value;
    internal static int OutputRate(Context context){var manager=(AudioManager?)context.GetSystemService(Context.AudioService);return int.TryParse(manager?.GetProperty(AudioManager.PropertyOutputSampleRate),out int native)&&native>=8000?native:48000;}
    internal static void PrepareAudioFile(Context context,string source){int rate=OutputRate(context);new PcmAudioCache(Path.Combine(context.FilesDir!.AbsolutePath,"pcm-audio")).GetOrCreate(source,rate,()=>Decode(source,rate),requireSaved:true);}
    internal void Prepare()
    {
        var manager=(AudioManager?)context.GetSystemService(Context.AudioService);
        rate=OutputRate(context);
        music=new PcmAudioCache(Path.Combine(context.FilesDir!.AbsolutePath,"pcm-audio")).GetOrCreate(path,rate,()=>Decode(path,rate));
        lock(EffectGate){if(cachedEffect==null||cachedEffectRate!=rate){using var asset=context.Assets!.OpenFd("SE.ogg");cachedEffect=Decode(asset.FileDescriptor,asset.StartOffset,asset.Length,rate);cachedEffectRate=rate;}effect=cachedEffect;}
        int minimum=AudioTrack.GetMinBufferSize(rate,ChannelOut.Stereo,Encoding.Pcm16bit);
        if(minimum<=0)throw new IOException("音声出力を初期化できません。");
        using var attrs=new AudioAttributes.Builder()!.SetUsage(AudioUsageKind.Game)!.SetContentType(AudioContentType.Music)!.Build();
        using var format=new AudioFormat.Builder()!.SetSampleRate(rate)!.SetChannelMask(ChannelOut.Stereo)!.SetEncoding(Encoding.Pcm16bit)!.Build();
        track=new AudioTrack.Builder()!.SetAudioAttributes(attrs)!.SetAudioFormat(format)!
            .SetTransferMode(AudioTrackMode.Stream)!.SetBufferSizeInBytes(Math.Max(minimum,4096*4))!
            .SetPerformanceMode(AudioTrackPerformanceMode.LowLatency)!.Build();
        if(track.State!=AudioTrackState.Initialized)throw new IOException("音声出力を初期化できません。");
        int burst=192;
        if(int.TryParse(manager?.GetProperty(AudioManager.PropertyOutputFramesPerBuffer),out int nativeBurst)&&nativeBurst>0)burst=nativeBurst;
        track.SetBufferSizeInFrames(requestedBufferFrames);
        global::Android.Util.Log.Info("HyperLaneAudio",$"Unified PCM rate={rate}, mode={track.PerformanceMode}, buffer={track.BufferSizeInFrames} frames");
        worker=new Thread(Pump){IsBackground=true,Name="HyperLane PCM mixer"};worker.Start();
    }
    internal void ConfigureSe(double[] seconds,int offsetMs,bool enabled,int volume)
    {
        lock(gate){events=UnifiedAudioMath.EventFrames(seconds,offsetMs,rate);scheduled=enabled;seVolume=volume/100f;nextEvent=0;while(nextEvent<events.Length&&events[nextEvent]<cursor)nextEvent++;}
    }
    internal void PlaySe(int volume){lock(gate){if(playing&&voices.Count<32)voices.Add((0,volume/100f));}}
    internal void SetVolume(float left,float right){lock(gate)musicVolume=Math.Clamp((left+right)*.5f,0,1);}
    internal void Start(){lock(gate){if(disposed)return;completed=false;track?.Play();playing=true;}}
    internal void Pause(){lock(gate){playing=false;track?.Pause();}}
    internal void Stop(){lock(gate){playing=false;track?.Pause();track?.Flush();voices.Clear();}}
    internal void SeekTo(long milliseconds,MediaPlayerSeekMode mode)
    {
        lock(gate){bool resume=playing;playing=false;track?.Pause();track?.Flush();generation++;cursor=seekFrame=(int)Math.Clamp(milliseconds*rate/1000,0,music.Length/2);voices.Clear();nextEvent=0;while(nextEvent<events.Length&&events[nextEvent]<cursor)nextEvent++;completed=false;if(resume){track?.Play();playing=true;}}
        ui.Post(()=>{if(!disposed)SeekComplete?.Invoke(this,EventArgs.Empty);});
    }
    private void Pump()
    {
        global::Android.OS.Process.SetThreadPriority(global::Android.OS.ThreadPriority.Audio);
        const int frames=192;
        var buffer=new short[frames*2];
        var failureSamples=new float[frames*2];
        int pendingOffset=0,pendingCount=0,bufferGeneration=0;
        while(true)
        {
            bool wait=true,notify=false;
            lock(gate)
            {
                if(disposed)return;
                if(bufferGeneration!=generation){pendingCount=pendingOffset=0;bufferGeneration=generation;}
                if(playing&&track is not null)
                {
                    if(cursor>=music.Length/2&&failureDsp is null)
                    {
                        if(PositionSeconds>=music.Length/(2.0*rate)-.002&&!completed){completed=true;playing=false;notify=true;}
                    }
                    else
                    {
                        // Do not fill a large queue: manual input should be audible promptly.
                        long heard=seekFrame+(uint)track.PlaybackHeadPosition;
                        if(cursor-heard<track.BufferSizeInFrames)
                        {
                            if(pendingCount==0)
                            {
                            int count=failureDsp is not null?Math.Min(frames,failureRemaining):Math.Min(frames,music.Length/2-cursor);
                            if(count<=0){playing=false;continue;}
                            for(int f=0;f<count;f++)
                            {
                                while(nextEvent<events.Length&&events[nextEvent]<=cursor+f)
                                {long at=events[nextEvent++];if(scheduled&&at>=cursor&&voices.Count<32)voices.Add((0,seVolume));}
                                float l=cursor+f<music.Length/2?music[(cursor+f)*2]*musicVolume:0,r=cursor+f<music.Length/2?music[(cursor+f)*2+1]*musicVolume:0;
                                float seLeft=0,seRight=0;
                                for(int v=voices.Count-1;v>=0;v--){var voice=voices[v];if(voice.Frame>=effect.Length/2){voices.RemoveAt(v);continue;}seLeft+=effect[voice.Frame*2]*voice.Gain;seRight+=effect[voice.Frame*2+1]*voice.Gain;voices[v]=(voice.Frame+1,voice.Gain);}
                                var mixed=UnifiedAudioMath.Mix(l,r,seLeft,seRight);
                                buffer[f*2]=mixed.Left;buffer[f*2+1]=mixed.Right;
                            }
                            if(failureDsp is not null){for(int i=0;i<count*2;i++)failureSamples[i]=musicVolume>0?buffer[i]/32768f/musicVolume:0;failureDsp.Process(failureSamples,0,count*2);for(int i=0;i<count*2;i++)buffer[i]=(short)Math.Clamp(failureSamples[i]*32767,short.MinValue,short.MaxValue);failureRemaining-=count;}
                            pendingOffset=0;pendingCount=count*2;
                            }
                            // Never block the render/input thread behind a full audio queue.
                            int written=track.Write(buffer,pendingOffset,pendingCount,WriteMode.NonBlocking);
                            if(written<0){playing=false;global::Android.Util.Log.Error("HyperLaneAudio",$"AudioTrack write failed: {written}");}
                            else if(written>0){pendingOffset+=written;pendingCount-=written;cursor+=written/2;wait=false;}
                        }
                    }
                }
            }
            if(notify)ui.Post(()=>{if(!disposed)Completion?.Invoke(this,EventArgs.Empty);});
            if(wait)Thread.Sleep(1);
        }
    }
    internal void Release()=>Dispose();
    public void Dispose()
    {
        lock(gate){if(disposed)return;disposed=true;playing=false;track?.Pause();}
        worker?.Join(2000);
        lock(gate){track?.Release();track?.Dispose();track=null;outputStamp.Dispose();ui.Dispose();music=[];effect=[];voices.Clear();}
    }
    private static short[] Decode(string path,int rate){using var extractor=new MediaExtractor();extractor.SetDataSource(path);return Decode(extractor,rate);}
    private static short[] Decode(Java.IO.FileDescriptor fd,long offset,long length,int rate){using var extractor=new MediaExtractor();extractor.SetDataSource(fd,offset,length);return Decode(extractor,rate);}
    private static short[] Decode(MediaExtractor extractor,int targetRate)
    {
        MediaFormat? format=null;
        for(int i=0;i<extractor.TrackCount;i++){var candidate=extractor.GetTrackFormat(i);if(candidate.GetString(MediaFormat.KeyMime)?.StartsWith("audio/")==true){format=candidate;extractor.SelectTrack(i);break;}candidate.Dispose();}
        if(format is null)throw new IOException("音源に音声トラックがありません。");
        using(format)
        using(var codec=MediaCodec.CreateDecoderByType(format.GetString(MediaFormat.KeyMime)!)!)
        using(var bytes=new MemoryStream())
        using(var info=new MediaCodec.BufferInfo())
        {
            int sourceRate=format.GetInteger(MediaFormat.KeySampleRate),channels=format.GetInteger(MediaFormat.KeyChannelCount);
            codec.Configure(format,null,null,0);codec.Start();
            try
            {
                bool inputDone=false,done=false;var timeout=System.Diagnostics.Stopwatch.StartNew();
                while(!done)
                {
                    if(timeout.Elapsed.TotalSeconds>120)throw new IOException("音源の読み込みがタイムアウトしました。");
                    if(!inputDone){int index=codec.DequeueInputBuffer(1000);if(index>=0){using var input=codec.GetInputBuffer(index)!;int size=extractor.ReadSampleData(input,0);if(size<0){codec.QueueInputBuffer(index,0,0,0,MediaCodecBufferFlags.EndOfStream);inputDone=true;}else{codec.QueueInputBuffer(index,0,size,extractor.SampleTime,0);extractor.Advance();}}}
                    int output=codec.DequeueOutputBuffer(info,1000);
                    if(output==(int)MediaCodecInfoState.OutputFormatChanged){using var changed=codec.OutputFormat;sourceRate=changed.GetInteger(MediaFormat.KeySampleRate);channels=changed.GetInteger(MediaFormat.KeyChannelCount);if(changed.ContainsKey("pcm-encoding")&&changed.GetInteger("pcm-encoding")!=(int)Encoding.Pcm16bit)throw new IOException("未対応のPCM形式です。");}
                    else if(output>=0){using var data=codec.GetOutputBuffer(output)!;if(info.Size>0){if(bytes.Length+info.Size>128*1024*1024)throw new IOException("試験版の音源サイズ上限を超えました。");var block=new byte[info.Size];data.Position(info.Offset);data.Get(block);bytes.Write(block);}done=(info.Flags&MediaCodecBufferFlags.EndOfStream)!=0;codec.ReleaseOutputBuffer(output,false);}
                }
            }
            finally{codec.Stop();codec.Release();}
            if(channels is <1 or >2||sourceRate<=0)throw new IOException("モノラル・ステレオ以外の音源は未対応です。");
            var raw=bytes.ToArray();int sourceFrames=raw.Length/(2*channels),targetFrames=(int)((long)sourceFrames*targetRate/sourceRate);
            if(targetFrames>32*1024*1024)throw new IOException("試験版の音源サイズ上限を超えました。");
            var pcm=new short[targetFrames*2];
            short Sample(int frame,int ch)=>System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(raw.AsSpan((frame*channels+Math.Min(ch,channels-1))*2,2));
            for(int f=0;f<targetFrames;f++){double position=f*(double)sourceRate/targetRate;int a=Math.Min((int)position,sourceFrames-1),b=Math.Min(a+1,sourceFrames-1);double fraction=position-a;for(int ch=0;ch<2;ch++)pcm[f*2+ch]=(short)(Sample(a,ch)*(1-fraction)+Sample(b,ch)*fraction);}
            return pcm;
        }
    }
}
