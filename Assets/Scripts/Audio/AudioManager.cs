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

    // Menu và các âm đang phát lắng nghe sự kiện này để cập nhật ngay khi người chơi chỉnh âm lượng.
    public event System.Action OnVolumeChanged;

    public float CurrentBgmVolume => bgm.Volume;
    public float CurrentSfxVolume => sfx.Volume;
    public bool IsBgmMuted => bgm.Muted;
    public bool IsSfxMuted => sfx.Muted;
    public bool IsInMainMenu => inMainMenu;

    // Dùng lại AudioManager hiện có. Nếu scene chưa có thì tạo và lấy mức mặc định từ menu.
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

    // Giữ một AudioManager duy nhất, khôi phục cài đặt BGM, SFX và các nhóm âm thanh.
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

    // Chuẩn bị listener và nguồn âm môi trường, sau đó áp dụng cài đặt lên scene.
    private void Start()
    {
        if (Instance != this) return;
        if (autoFixDuplicateAudioListeners) FixDuplicateAudioListeners();
        // Lưu âm lượng gốc một lần để mỗi lần kéo thanh trượt đều tính lại từ cùng một mức.
        foreach (var source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (source.clip != null && source.clip.name.EndsWith("www_tiengdong_com") &&
                source.GetComponent<Weapon>() == null)
                environmentSources[source] = source.volume;
        }
        ApplyAllVolumes();
    }

    // Bỏ trạng thái pause trên hai bus khi AudioManager hiện tại bị hủy.
    private void OnDestroy()
    {
        if (Instance == this)
        {
            if (bgm != null) bgm.SetPaused(false);
            if (sfx != null) sfx.SetPaused(false);
            Instance = null;
        }
    }

    // Lưu mức nhạc nền, cập nhật bus BGM và báo cho giao diện cùng các nguồn âm liên quan.
    public void SetBGMVolume(float volume)
    {
        bgm.SetVolume(volume, playerDead || inMainMenu);
        bgm.SetPaused(inMainMenu);
        OnVolumeChanged?.Invoke();
    }

    // Bật hoặc tắt tiếng nhạc nền, giữ mức cũ để khôi phục khi bỏ mute.
    public void SetBGMMuted(bool muted)
    {
        bgm.SetMuted(muted, playerDead || inMainMenu);
        bgm.SetPaused(inMainMenu);
        OnVolumeChanged?.Invoke();
    }

    // Lưu mức hiệu ứng chung rồi cập nhật cả bus FMOD và các AudioSource môi trường của Unity.
    public void SetSFXVolume(float volume)
    {
        sfx.SetVolume(volume, inMainMenu);
        sfx.SetPaused(inMainMenu);
        ApplyEnvironmentVolume();
        OnVolumeChanged?.Invoke();
    }

    // Bật hoặc tắt hiệu ứng chung cho cả bus FMOD và nguồn âm môi trường đã lưu.
    public void SetSFXMuted(bool muted)
    {
        sfx.SetMuted(muted, inMainMenu);
        sfx.SetPaused(inMainMenu);
        ApplyEnvironmentVolume();
        OnVolumeChanged?.Invoke();
    }

    // Khi chết, tạm tắt nhạc trong game. Khi hồi sinh, áp lại cài đặt nhạc của người chơi.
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

    // Áp lại âm lượng và trạng thái của cả hai bus, nguồn âm môi trường và các bên đang lắng nghe.
    public void ApplyAllVolumes()
    {
        // Nhạc trong game đi qua bus BGM. Trim là hệ số riêng của nhóm GameMusic.
        bgm.Trim = CategoryGain(AudioCategory.GameMusic);
        bgm.Apply(playerDead || inMainMenu, inMainMenu);
        sfx.Apply(inMainMenu, inMainMenu);
        ApplyEnvironmentVolume();
        OnVolumeChanged?.Invoke();
    }

    // Đọc mức đã lưu của nhóm, kể cả khi nhóm đang bị mute.
    public float GetCategoryVolume(AudioCategory category) => categories[category].volume;
    // Đọc trạng thái mute riêng của một nhóm, ví dụ nhóm Vỏ đạn.
    public bool IsCategoryMuted(AudioCategory category) => categories[category].muted;

    // Kéo về 0 sẽ mute nhóm. Kéo lên trên 0 sẽ lưu mức mới và bỏ mute.
    public void SetCategoryVolume(AudioCategory category, float volume)
    {
        if (volume <= 0f) SetCategoryMuted(category, true);
        else SaveCategory(category, Mathf.Clamp01(volume), false);
    }

    // Đổi trạng thái mute của nhóm và giữ lại mức âm lượng đã lưu.
    public void SetCategoryMuted(AudioCategory category, bool muted) =>
        SaveCategory(category, GetCategoryVolume(category), muted);

    // FMOD đã áp dụng mức SFX ở bus chung, nên mỗi event chỉ cần nhân thêm mức của nhóm.
    public static float CategoryGain(AudioCategory category)
    {
        if (Instance == null) return 1f;
        var setting = Instance.categories[category];
        return setting.muted ? 0f : setting.volume;
    }

    // AudioSource của Unity đi ngoài bus FMOD. Ví dụ SFX 80% và nhóm súng 50% cho hệ số 0,4.
    public static float UnitySfxGain(AudioCategory category)
    {
        var audio = Instance;
        if (audio == null) return 1f;
        return audio.IsSfxMuted ? 0f : audio.CurrentSfxVolume * CategoryGain(category);
    }

    // Gửi tín hiệu sang FMOD để hạ nhạc nền tạm thời khi một hiệu ứng Unity đang phát.
    public static void KeyBgmFromUnity(float gain, bool sustained = false)
    {
        var audio = Instance;
        if (audio == null || audio.inMainMenu || audio.IsSfxMuted || gain <= 0.001f) return;

        // Tiếng Unity gửi tín hiệu vào bộ nén của FMOD để nhạc nền nhỏ đi tạm thời (ducking).
        // The key event is silent at the output. Its signal reaches the BGM compressor before the fader.
        // Giới hạn các tín hiệu ngắn theo thời gian thực để loạt đạn liên tục không kích hoạt quá dày.
        if (!sustained && Time.unscaledTime < audio.nextShortDuckKey) return;
        string path = sustained ? "event:/Mix Control/Duck Result" : "event:/Mix Control/Duck Short";
        if (RuntimeManager.StudioSystem.getEvent(path, out var description) != FMOD.RESULT.OK ||
            description.createInstance(out var key) != FMOD.RESULT.OK) return;

        if (!sustained) audio.nextShortDuckKey = Time.unscaledTime + 0.12f;
        key.setVolume(Mathf.Clamp01(gain));
        // Event này gửi tín hiệu cho bộ nén BGM để hạ nhạc nền. Bản thân tín hiệu không phát ra loa.
        key.start();
        key.release();
    }

    // Phát một FMOD event với mức của nhóm âm thanh và vị trí lấy từ GameObject truyền vào.
    public static void PlayFmod(EventReference sound, AudioCategory category, GameObject host, bool attach = false)
    {
        float gain = CategoryGain(category);
        if (sound.IsNull || gain <= 0f) return;
        var instance = RuntimeManager.CreateInstance(sound);
        // Mặc định âm phát tại vị trí ban đầu. Bật attach để nguồn âm đi theo vật đang chuyển động.
        instance.set3DAttributes(RuntimeUtils.To3DAttributes(host));
        if (attach) RuntimeManager.AttachInstanceToGameObject(instance, host);
        instance.setVolume(gain);
        // Điểm phát FMOD dùng chung cho các lời gọi PlayFmod, chẳng hạn remote và cửa cuốn.
        instance.start();
        // Sau start, release cho phép FMOD tự thu hồi instance khi âm phát xong.
        instance.release();
    }

    // Tính lại âm lượng từng nguồn môi trường từ mức gốc nhân với hệ số Environment.
    private void ApplyEnvironmentVolume()
    {
        float gain = UnitySfxGain(AudioCategory.Environment);
        foreach (var (source, baseVolume) in environmentSources)
            if (source != null) source.volume = baseVolume * gain;
    }

    // Đọc âm lượng và mute đã lưu của từng nhóm từ PlayerPrefs khi vào game.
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

    // Cập nhật nhóm trong bộ nhớ, lưu vào PlayerPrefs và áp dụng ngay.
    private void SaveCategory(AudioCategory category, float volume, bool muted)
    {
        categories[category] = (volume, muted);
        string key = CategoryKey(category);
        PlayerPrefs.SetFloat(key, volume);
        PlayerPrefs.SetInt(key + "_Mute", muted ? 1 : 0);
        PlayerPrefs.Save();
        ApplyAllVolumes();
    }

    // Tạo khóa PlayerPrefs từ tên nhóm. Cờ mute dùng cùng khóa với hậu tố _Mute.
    private static string CategoryKey(AudioCategory category) => $"Setting_Audio_{category}";

    // Xóa cài đặt đã lưu. Trong Play Mode, nạp lại mức mặc định và áp dụng ngay.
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

    // Xóa cài đặt BGM, SFX và từng nhóm âm thanh khỏi PlayerPrefs.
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

    // Giữ một AudioListener Unity đang bật, ưu tiên listener của camera chính.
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

        // Khôi phục cài đặt cho một bus từ PlayerPrefs, dùng mức mặc định khi chưa có giá trị lưu.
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

        // Lưu mức dương gần nhất. Kéo về gần 0 sẽ mute để có thể khôi phục mức đó về sau.
        public void SetVolume(float volume, bool forceMute)
        {
            if (volume > MinVolume) lastVolume = Mathf.Clamp01(volume);
            SetMuted(volume <= MinVolume, forceMute);
        }

        // Lưu trạng thái mute, giữ lại âm lượng trước khi mute rồi cập nhật bus.
        public void SetMuted(bool muted, bool forceMute)
        {
            Muted = muted;
            PlayerPrefs.SetFloat(volumeKey, Volume);
            // Giữ lại mức âm gần nhất để khi bỏ mute có thể khôi phục đúng mức trước đó.
            PlayerPrefs.SetFloat(lastVolumeKey, lastVolume);
            PlayerPrefs.SetInt(muteKey, muted ? 1 : 0);
            PlayerPrefs.Save();
            Apply(forceMute);
        }

        // Xóa các khóa âm lượng và mute đã lưu của một bus.
        public static void ClearSettings(string name)
        {
            PlayerPrefs.DeleteKey($"Setting_{name}_Volume");
            PlayerPrefs.DeleteKey($"Setting_Last_{name}_Volume");
            PlayerPrefs.DeleteKey($"Setting_{name}_Mute");
        }

        // Tạm dừng hoặc tiếp tục bus nếu FMOD đã cấp handle hợp lệ.
        public void SetPaused(bool paused)
        {
            if (bus.isValid()) bus.setPaused(paused);
        }

        // Lấy handle bus khi cần, sau đó áp pause, mute và âm lượng đã nhân với Trim.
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
            // Pause dừng tiến trình phát. Mute chỉ tắt đầu ra và forceMute chỉ áp dụng cho trạng thái game hiện tại.
            bus.setPaused(pauseBus);
            bus.setMute(Muted || forceMute);
            bus.setVolume(Volume * Trim);
        }
    }
}
