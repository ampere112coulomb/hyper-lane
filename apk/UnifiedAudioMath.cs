namespace HyperLane.Android;

internal static class UnifiedAudioMath
{
    internal static long[] EventFrames(IEnumerable<double> seconds,int offsetMs,int sampleRate)
        =>seconds.Select(s=>(long)Math.Round((s+offsetMs/1000.0)*sampleRate)).Distinct().Order().ToArray();
    internal static short Clip(float value)=>(short)Math.Clamp(value,short.MinValue,short.MaxValue);
    // Preserve BGM gain. Only the additive SE is reduced when headroom is tight.
    internal static (short Left,short Right) Mix(float musicLeft,float musicRight,float seLeft,float seRight)
    {
        const float referenceSeGain=.5f;
        seLeft*=referenceSeGain;seRight*=referenceSeGain;
        float gain=Math.Min(Headroom(musicLeft,seLeft),Headroom(musicRight,seRight));
        return (Clip(musicLeft+seLeft*gain),Clip(musicRight+seRight*gain));
    }
    private static float Headroom(float music,float se)
        =>se>0?Math.Clamp((short.MaxValue-music)/se,0,1):se<0?Math.Clamp((music-short.MinValue)/-se,0,1):1;
}
