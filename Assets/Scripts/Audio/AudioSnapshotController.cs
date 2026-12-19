using System.Collections.Generic;
using UnityEngine;
using FMODUnity;
using FMOD.Studio;

/// <summary>
/// Điều khiển Mixing động (Dynamic Mixing) thông qua Snapshot & Persistent Event trong FMOD Studio:
/// 1. snapshot:/Pause             -> Giảm nhỏ âm thanh nền & hiệu ứng khi mở Pause Menu.
/// 2. event:/Character/Health     -> Event liên tục tự bật tim đập + snapshot "Health Low" khi máu < 25%.
/// 3. snapshot:/Slow-Motion       -> Làm chậm thời gian & hạ pitch/tần số toàn bộ âm thanh khi bấm [Q].
/// 4. snapshot:/Reverb/...        -> Bật độ vang không gian tự động khi đi vào AudioReverbZoneTrigger.
/// </summary>
public class AudioSnapshotController : MonoBehaviour
{
    public static AudioSnapshotController Instance { get; private set; }

    [Header("=== ĐƯỜNG DẪN FMOD SNAPSHOT & EVENT ===")]
    public string pauseSnapshotPath = "snapshot:/Pause";
    public string healthEventPath = "event:/Character/Health";
    public string slowMotionSnapshotPath = "snapshot:/Slow-Motion";

    [Header("=== TÙY CHỌN ===")]
    [Tooltip("Tự động phát tiếng nhịp tim & làm đục âm thanh khi máu nhân vật xuống dưới 25%")]
    public bool enableHealthHeartbeat = true;
    [Range(0.5f, 5f)] public float heartbeatVolume = 3.5f;
    [Range(1f, 1.6f)] public float heartbeatMaxPitch = 1.25f;

    [Header("=== SLOW-MOTION DYNAMIC MIXING [Q] ===")]
    public bool enableSlowMotionKey = true;
    public KeyCode slowMotionKey = KeyCode.Q;
    [Range(0.15f, 0.8f)] public float slowMotionTimeScale = 0.35f;

    private EventInstance pauseSnapshot;
    private EventInstance healthInstance;
    private EventInstance slowMotionSnapshot;
    private EventInstance activeReverbSnapshot;

    private bool isPaused;
    private bool isSlowMotion;
    private float healthPercent = 100f;
    private float heartbeatGain;
    private AudioManager audioManager;
    private string activeReverbPath;
    private readonly List<AudioReverbZoneTrigger> activeReverbZones = new();

    public bool IsPaused => isPaused;
    public bool IsSlowMotion => isSlowMotion;
    public float HealthPercent => healthPercent;
    public bool IsHealthLow => healthPercent < 25f && healthPercent > 0f;
    public string ActiveReverbZoneName => activeReverbZones.Count > 0
        ? activeReverbZones[activeReverbZones.Count - 1].zoneName
        : "Ngoài trời (Dry)";
    public string ActiveReverbSnapshotPath => string.IsNullOrEmpty(activeReverbPath) ? "None" : activeReverbPath;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        // Khởi tạo Persistent Event theo dõi máu (trong FMOD, Health < 25 sẽ tự kích hoạt Heartbeat + Health Low snapshot)
        if (enableHealthHeartbeat && !string.IsNullOrEmpty(healthEventPath))
        {
            try
            {
                // Giữ một event nhịp tim chạy xuyên suốt để cập nhật tham số Health mỗi lần máu thay đổi.
                healthInstance = RuntimeManager.CreateInstance(healthEventPath);
                heartbeatGain = heartbeatVolume;
                audioManager = AudioManager.GetOrCreate();
                audioManager.OnVolumeChanged += ApplyHeartbeatVolume;
                ApplyHeartbeatVolume();
                healthInstance.setParameterByName("Health", healthPercent);
                // FMOD chạy event Health ở nền. Tham số Health quyết định lúc nào nghe thấy nhịp tim.
                healthInstance.start();
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[AudioSnapshotController] Không khởi tạo được '{healthEventPath}': {e.Message}");
            }
        }
    }

    private void Update()
    {
        if (enableSlowMotionKey && GameFlowManager.IsPlaying && Input.GetKeyDown(slowMotionKey))
        {
            // Phím slow motion gọi chuyển trạng thái, từ đó bật hoặc tắt snapshot Slow-Motion.
            ToggleSlowMotion();
        }
    }

    /// <summary>
    /// Bật/tắt trạng thái âm thanh khi mở Pause Menu.
    /// </summary>
    public void SetPaused(bool paused)
    {
        if (isPaused == paused) return;
        isPaused = paused;
        SetSnapshotActive(ref pauseSnapshot, pauseSnapshotPath, paused);
    }

    public void ToggleSlowMotion()
    {
        SetSlowMotion(!isSlowMotion);
    }

    /// <summary>
    /// Bật/tắt Slow-Motion đồng bộ giữa Time.timeScale và FMOD snapshot:/Slow-Motion.
    /// </summary>
    public void SetSlowMotion(bool active)
    {
        if (isSlowMotion == active) return;
        isSlowMotion = active;
        SetSnapshotActive(ref slowMotionSnapshot, slowMotionSnapshotPath, active);

        if (GameFlowManager.IsPlaying)
        {
            Time.timeScale = active ? slowMotionTimeScale : 1f;
            Time.fixedDeltaTime = 0.02f * Time.timeScale;
        }
        else if (!active)
        {
            Time.fixedDeltaTime = 0.02f;
        }
    }

    /// <summary>
    /// Đăng ký khi người chơi bước vào vùng Reverb Zone.
    /// </summary>
    public void EnterReverbZone(AudioReverbZoneTrigger zone)
    {
        if (zone == null) return;
        if (!activeReverbZones.Contains(zone))
        {
            activeReverbZones.Add(zone);
        }
        RefreshReverbSnapshot();
    }

    /// <summary>
    /// Hủy đăng ký khi người chơi rời khỏi vùng Reverb Zone (hỗ trợ lồng nhau bằng stack).
    /// </summary>
    public void ExitReverbZone(AudioReverbZoneTrigger zone)
    {
        if (zone == null) return;
        if (activeReverbZones.Remove(zone))
        {
            RefreshReverbSnapshot();
        }
    }

    // Khi các vùng vang chồng lên nhau, ưu tiên vùng vào sau cùng. Rời vùng đó sẽ trở lại vùng trước.
    private void RefreshReverbSnapshot()
    {
        string targetPath = activeReverbZones.Count > 0
            ? activeReverbZones[activeReverbZones.Count - 1].SnapshotPath
            : null;

        if (targetPath == activeReverbPath) return;

        ReleaseInstance(ref activeReverbSnapshot, FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
        activeReverbPath = targetPath;

        if (!string.IsNullOrEmpty(targetPath))
        {
            SetSnapshotActive(ref activeReverbSnapshot, targetPath, true);
        }
    }

    /// <summary>
    /// Cập nhật % máu cho FMOD Event "event:/Character/Health".
    /// Khi máu dưới 25% và chưa chết, FMOD tự động phát nhịp tim + lọc âm "Health Low".
    /// </summary>
    public void UpdatePlayerHealth(float currentHealth, float maxHealth, bool isDead)
    {
        // Khi nhân vật đã tử trận, trả tham số Health về 100 để tắt tiếng nhịp tim
        healthPercent = isDead
            ? 100f
            : Mathf.Clamp((currentHealth / Mathf.Max(1f, maxHealth)) * 100f, 0f, 100f);

        if (healthInstance.isValid())
        {
            float lowSeverity = (!isDead && healthPercent < 25f)
                ? Mathf.Clamp01(1f - (healthPercent / 25f))
                : 0f;
            heartbeatGain = Mathf.Lerp(heartbeatVolume * 0.85f, heartbeatVolume, lowSeverity);
            ApplyHeartbeatVolume();
            healthInstance.setPitch(Mathf.Lerp(1f, heartbeatMaxPitch, lowSeverity));
            healthInstance.setParameterByName("Health", healthPercent);
        }
    }

    private void ApplyHeartbeatVolume()
    {
        if (healthInstance.isValid())
            healthInstance.setVolume(heartbeatGain * AudioManager.CategoryGain(AudioCategory.Player));
    }

    private void SetSnapshotActive(ref EventInstance instance, string snapshotPath, bool active)
    {
        if (string.IsNullOrEmpty(snapshotPath)) return;

        if (active)
        {
            if (instance.isValid()) return;
            try
            {
                instance = RuntimeManager.CreateInstance(snapshotPath);
                // Lệnh FMOD kích hoạt snapshot đã chọn. Nhánh tắt bên dưới dừng và giải phóng instance.
                instance.start();
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[AudioSnapshotController] Không bật được '{snapshotPath}': {e.Message}");
            }
        }
        else
        {
            ReleaseInstance(ref instance, FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
        }
    }

    // Dừng hiệu ứng, trả instance cho FMOD rồi xóa handle để lần bật tiếp theo tạo instance mới.
    private void ReleaseInstance(ref EventInstance instance, FMOD.Studio.STOP_MODE stopMode)
    {
        if (!instance.isValid()) return;
        instance.stop(stopMode);
        instance.release();
        instance.clearHandle();
    }

    private void OnDestroy()
    {
        if (audioManager != null) audioManager.OnVolumeChanged -= ApplyHeartbeatVolume;
        ReleaseInstance(ref pauseSnapshot, FMOD.Studio.STOP_MODE.IMMEDIATE);
        ReleaseInstance(ref healthInstance, FMOD.Studio.STOP_MODE.IMMEDIATE);
        ReleaseInstance(ref slowMotionSnapshot, FMOD.Studio.STOP_MODE.IMMEDIATE);
        ReleaseInstance(ref activeReverbSnapshot, FMOD.Studio.STOP_MODE.IMMEDIATE);
        activeReverbZones.Clear();
        Time.fixedDeltaTime = 0.02f;

        if (Instance == this) Instance = null;
    }
}
