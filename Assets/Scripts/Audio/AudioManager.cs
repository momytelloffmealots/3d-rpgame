using FMOD.Studio;
using FMODUnity;
using UnityEngine;
using System.Collections.Generic;

[DefaultExecutionOrder(-100)]
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Range(0.0001f, 1f)] public float defaultBgmVolume = 0.25f;
    [Range(0.0001f, 1f)] public float defaultSfxVolume = 1f;
    public bool autoFixDuplicateAudioListeners = true;

    private AudioChannel bgm;
    private AudioChannel sfx;
    private bool playerDead;
    private bool inMainMenu;
    private float nextShortDuckKey = float.NegativeInfinity;
    private readonly Dictionary<AudioCategory, (float volume, bool muted)> categories = new();
    private readonly Dictionary<AudioSource, float> environmentSources = new();

    public event System.Action OnVolumeChanged;

    public float CurrentBgmVolume => bgm.Volume;
    public float CurrentSfxVolume => sfx.Volume;
    public bool IsBgmMuted => bgm.Muted;
    public bool IsSfxMuted => sfx.Muted;
    public bool IsInMainMenu => inMainMenu;

    // Các scene cũ chỉ có MenuAudioManager và lưu giá trị mặc định trên menu.
    public static AudioManager GetOrCreate()
    {
        if (Instance != null) return Instance;

        var menu = FindAnyObjectByType<MenuAudioManager>(FindObjectsInactive.Include);
        var host = new GameObject(nameof(AudioManager));
        host.SetActive(false);
        var manager = host.AddComponent<AudioManager>();
        if (menu != null)
        {
            manager.defaultBgmVolume = menu.defaultBgmVolume;
            manager.defaultSfxVolume = menu.defaultSfxVolume;
        }
        host.SetActive(true);
        return manager;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
        bgm = new AudioChannel("BGM", defaultBgmVolume);
        sfx = new AudioChannel("SFX", defaultSfxVolume);
        LoadCategories();
    }

    private void Start()
    {
        if (Instance != this) return;
        if (autoFixDuplicateAudioListeners) FixDuplicateAudioListeners();
        foreach (var source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (source.clip != null && source.clip.name.EndsWith("www_tiengdong_com") &&
                source.GetComponent<Weapon>() == null)
                environmentSources[source] = source.volume;
        }
        ApplyAllVolumes();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            if (bgm != null) bgm.SetPaused(false);
            if (sfx != null) sfx.SetPaused(false);
            Instance = null;
        }
    }

    public void SetBGMVolume(float volume)
    {
        bgm.SetVolume(volume, playerDead || inMainMenu);
        bgm.SetPaused(inMainMenu);
        OnVolumeChanged?.Invoke();
    }

    public void SetBGMMuted(bool muted)
    {
        bgm.SetMuted(muted, playerDead || inMainMenu);
        bgm.SetPaused(inMainMenu);
        OnVolumeChanged?.Invoke();
    }

    public void SetSFXVolume(float volume)
    {
        sfx.SetVolume(volume, inMainMenu);
        sfx.SetPaused(inMainMenu);
        ApplyEnvironmentVolume();
        OnVolumeChanged?.Invoke();
    }

    public void SetSFXMuted(bool muted)
    {
        sfx.SetMuted(muted, inMainMenu);
        sfx.SetPaused(inMainMenu);
        ApplyEnvironmentVolume();
        OnVolumeChanged?.Invoke();
    }

    public void SetPlayerDead(bool dead)
    {
        playerDead = dead;
        bgm.Apply(playerDead || inMainMenu, inMainMenu);
    }

    /// <summary>
    /// Khi đang ở Main Menu: tạm dừng và tắt tiếng toàn bộ bus FMOD trong game (bus:/BGM & bus:/SFX)
    /// để nhường không gian cho nhạc nền Main Menu riêng và không lọt SFX trong map.
    /// </summary>
    public void SetInMainMenu(bool menuActive)
    {
        inMainMenu = menuActive;
        ApplyAllVolumes();
    }

    public void ApplyAllVolumes()
    {
        bgm.Trim = CategoryGain(AudioCategory.GameMusic);
        bgm.Apply(playerDead || inMainMenu, inMainMenu);
        sfx.Apply(inMainMenu, inMainMenu);
        ApplyEnvironmentVolume();
        OnVolumeChanged?.Invoke();
    }

    public float GetCategoryVolume(AudioCategory category) => categories[category].volume;
    public bool IsCategoryMuted(AudioCategory category) => categories[category].muted;

    public void SetCategoryVolume(AudioCategory category, float volume)
    {
        if (volume <= 0f) SetCategoryMuted(category, true);
        else SaveCategory(category, Mathf.Clamp01(volume), false);
    }

    public void SetCategoryMuted(AudioCategory category, bool muted) =>
        SaveCategory(category, GetCategoryVolume(category), muted);

    public static float CategoryGain(AudioCategory category)
    {
        if (Instance == null) return 1f;
        var setting = Instance.categories[category];
        return setting.muted ? 0f : setting.volume;
    }

    public static float UnitySfxGain(AudioCategory category)
    {
        var audio = Instance;
        if (audio == null) return 1f;
        return audio.IsSfxMuted ? 0f : audio.CurrentSfxVolume * CategoryGain(category);
    }

    public static void KeyBgmFromUnity(float gain, bool sustained = false)
    {
        var audio = Instance;
        if (audio == null || audio.inMainMenu || audio.IsSfxMuted || gain <= 0.001f) return;

        // The key event is silent at the output. Its signal reaches the BGM compressor before the fader.
        if (!sustained && Time.unscaledTime < audio.nextShortDuckKey) return;
        string path = sustained ? "event:/Mix Control/Duck Result" : "event:/Mix Control/Duck Short";
        if (RuntimeManager.StudioSystem.getEvent(path, out var description) != FMOD.RESULT.OK ||
            description.createInstance(out var key) != FMOD.RESULT.OK) return;

        if (!sustained) audio.nextShortDuckKey = Time.unscaledTime + 0.12f;
        key.setVolume(Mathf.Clamp01(gain));
        key.start();
        key.release();
    }

    public static void PlayFmod(EventReference sound, AudioCategory category, GameObject host, bool attach = false)
    {
        float gain = CategoryGain(category);
        if (sound.IsNull || gain <= 0f) return;
        var instance = RuntimeManager.CreateInstance(sound);
        instance.set3DAttributes(RuntimeUtils.To3DAttributes(host));
        if (attach) RuntimeManager.AttachInstanceToGameObject(instance, host);
        instance.setVolume(gain);
        instance.start();
        instance.release();
    }

    private void ApplyEnvironmentVolume()
    {
        float gain = UnitySfxGain(AudioCategory.Environment);
        foreach (var (source, baseVolume) in environmentSources)
            if (source != null) source.volume = baseVolume * gain;
    }

    private void LoadCategories()
    {
        foreach (AudioCategory category in System.Enum.GetValues(typeof(AudioCategory)))
        {
            string key = CategoryKey(category);
            float volume = Mathf.Clamp01(PlayerPrefs.GetFloat(key, 1f));
            bool muted = volume <= 0f || PlayerPrefs.GetInt(key + "_Mute", 0) == 1;
            categories[category] = (volume > 0f ? volume : 1f, muted);
        }
    }

    private void SaveCategory(AudioCategory category, float volume, bool muted)
    {
        categories[category] = (volume, muted);
        string key = CategoryKey(category);
        PlayerPrefs.SetFloat(key, volume);
        PlayerPrefs.SetInt(key + "_Mute", muted ? 1 : 0);
        PlayerPrefs.Save();
        ApplyAllVolumes();
    }

    private static string CategoryKey(AudioCategory category) => $"Setting_Audio_{category}";

    [ContextMenu("Reset All Audio Settings To Default")]
    public void ResetToDefault()
    {
        ResetSavedSettings();
        if (!Application.isPlaying) return;
        bgm = new AudioChannel("BGM", defaultBgmVolume);
        sfx = new AudioChannel("SFX", defaultSfxVolume);
        LoadCategories();
        ApplyAllVolumes();
    }

    public static void ResetSavedSettings()
    {
        AudioChannel.ClearSettings("BGM");
        AudioChannel.ClearSettings("SFX");
        foreach (AudioCategory category in System.Enum.GetValues(typeof(AudioCategory)))
        {
            string key = CategoryKey(category);
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.DeleteKey(key + "_Mute");
        }
        PlayerPrefs.Save();
    }

    private static void FixDuplicateAudioListeners()
    {
        var listeners = FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
        var mainCamera = Camera.main;
        var primary = mainCamera != null ? mainCamera.GetComponent<AudioListener>() : null;

        foreach (var listener in listeners)
        {
            if (!listener.enabled) continue;
            if (primary == null || !primary.enabled) primary = listener;
            else if (listener != primary) listener.enabled = false;
        }
    }

    private sealed class AudioChannel
    {
        private const float MinVolume = 0.0001f;
        private readonly string busPath;
        private readonly string volumeKey;
        private readonly string lastVolumeKey;
        private readonly string muteKey;
        private Bus bus;
        private float lastVolume;

        public float Volume => Muted ? MinVolume : lastVolume;
        public bool Muted { get; private set; }
        public float Trim { get; set; } = 1f;

        public AudioChannel(string name, float defaultVolume)
        {
            busPath = "bus:/" + name;
            volumeKey = $"Setting_{name}_Volume";
            lastVolumeKey = $"Setting_Last_{name}_Volume";
            muteKey = $"Setting_{name}_Mute";
            Muted = PlayerPrefs.GetInt(muteKey, 0) == 1;
            float saved = PlayerPrefs.GetFloat(Muted ? lastVolumeKey : volumeKey, defaultVolume);
            lastVolume = saved > MinVolume ? Mathf.Clamp01(saved) : defaultVolume;
        }

        public void SetVolume(float volume, bool forceMute)
        {
            if (volume > MinVolume) lastVolume = Mathf.Clamp01(volume);
            SetMuted(volume <= MinVolume, forceMute);
        }

        public void SetMuted(bool muted, bool forceMute)
        {
            Muted = muted;
            PlayerPrefs.SetFloat(volumeKey, Volume);
            PlayerPrefs.SetFloat(lastVolumeKey, lastVolume);
            PlayerPrefs.SetInt(muteKey, muted ? 1 : 0);
            PlayerPrefs.Save();
            Apply(forceMute);
        }

        public static void ClearSettings(string name)
        {
            PlayerPrefs.DeleteKey($"Setting_{name}_Volume");
            PlayerPrefs.DeleteKey($"Setting_Last_{name}_Volume");
            PlayerPrefs.DeleteKey($"Setting_{name}_Mute");
        }

        public void SetPaused(bool paused)
        {
            if (bus.isValid()) bus.setPaused(paused);
        }

        public void Apply(bool forceMute, bool pauseBus = false)
        {
            if (!bus.isValid())
            {
                try { bus = RuntimeManager.GetBus(busPath); }
                catch (System.Exception error)
                {
                    Debug.LogWarning($"[AudioManager] {busPath}: {error.Message}");
                    return;
                }
            }
            bus.setPaused(pauseBus);
            bus.setMute(Muted || forceMute);
            bus.setVolume(Volume * Trim);
        }
    }
}
