namespace HyperLane.Android;

internal sealed partial class GameSurface
{
    // Scheduling now happens sample-by-sample inside the shared PCM mixer.
    private void StopSeScheduler()=>player?.ConfigureSe([],0,false,0);
    private void StartSeScheduler()=>player?.ConfigureSe(soundTimes,settings.AudioOffsetMs,
        MobileSoundPolicy.Scheduled(settings.AutoPlay,settings.AutoNoteSound),settings.SeVolume);
}
