using UnityEngine;
using FMODUnity;
using FMOD.Studio;
using System.Collections;

public class TVController : MonoBehaviour
{
    public static TVController Instance { get; private set; }

    [Header("Mục tiêu TV")]
    [SerializeField, Min(0.1f)] private float interactDistance = 4f;
    public bool CanInteract => playerTransform != null &&
        (playerTransform.position - transform.position).sqrMagnitude <= interactDistance * interactDistance;

    public GameObject destroyExplosionPrefab;

    [Header("FMOD Settings")]
    public EventReference tvEvent;
    private EventInstance tvInstance;

    [Header("Cấu hình số đếm (Đã khớp với FMOD)")]
    public int maxChannelIndex = 2;
    public int shutdownIndex = 3;
    public int noiseIndex = 4;
    public float noiseDuration = 0.25f;

    [Header("Audio Occlusion (Hệ thống cản âm)")]
    public Transform playerTransform; // Kéo Main Camera hoặc Player vào đây
    public LayerMask obstacleLayer;   // Chọn Layer của Tường / Vật cản
    public float filterTransitionSpeed = 8f; // Tốc độ làm mượt tiếng (càng cao đổi càng nhanh)

    [Header("Nhịp Timer đếm ngược")]
    public float timerStartInterval = 4.0f;
    public float timerMidInterval = 1.2f;
    public float timerUrgentInterval = 0.45f;
    public float timerCriticalInterval = 0.14f;
    public float timerCriticalMaxPitch = 1.32f;

    private int currentChannelIndex = 0;
    private float currentVolume = 1f;
    private bool isTVOn = false;
    private Coroutine switchRoutine;

    // Biến dùng để làm mượt âm thanh
    private float currentFilter = 0f;

    public bool IsTVOn => isTVOn;
    public float CurrentFilter => currentFilter;
    public int CurrentChannelIndex => currentChannelIndex;
    public float CurrentVolume => currentVolume;

    private AudioSource tickSource;
    private AudioManager audioManager;
    private AudioClip tickClip;
    private float nextTickAt = 5f;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        // 1. Tự động tìm Player nếu chưa gán
        if (playerTransform == null)
        {
            PlayerHealth ph = Object.FindAnyObjectByType<PlayerHealth>();
            if (ph != null) playerTransform = ph.transform;
            else if (Camera.main != null) playerTransform = Camera.main.transform;
        }

        EnsureColliderExists();
        tickSource = gameObject.AddComponent<AudioSource>();
        tickSource.playOnAwake = false;
        tickSource.spatialBlend = 1f;
        tickSource.rolloffMode = AudioRolloffMode.Linear;
        tickSource.minDistance = 2f;
        tickSource.maxDistance = 100f;
        tickSource.dopplerLevel = 0f;
        tickClip = CreateTickClip();

        if (!tvEvent.IsNull)
        {
            tvInstance = RuntimeManager.CreateInstance(tvEvent);
            RuntimeManager.AttachInstanceToGameObject(tvInstance, gameObject, GetComponent<Rigidbody>());
            UpdateTVState(shutdownIndex);
            audioManager = AudioManager.GetOrCreate();
            audioManager.OnVolumeChanged += ApplyCategoryVolume;
            ApplyCategoryVolume();
        }
    }

    private void EnsureColliderExists()
    {
        if (GetComponentInChildren<Collider>() != null) return;
        var renderer = GetComponentInChildren<Renderer>();
        if (renderer == null)
        {
            gameObject.AddComponent<BoxCollider>().size = new Vector3(1.5f, 1f, 0.3f);
            return;
        }

        var collider = renderer.gameObject.AddComponent<BoxCollider>();
        collider.center = renderer.localBounds.center;
        collider.size = renderer.localBounds.size;
    }

    void Update()
    {
        var flow = GameFlowManager.Instance;
        if (flow != null && flow.IsRunActive)
        {
            float interval = ComputeTimerInterval(flow.SecondsLeft);
            nextTickAt = Mathf.Min(nextTickAt, flow.RunElapsedTime + interval);
            if (flow.RunElapsedTime >= nextTickAt)
            {
                float baseVol = AudioManager.UnitySfxGain(AudioCategory.Television);
                float urgency = Mathf.InverseLerp(20f, 0f, flow.SecondsLeft);
                tickSource.pitch = Mathf.Lerp(1f, timerCriticalMaxPitch, urgency);
                tickSource.PlayOneShot(tickClip, baseVol * Mathf.Lerp(1f, 1.35f, urgency));
                if (CanInteract)
                    AudioManager.KeyBgmFromUnity(baseVol * 0.65f);
                nextTickAt = flow.RunElapsedTime + interval;
            }
        }

        // Công nghệ 3 - Audio Occlusion: Chỉ bắn tia kiểm tra vật cản khi TV đang bật
        if (isTVOn && playerTransform != null && tvInstance.isValid())
        {
            CheckOcclusion();
        }
    }

    public float ComputeTimerInterval(float secondsLeft)
    {
        if (secondsLeft > 60f)
        {
            return Mathf.Lerp(timerMidInterval, timerStartInterval, Mathf.InverseLerp(60f, GameFlowManager.RunDuration, secondsLeft));
        }
        if (secondsLeft > 20f)
        {
            return Mathf.Lerp(timerUrgentInterval, timerMidInterval, Mathf.InverseLerp(20f, 60f, secondsLeft));
        }
        float urgentT = Mathf.Pow(Mathf.InverseLerp(0f, 20f, secondsLeft), 1.35f);
        return Mathf.Lerp(timerCriticalInterval, timerUrgentInterval, urgentT);
    }

    // Two short pulses make the timer distinguishable from TV channels and footsteps.
    private static AudioClip CreateTickClip()
    {
        const int rate = 24000;
        const int pulseSpacing = 2400;
        var samples = new float[pulseSpacing * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            float t = (i % pulseSpacing) / (float)rate;
            float envelope = Mathf.Min(t * 800f, 1f) * Mathf.Exp(-85f * t);
            samples[i] = 0.7f * envelope * Mathf.Sin(2f * Mathf.PI * 1450f * t);
        }
        var clip = AudioClip.Create("TV timer", samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    public void Explode()
    {
        if (destroyExplosionPrefab != null)
            Instantiate(destroyExplosionPrefab, transform.position, transform.rotation);
        if (tvInstance.isValid()) tvInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
        gameObject.SetActive(false);
    }

    // ==========================================
    // CÁC HÀM ĐIỀU KHIỂN BẰNG REMOTE & CẢN ÂM (OCCLUSION)
    // ==========================================

    /// <summary>
    /// Công nghệ Cản âm (Audio Occlusion):
    /// Bắn tia Linecast từ TV đến Player. Nếu vướng tường (obstacleLayer) thì kéo Parameter "Filter" lên 1
    /// để FMOD kích hoạt bộ lọc làm đục tiếng (Lowpass) và làm mượt chuyển tiếp bằng Mathf.Lerp.
    /// </summary>
    private void CheckOcclusion()
    {
        float targetFilter = Physics.Linecast(transform.position, playerTransform.position, obstacleLayer) ? 1f : 0f;

        if (Mathf.Abs(currentFilter - targetFilter) > 0.01f)
        {
            currentFilter = Mathf.Lerp(currentFilter, targetFilter, Time.deltaTime * filterTransitionSpeed);
            tvInstance.setParameterByName("Filter", currentFilter);
        }
    }

    public void NextChannel()
    {
        if (!isTVOn) return;
        currentChannelIndex++;
        if (currentChannelIndex > maxChannelIndex) currentChannelIndex = 0;

        if (switchRoutine != null) StopCoroutine(switchRoutine);
        switchRoutine = StartCoroutine(SwitchWithNoise());
    }

    public void TogglePower()
    {
        isTVOn = !isTVOn;
        if (switchRoutine != null) StopCoroutine(switchRoutine);

        if (isTVOn)
        {
            if (tvInstance.isValid()) tvInstance.start();
            switchRoutine = StartCoroutine(SwitchWithNoise());
        }
        else
        {
            UpdateTVState(shutdownIndex);
        }
    }

    public void ChangeVolume(float amount)
    {
        if (!isTVOn) return;
        currentVolume = Mathf.Clamp(currentVolume + amount, 0f, 1f);
        if (tvInstance.isValid()) tvInstance.setParameterByName("Volume", currentVolume);
    }

    private IEnumerator SwitchWithNoise()
    {
        UpdateTVState(noiseIndex);
        yield return new WaitForSeconds(noiseDuration);
        UpdateTVState(currentChannelIndex);
    }

    /// <summary>
    /// Công nghệ 2 - Dynamic FMOD Parameters: Thay đổi kênh ("Chanel") và âm lượng ("Volume") trực tiếp trên Event đang chạy.
    /// </summary>
    private void UpdateTVState(int targetIndex)
    {
        if (!tvInstance.isValid()) return;
        tvInstance.setParameterByName("Chanel", targetIndex);
        tvInstance.setParameterByName("Volume", currentVolume);
    }

    void OnDestroy()
    {
        if (audioManager != null) audioManager.OnVolumeChanged -= ApplyCategoryVolume;
        if (Instance == this) Instance = null;
        if (tickClip != null) Destroy(tickClip);
        if (tvInstance.isValid())
        {
            tvInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
            tvInstance.release();
        }
    }

    private void ApplyCategoryVolume()
    {
        if (tvInstance.isValid())
            tvInstance.setVolume(audioManager != null && audioManager.IsSfxMuted
                ? 0f : AudioManager.CategoryGain(AudioCategory.Television));
    }
}
