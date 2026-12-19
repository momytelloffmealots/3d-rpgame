using FMODUnity;
using Sydewa;
using UnityEngine;

/// <summary>
/// Bảng hiển thị thông số kỹ thuật âm thanh trực tiếp (Audio Telemetry HUD) để trình diễn trước hội đồng.
/// Bấm [F2] để bật/tắt bảng thông số (hiển thị số lượng nguồn âm, Real/Virtual Voices, Snapshot,
/// Reverb Zone, bề mặt bước chân, vận tốc tiếp đất, độ cản âm TV và chu kỳ nhạc Ngày/Đêm).
/// </summary>
public class AudioTelemetryHUD : MonoBehaviour
{
    [Header("=== CẤU HÌNH HIỂN THỊ ===")]
    public KeyCode toggleKey = KeyCode.F2;
    public bool showOnStart = false;
    [Range(0.2f, 2f)] public float refreshInterval = 0.5f;

    private bool isVisible;
    private float nextRefreshTime;

    private int totalUnitySources;
    private int activeUnitySources;
    private int totalFmodEmitters;
    private int totalReverbZones;
    private int fmodTotalChannels;
    private int fmodRealChannels;

    private FirstPersonHeadBob headBob;
    private FirstPersonCharacter fpsChar;
    private PlayerHealth playerHealth;
    private LightingManager lightingManager;
    private GUIStyle panelStyle;
    private GUIStyle headerStyle;
    private GUIStyle labelStyle;
    private GUIStyle hintStyle;
    private Texture2D panelBgTex;

    private void Awake()
    {
        isVisible = showOnStart;
    }

    private void OnDestroy()
    {
        if (panelBgTex != null) Destroy(panelBgTex);
    }

    private void Update()
    {
        if (Input.GetKeyDown(toggleKey))
        {
            isVisible = !isVisible;
            if (isVisible) nextRefreshTime = 0f;
        }

        if (!isVisible) return;

        if (Time.unscaledTime >= nextRefreshTime)
        {
            nextRefreshTime = Time.unscaledTime + refreshInterval;
            RefreshMetrics();
        }
    }

    private void RefreshMetrics()
    {
        if (headBob == null) headBob = FindAnyObjectByType<FirstPersonHeadBob>();
        if (fpsChar == null) fpsChar = FindAnyObjectByType<FirstPersonCharacter>();
        if (playerHealth == null) playerHealth = FindAnyObjectByType<PlayerHealth>();
        if (lightingManager == null) lightingManager = FindAnyObjectByType<LightingManager>();

        var sources = FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        totalUnitySources = sources.Length;
        activeUnitySources = 0;
        for (int i = 0; i < sources.Length; i++)
        {
            if (sources[i] != null && sources[i].isPlaying) activeUnitySources++;
        }

        totalFmodEmitters = FindObjectsByType<StudioEventEmitter>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        totalReverbZones = FindObjectsByType<AudioReverbZoneTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;

        if (RuntimeManager.IsInitialized)
        {
            // Total gồm cả kênh ảo. Lấy Total trừ Real để biết bao nhiêu kênh đang được mô phỏng.
            RuntimeManager.CoreSystem.getChannelsPlaying(out fmodTotalChannels, out fmodRealChannels);
        }
    }

    private void EnsureStyles()
    {
        if (panelStyle != null) return;

        panelBgTex = new Texture2D(1, 1);
        panelBgTex.SetPixel(0, 0, new Color(0.06f, 0.08f, 0.12f, 0.86f));
        panelBgTex.Apply();

        panelStyle = new GUIStyle(GUI.skin.box)
        {
            padding = new RectOffset(14, 14, 10, 10),
            normal = { background = panelBgTex }
        };

        headerStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            richText = true,
            normal = { textColor = new Color(0.35f, 0.88f, 1f) }
        };

        labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            richText = true,
            wordWrap = false,
            normal = { textColor = new Color(0.92f, 0.94f, 0.97f) }
        };

        hintStyle = new GUIStyle(GUI.skin.box)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleCenter,
            normal = { background = panelBgTex, textColor = new Color(0.75f, 0.88f, 1f) }
        };
    }

    private void OnGUI()
    {
        if (!GameFlowManager.IsPlaying && !GameFlowManager.IsPaused) return;
        EnsureStyles();

        const float width = 370f;
        const float margin = 14f;

        if (!isVisible)
        {
            GUI.Box(new Rect(Screen.width - 155f - margin, margin, 155f, 26f), $"[{toggleKey}] Audio Telemetry", hintStyle);
            return;
        }

        const float height = 365f;
        Rect rect = new Rect(Screen.width - width - margin, margin, width, height);
        GUILayout.BeginArea(rect, panelStyle);

        GUILayout.Label($"<b>AUDIO TELEMETRY HUD</b>  <color=#94A3B8>([{toggleKey}] Ẩn)</color>", headerStyle);
        GUILayout.Space(4);

        // 1. Nguồn âm & Voices
        int virtualVoices = Mathf.Max(0, fmodTotalChannels - fmodRealChannels);
        int totalSceneNodes = totalUnitySources + totalFmodEmitters;
        GUILayout.Label("<b>1. NGUỒN ÂM & VOICE VIRTUALIZATION</b>", headerStyle);
        GUILayout.Label($"• Nguồn 3D Scene: <b>{totalSceneNodes}</b> (AudioSource: {activeUnitySources}/{totalUnitySources} | FMOD: {totalFmodEmitters})", labelStyle);
        GUILayout.Label($"• FMOD Channels: <b>{fmodRealChannels} Real</b> / {fmodTotalChannels} Total (<color=#FBBF24>{virtualVoices} Virtual</color>)", labelStyle);
        GUILayout.Label($"• Vùng Reverb đã đặt: <b>{totalReverbZones}</b>", labelStyle);
        GUILayout.Space(4);

        // 2. Dynamic Mixing & Snapshots
        var snap = AudioSnapshotController.Instance;
        string pauseText = snap != null && snap.IsPaused ? "<color=#F87171>ON</color>" : "OFF";
        string lowHpText = snap != null && snap.IsHealthLow ? "<color=#F87171>ACTIVE</color>" : "OFF";
        string slowMoText = snap != null && snap.IsSlowMotion ? "<color=#34D399>ON (0.35x)</color>" : "OFF";
        string reverbZone = snap != null ? snap.ActiveReverbZoneName : "Ngoài trời (Dry)";

        GUILayout.Label("<b>2. DYNAMIC MIXING & SNAPSHOTS</b>", headerStyle);
        GUILayout.Label($"• Pause: {pauseText}  |  Health Low: {lowHpText}  |  Slow-Mo [Q]: {slowMoText}", labelStyle);
        GUILayout.Label($"• Reverb Zone: <color=#38BDF8>{reverbZone}</color>", labelStyle);
        GUILayout.Space(4);

        // 3. Nhân vật & Va chạm
        bool sprinting = fpsChar != null && fpsChar.IsSprinting;
        string moveMode = sprinting ? "<color=#34D399>CHẠY NHANH [CapsLock]</color>" : "ĐI BỘ";
        string surface = headBob != null ? headBob.CurrentSurfaceName : "Ground";
        float landSpd = headBob != null ? headBob.LastLandingSpeed : 0f;
        float landInt = headBob != null ? headBob.LastLandingIntensity * 100f : 0f;

        GUILayout.Label("<b>3. NHÂN VẬT & VA CHẠM VẬT LÝ</b>", headerStyle);
        GUILayout.Label($"• Di chuyển: {moveMode}  |  Bề mặt: <b>{surface}</b>", labelStyle);
        GUILayout.Label($"• Tiếp đất gần nhất: <b>{landSpd:F1} m/s</b> (Cường độ: <b>{landInt:F0}%</b>)", labelStyle);
        string damageReactionInfo = playerHealth != null && playerHealth.LastDamageReactionAmount > 0f
            ? $"−{playerHealth.LastDamageReactionAmount:0.##} HP"
            : "Chưa có";
        GUILayout.Label($"• Phản ứng sát thương: <b>{damageReactionInfo}</b>", labelStyle);
        GUILayout.Space(4);

        // 4. Thông số FMOD động
        var tv = TVController.Instance;
        string tvState = tv != null && tv.IsTVOn
            ? $"ON (Kênh {tv.CurrentChannelIndex + 1}, Vol {tv.CurrentVolume:P0})"
            : "OFF";
        float tvFilter = tv != null ? tv.CurrentFilter * 100f : 0f;
        float hours = lightingManager != null ? lightingManager.TimeOfDay : 0f;
        float hpPct = snap != null ? snap.HealthPercent : 100f;

        GUILayout.Label("<b>4. THAM SỐ FMOD THỜI GIAN THỰC</b>", headerStyle);
        GUILayout.Label($"• TV 3D: {tvState}  |  Occlusion Filter: <b>{tvFilter:F0}%</b>", labelStyle);
        GUILayout.Label($"• Nhạc Ngày/Đêm (hours): <b>{hours:F1}h</b>  |  Máu: <b>{hpPct:F0}%</b>", labelStyle);

        GUILayout.EndArea();
    }
}
