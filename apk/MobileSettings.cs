using Android.Content;

namespace HyperLane.Android;

internal sealed class MobileSettings
{
    private const string PreferencesName = "game_settings";
    public double NoteSpeed { get; set; } = 1.6;
    public int AudioOffsetMs { get; set; }
    public int AudioBufferFrames { get; set; } = 512;
    public int BgmVolume { get; set; } = 80;
    public int BackgroundBrightness { get; set; } = 100;
    public bool PreferMusicVideo { get; set; } = true;
    public bool StageDecorations { get; set; } = true;
    public bool ChordLinks { get; set; } = true;
    public bool AutoPlay { get; set; }
    public bool AutoNoteSound { get; set; } = true;
    public int FpsLimit { get; set; }
    public int SeVolume { get; set; } = 80;
    public int PreviewVolume { get; set; } = 40;
    public int LaneTransparency { get; set; }
    public int LaneCover { get; set; }
    public int TouchHeight { get; set; } = 50;
    public bool LaneTouch { get; set; }
    public int KeyBeamOpacity { get; set; }
    public int KeyBeamLength { get; set; } = 50;
    public int PreviewBackgroundBrightness { get; set; } = 100;
    public int StartMarginMs { get; set; } = 1300;
    public int FeverAuraBrightness { get; set; } = 100;
    public string MovieResolution { get; set; } = "1280x720";

    public static MobileSettings Load(Context context, string name = PreferencesName)
    {
        ISharedPreferences preferences = context.GetSharedPreferences(name, FileCreationMode.Private)!;
        return new MobileSettings
        {
            NoteSpeed = Math.Clamp(preferences.GetFloat("note_speed", 1.6f), .5, 10),
            AudioOffsetMs = Math.Clamp(preferences.GetInt("audio_offset", 0), -1000, 1000),
            AudioBufferFrames = Math.Clamp(preferences.GetInt("audio_buffer_frames", 512), 64, 4096),
            BgmVolume = Math.Clamp(preferences.GetInt("bgm_volume", 80), 0, 100),
            BackgroundBrightness = Math.Clamp(preferences.GetInt("background_brightness", 100), 0, 100),
            PreferMusicVideo = preferences.GetBoolean("prefer_video", true),
            StageDecorations = preferences.GetBoolean("stage_decorations", true),
            ChordLinks = preferences.GetBoolean("chord_links", true),
            AutoPlay = preferences.GetBoolean("auto_play", false),
            AutoNoteSound = preferences.GetBoolean("auto_sound", true),
            FpsLimit = preferences.GetInt("fps_limit", 0) is 60 or 90 or 120 ? preferences.GetInt("fps_limit", 0) : 0,
            SeVolume = Math.Clamp(preferences.GetInt("se_volume", 80), 0, 100),
            PreviewVolume = Math.Clamp(preferences.GetInt("preview_volume", 40), 0, 100),
            LaneTransparency = Math.Clamp(preferences.GetInt("lane_transparency", 0), 0, 100),
            LaneCover = Math.Clamp(preferences.GetInt("lane_cover", 0), 0, 100),
            TouchHeight = Math.Clamp(preferences.GetInt("touch_height", 50), 0, 100),
            LaneTouch = preferences.GetBoolean("lane_touch", false),
            KeyBeamOpacity = Math.Clamp(preferences.GetInt("beam_opacity", 0), 0, 100),
            KeyBeamLength = Math.Clamp(preferences.GetInt("beam_length", 50), 0, 100),
            PreviewBackgroundBrightness = Math.Clamp(preferences.GetInt("preview_brightness", 100), 0, 100),
            StartMarginMs = Math.Clamp(preferences.GetInt("start_margin", 1300), 0, 5000),
            FeverAuraBrightness = Math.Clamp(preferences.GetInt("fever_brightness", 100), 0, 100),
            MovieResolution = preferences.GetString("movie_resolution", "1280x720") ?? "1280x720"
        };
    }

    public void Save(Context context, string name = PreferencesName)
    {
        context.GetSharedPreferences(name, FileCreationMode.Private)!.Edit()!
            .PutFloat("note_speed", (float)NoteSpeed)!
            .PutInt("audio_offset", AudioOffsetMs)!
            .PutInt("audio_buffer_frames", Math.Clamp(AudioBufferFrames,64,4096))!
            .PutInt("bgm_volume", BgmVolume)!
            .PutInt("background_brightness", BackgroundBrightness)!
            .PutBoolean("prefer_video", PreferMusicVideo)!
            .PutBoolean("stage_decorations", StageDecorations)!
            .PutBoolean("chord_links", ChordLinks)!
            .PutBoolean("auto_play", AutoPlay)!
            .PutBoolean("auto_sound", AutoNoteSound)!
            .PutInt("fps_limit", FpsLimit)!
            .PutInt("se_volume", SeVolume)!
            .PutInt("preview_volume", PreviewVolume)!
            .PutInt("lane_transparency", LaneTransparency)!
            .PutInt("lane_cover", LaneCover)!
            .PutInt("touch_height", TouchHeight)!
            .PutBoolean("lane_touch", LaneTouch)!
            .PutInt("beam_opacity", KeyBeamOpacity)!
            .PutInt("beam_length", KeyBeamLength)!
            .PutInt("preview_brightness", PreviewBackgroundBrightness)!
            .PutInt("start_margin", StartMarginMs)!
            .PutInt("fever_brightness", FeverAuraBrightness)!
            .PutString("movie_resolution", MovieResolution)!
            .Apply();
    }
}
