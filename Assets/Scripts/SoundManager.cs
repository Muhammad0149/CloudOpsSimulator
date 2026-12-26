using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Every sound effect. The file has the same name in snake case: UiClick is ui_click.</summary>
public enum Sound
{
    UiClick, UiBack, UiError,
    NodePlace, CableConnect, NodeUpgrade, NodeRepair, NodeSell,
    RequestServed, RequestDropped, AttackBlocked, AttackBreach,
    AlertWarning, AlertDanger,
    LevelWon, GameOver
}

/// <summary>
/// Plays music and sound effects. Creates itself when the game starts and stays through scene changes.
/// The files are in Resources/Audio and are found by name, so replacing a file replaces the sound.
/// A missing file only means silence.
///
/// Keeping it pleasant:
///  - each sound has its own loudness and a shortest time between two plays, so busy traffic doesn't rattle;
///  - traffic sounds get quieter the faster they come, and vary a little in pitch;
///  - a click stays silent when the same action already makes a sound of its own;
///  - the music steps back while the game is paused and for the end screens.
/// </summary>
public class SoundManager : MonoBehaviour
{
    private const string EffectsFolder = "Audio/Effects/";
    private const string MusicFolder = "Audio/Music/";

    private class Effect
    {
        public float Volume;      // evens out the loudness of the files
        public float MinGap;      // shortest time between two plays, in real seconds
        public float PitchSpread; // how much the pitch varies
        public bool IsTraffic;
        public AudioClip Clip;
        public AudioSource[] Sources; // two in turn, so a repeat doesn't cut off the one before
        public int Next;
        public float LastPlayed = -100f;
    }

    private static readonly Dictionary<Sound, Effect> Effects = new Dictionary<Sound, Effect>
    {
        { Sound.UiClick,        new Effect { Volume = 0.45f, MinGap = 0.05f } },
        { Sound.UiBack,         new Effect { Volume = 0.50f, MinGap = 0.05f } },
        { Sound.UiError,        new Effect { Volume = 0.45f, MinGap = 0.20f } },
        { Sound.NodePlace,      new Effect { Volume = 0.75f, MinGap = 0.08f, PitchSpread = 0.04f } },
        { Sound.CableConnect,   new Effect { Volume = 1.00f, MinGap = 0.08f, PitchSpread = 0.04f } },
        { Sound.NodeUpgrade,    new Effect { Volume = 0.55f, MinGap = 0.10f } },
        { Sound.NodeRepair,     new Effect { Volume = 0.95f, MinGap = 0.20f } },
        { Sound.NodeSell,       new Effect { Volume = 0.50f, MinGap = 0.10f } },
        { Sound.RequestServed,  new Effect { Volume = 0.30f, MinGap = 0.14f, PitchSpread = 0.08f, IsTraffic = true } },
        { Sound.RequestDropped, new Effect { Volume = 0.50f, MinGap = 0.25f, PitchSpread = 0.06f, IsTraffic = true } },
        { Sound.AttackBlocked,  new Effect { Volume = 0.28f, MinGap = 0.25f, PitchSpread = 0.08f, IsTraffic = true } },
        { Sound.AttackBreach,   new Effect { Volume = 0.35f, MinGap = 0.60f, PitchSpread = 0.04f, IsTraffic = true } },
        { Sound.AlertWarning,   new Effect { Volume = 0.40f, MinGap = 1.50f } },
        { Sound.AlertDanger,    new Effect { Volume = 0.30f, MinGap = 2.00f } },
        { Sound.LevelWon,       new Effect { Volume = 0.60f, MinGap = 1.00f } },
        { Sound.GameOver,       new Effect { Volume = 0.65f, MinGap = 1.00f } }
    };

    private const float MenuMusicVolume = 0.35f;
    private const float GameMusicVolume = 0.40f;
    private const float PausedMusic = 0.55f;    // share of the normal volume
    private const float MusicFadeSeconds = 1.2f;
    private const float CalmTrafficSeconds = 0.7f; // traffic sounds this far apart play at full volume

    private static SoundManager _instance;

    private readonly AudioSource[] _music = new AudioSource[2]; // the current track and the one fading out
    private readonly float[] _musicFade = new float[2];
    private readonly float[] _musicVolume = new float[2];
    private int _track;
    private float _musicLevel = 1f; // lower while paused, silent during a jingle
    private float _jingleUntil = -1f;
    private float _userMusic = 1f, _userEffects = 1f;
    private Sound? _pendingMenuSound;
    private int _ownSoundFrame = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        if (_instance != null) return;
        var obj = new GameObject("SoundManager");
        DontDestroyOnLoad(obj);
        obj.AddComponent<SoundManager>();
    }

    private void Awake()
    {
        _instance = this;
        var missing = new List<string>();

        foreach (KeyValuePair<Sound, Effect> pair in Effects)
        {
            Effect e = pair.Value;
            string file = FileName(pair.Key);
            e.Clip = Resources.Load<AudioClip>(EffectsFolder + file);
            e.LastPlayed = -100f; // the table outlives a play session when domain reload is off
            if (e.Clip == null) missing.Add(file);
            e.Sources = new[] { AddSource(e.Clip, false), AddSource(e.Clip, false) };
        }
        for (int i = 0; i < _music.Length; i++) _music[i] = AddSource(null, true);

        if (missing.Count > 0) Debug.LogWarning($"[SOUND] No file for: {string.Join(", ", missing)}. They stay silent.");
        ReadSettings();
        GameSettings.Changed += ReadSettings;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        GameSettings.Changed -= ReadSettings;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (_instance == this) _instance = null;
    }

    private AudioSource AddSource(AudioClip clip, bool loop)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = loop;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.priority = loop ? 0 : 128;
        return source;
    }

    private void ReadSettings()
    {
        _userMusic = GameSettings.MusicVolume;
        _userEffects = GameSettings.EffectsVolume;
    }

    private static string FileName(Sound sound) => Regex.Replace(sound.ToString(), "(?<=[a-z])(?=[A-Z])", "_").ToLowerInvariant();

    // ─── Effects ─────────────────────────────────────

    public static void Play(Sound sound)
    {
        if (_instance != null) _instance.Request(sound);
    }

    /// <summary>The sound of a message on screen. Informative ones are silent.</summary>
    public static void PlayAlert(AlertType type)
    {
        if (type == AlertType.Warning) Play(Sound.AlertWarning);
        else if (type == AlertType.Danger) Play(Sound.AlertDanger);
    }

    private void Request(Sound sound)
    {
        switch (sound)
        {
            // These wait for the end of the frame: whatever the click did may have a better sound.
            case Sound.UiClick:
                if (!_pendingMenuSound.HasValue) _pendingMenuSound = sound;
                return;
            case Sound.UiBack:
                _pendingMenuSound = sound;
                return;

            case Sound.AlertWarning:
            case Sound.AlertDanger:
                // The breach has just been heard, and nothing should talk over a jingle.
                if (Since(Sound.AttackBreach) < 0.1f || Time.unscaledTime < _jingleUntil) return;
                if (sound == Sound.AlertWarning && Since(Sound.AlertDanger) < 0.5f) return;
                break;

            case Sound.LevelWon:
            case Sound.GameOver:
                if (Effects[sound].Clip != null) _jingleUntil = Time.unscaledTime + Effects[sound].Clip.length;
                break;
        }
        if (!Effects[sound].IsTraffic) _ownSoundFrame = Time.frameCount;
        PlayNow(sound);
    }

    private static float Since(Sound sound) => Time.unscaledTime - Effects[sound].LastPlayed;

    private void PlayNow(Sound sound)
    {
        Effect e = Effects[sound];
        float since = Time.unscaledTime - e.LastPlayed;
        if (e.Clip == null || since < e.MinGap) return;
        e.LastPlayed = Time.unscaledTime;
        if (_userEffects <= 0f) return;

        AudioSource source = e.Sources[e.Next];
        e.Next = 1 - e.Next;
        float busy = e.IsTraffic ? Mathf.Lerp(0.5f, 1f, since / CalmTrafficSeconds) : 1f;
        source.volume = e.Volume * busy * _userEffects;
        source.pitch = 1f + Random.Range(-e.PitchSpread, e.PitchSpread);
        source.Play();
    }

    private void LateUpdate()
    {
        if (_pendingMenuSound.HasValue && _ownSoundFrame != Time.frameCount) PlayNow(_pendingMenuSound.Value);
        _pendingMenuSound = null;
        UpdateMusic();
    }

    // ─── Music ───────────────────────────────────────

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive) return; // the very first scene reports neither mode
        _jingleUntil = -1f;
        bool menu = scene.name == CampaignManager.MenuSceneName;
        PlayMusic(menu ? "music_menu" : "music_game", menu ? MenuMusicVolume : GameMusicVolume);
    }

    /// <summary>Fades over to a track. The same track simply plays on, for example after a restart.</summary>
    private void PlayMusic(string file, float volume)
    {
        AudioSource current = _music[_track];
        if (current.clip != null && current.clip.name == file && current.isPlaying) return;

        AudioClip clip = Resources.Load<AudioClip>(MusicFolder + file);
        if (clip == null) Debug.LogWarning($"[SOUND] No file for: {file}. There is no music here.");
        _track = 1 - _track;
        _music[_track].Stop();
        _music[_track].clip = clip;
        _musicVolume[_track] = volume;
        _musicFade[_track] = 0f;
        if (clip != null) _music[_track].Play();
    }

    private void UpdateMusic()
    {
        float step = Mathf.Min(Time.unscaledDeltaTime, 0.1f) / MusicFadeSeconds; // no jump after loading a scene

        NetworkTelemetry t = NetworkTelemetry.Instance;
        float level = Time.unscaledTime < _jingleUntil ? 0f : t != null && (t.IsPaused || t.IsGameOver || HUDManager.Instance != null && HUDManager.Instance.IsModalOpen) ? PausedMusic : 1f;
        _musicLevel = Mathf.MoveTowards(_musicLevel, level, step * (level == 0f ? 4f : 1f));

        for (int i = 0; i < _music.Length; i++)
        {
            _musicFade[i] = Mathf.MoveTowards(_musicFade[i], i == _track ? 1f : 0f, step);
            _music[i].volume = _musicVolume[i] * _musicFade[i] * _musicLevel * _userMusic;
            if (i != _track && _musicFade[i] <= 0f && _music[i].isPlaying) _music[i].Stop();
        }
    }
}
