using Android.Content;
using Android.Media;

namespace HyperLane.Android;

internal sealed class MobileAudio : IDisposable
{
    private readonly SoundPool pool;
    private readonly int sample;
    internal MobileAudio(Context context)
    {
        using var attributes = new AudioAttributes.Builder()!.SetUsage(AudioUsageKind.Game)!.SetContentType(AudioContentType.Sonification)!.Build();
        pool = new SoundPool.Builder()!.SetMaxStreams(32)!.SetAudioAttributes(attributes)!.Build()!;
        using var asset = context.Assets!.OpenFd("SE.ogg");
        sample = pool.Load(asset, 1);
    }
    internal void Play(int volume)
    { if (volume > 0) pool.Play(sample, volume / 100f, volume / 100f, 1, 0, 1); }
    public void Dispose() { pool.Release(); pool.Dispose(); }
}
