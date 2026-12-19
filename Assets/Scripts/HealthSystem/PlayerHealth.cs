using System;
using System.Collections;
using UnityEngine;
using FMODUnity;
using HealthSystem;

/// <summary>
/// Hệ thống máu của người chơi (Player Health).
/// Kế thừa từ Health để tương thích hoàn toàn với Easy Weapons (Weapon, Projectile, Explosion).
/// Hỗ trợ: FMOD Sound (Hurt/Die), Fallback Audio, Death Camera, Respawn, Debug hotkeys.
/// </summary>
public class PlayerHealth : Health
{
    [Header("=== FMOD AUDIO (PLACEHOLDERS) ===")]
    [Tooltip("Kéo FMOD Event cho Hurt Sound vào đây (ví dụ: event:/Character/Player Hurt)")]
    public EventReference hurtSoundFMOD;

    [Tooltip("Kéo FMOD Event cho Die Sound vào đây (ví dụ: event:/Character/Player Die)")]
    public EventReference dieSoundFMOD;

    [Header("=== UNITY AUDIO FALLBACK ===")]
    [Tooltip("AudioClip phát dự phòng nếu chưa gán FMOD Event")]
    public AudioClip hurtSoundFallback;
    [Tooltip("AudioClip phát dự phòng nếu chưa gán FMOD Event")]
    public AudioClip dieSoundFallback;
    [Tooltip("Cooldown giữa các lần phát hurt sound (tránh spam khi trúng đòn liên tục)")]
    public float hurtSoundCooldown = 0.15f;

    [Header("=== EXPLOSION DAMAGE AUDIO (3 MỨC THEO MÁU MẤT) ===")]
    public float mediumExplosionDamageThreshold = 20f;
    public float heavyExplosionDamageThreshold = 50f;
    public AudioClip explosionHitLightClip;
    public AudioClip explosionHitMediumClip;
    public AudioClip explosionHitHeavyClip;
    [Range(0f, 1.5f)] public float explosionDamageAudioVolume = 1.15f;

    [Header("=== BACKGROUND MUSIC CONTROL ===")]
    [Tooltip("Tắt BGM sau tiếng tử trận và bật lại khi hồi sinh")]
    public bool stopBGMOnDeath = true;

    [Header("=== RESPAWN & SETTINGS ===")]
    [Tooltip("Điểm hồi sinh khi chết (để trống sẽ dùng vị trí xuất phát ban đầu)")]
    public Transform respawnPoint;

    [Header("=== DEBUG / TEST HOTKEYS ===")]
    [Tooltip("Bật các phím test nhanh: H (mất máu), J (hồi máu), K (tự sát)")]
    public bool enableDebugKeys = true;

    // Events
    public event Action<float, float> OnHealthChanged;            // current, max
    public event Action<float, DamageSource> OnDamageTaken;       // damage, source
    public event Action<float> OnHeal;                            // amount
    public event Action OnDeathEvent;
    public event Action OnRespawnEvent;

    // Internal references
    private AudioSource audioSource;
    private AudioSource explosionReactionSource;
    private AudioClip runtimeExpLight;
    private AudioClip runtimeExpMedium;
    private AudioClip runtimeExpHeavy;
    private readonly System.Collections.Generic.List<Behaviour> suspendedControls = new();
    private Transform cameraTransform;

    private Vector3 initialSpawnPosition;
    private Quaternion initialSpawnRotation;
    private Vector3 cameraInitialLocalPos;
    private Quaternion cameraInitialLocalRot;

    public float LastDamageIntensity { get; private set; }
    public string LastExplosionTier { get; private set; } = "None";
    public float LastExplosionDamage { get; private set; }
    private float lastHurtSoundTime = -1f;
    private Coroutine deathCameraCoroutine;
    private Coroutine explosionVoiceCoroutine;
    private Coroutine stopMusicCoroutine;
    private const float ExplosionVoiceDelay = 0.25f;

    public override void Start()
    {
        base.Start();

        // Ghi nhận vị trí xuất phát
        initialSpawnPosition = transform.position;
        initialSpawnRotation = transform.rotation;

        Camera cam = GetComponentInChildren<Camera>();
        if (cam != null)
        {
            cameraTransform = cam.transform;
            cameraInitialLocalPos = cameraTransform.localPosition;
            cameraInitialLocalRot = cameraTransform.localRotation;
        }

        // Đảm bảo có AudioSource dự phòng
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f; // 2D cho âm thanh của chính người chơi
        }

        SetupExplosionAudio();

        // Báo cho UI lượng máu ban đầu & đồng bộ FMOD Health Snapshot
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        AudioSnapshotController.Instance?.UpdatePlayerHealth(currentHealth, maxHealth, dead);
    }

    private void Update()
    {
        if (GameFlowManager.Instance != null)
        {
            if (!GameFlowManager.IsPlaying) return;
        }
        else
        {
            if (PlayerHUD.HasWon) return;

            if (dead)
            {
                if (Input.GetKeyDown(KeyCode.R)) Respawn();
                return;
            }
        }

        if (dead) return;
        if (!enableDebugKeys) return;
        if (Input.GetKeyDown(KeyCode.H)) TakeDamage(15f);
        if (Input.GetKeyDown(KeyCode.J)) Heal(25f);
        if (Input.GetKeyDown(KeyCode.K)) TakeDamage(currentHealth);
    }

    /// <summary>
    /// Nhận gọi từ Easy Weapons (Weapon, Projectile, Explosion) qua SendMessageUpwards("ChangeHealth", amount)
    /// </summary>
    public override void ChangeHealth(float amount)
    {
        if (amount < 0)
        {
            TakeDamage(-amount, DamageSource.Generic);
        }
        else if (amount > 0)
        {
            Heal(amount);
        }
    }

    /// <summary>
    /// Gây sát thương cho người chơi theo nguồn chỉ định và cường độ va chạm (0..1)
    /// </summary>
    public void TakeDamage(float damage, DamageSource source = DamageSource.Generic, float impactIntensity = 0.5f)
    {
        if (dead || PlayerHUD.HasWon || !GameFlowManager.IsPlaying || damage <= 0) return;

        if (source == DamageSource.Explosion)
        {
            impactIntensity = Mathf.Clamp01(damage / Mathf.Max(1f, maxHealth));
        }
        else
        {
            impactIntensity = Mathf.Clamp01(impactIntensity);
        }

        LastDamageIntensity = impactIntensity;
        currentHealth = Mathf.Clamp(currentHealth - damage, 0f, maxHealth);

        Debug.Log($"[PlayerHealth] Người chơi nhận {damage:F1} sát thương từ [{source}] (cường độ {impactIntensity:P0}). Còn lại: {currentHealth:F1}/{maxHealth:F1} HP");

        // Gọi sự kiện & cập nhật FMOD Health (nếu < 25% sẽ tự bật nhịp tim + Health Low snapshot)
        OnDamageTaken?.Invoke(damage, source);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        AudioSnapshotController.Instance?.UpdatePlayerHealth(currentHealth, maxHealth, currentHealth <= 0 && canDie);

        if (source == DamageSource.Explosion)
        {
            PlayExplosionDamageSound(damage);
        }

        if (currentHealth <= 0 && canDie)
        {
            Die(source == DamageSource.Explosion);
        }
        else if (source == DamageSource.Explosion)
        {
            QueueExplosionVoice(false, impactIntensity);
        }
        else
        {
            PlayHurtSound(impactIntensity);
        }
    }

    /// <summary>
    /// Hồi máu cho người chơi
    /// </summary>
    public void Heal(float amount)
    {
        if (dead || amount <= 0) return;

        currentHealth = Mathf.Min(currentHealth + amount, maxHealth);

        Debug.Log($"[PlayerHealth] Hồi {amount:F1} máu. Máu hiện tại: {currentHealth:F1}/{maxHealth:F1} HP");

        OnHeal?.Invoke(amount);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        AudioSnapshotController.Instance?.UpdatePlayerHealth(currentHealth, maxHealth, dead);
    }

    /// <summary>
    /// Xử lý người chơi tử trận
    /// </summary>
    public override void Die() => Die(false);

    private void Die(bool fromExplosion)
    {
        if (dead) return;
        if (GameFlowManager.Instance != null)
        {
            GameFlowManager.Instance.NotifyPlayerDied();
        }
        dead = true;

        Debug.Log("[PlayerHealth] Người chơi ĐÃ TỬ TRẬN!");

        // Phát âm thanh khi chết & tắt nhịp tim Low-Health
        if (fromExplosion) QueueExplosionVoice(true);
        else PlayDieSound();
        AudioSnapshotController.Instance?.UpdatePlayerHealth(currentHealth, maxHealth, true);

        if (GameFlowManager.Instance == null)
        {
            SuspendControls();
        }

        // Dừng quán tính Rigidbody
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null && !rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        // Mở khóa chuột
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Hiệu ứng ngã gục camera
        if (deathCameraCoroutine != null) StopCoroutine(deathCameraCoroutine);
        deathCameraCoroutine = StartCoroutine(AnimateDeathCamera());

        // Kích hoạt sự kiện chết
        OnDeathEvent?.Invoke();

        // Keep the music under the death cue before applying the configured stop.
        if (stopBGMOnDeath)
        {
            stopMusicCoroutine = StartCoroutine(StopMusicAfterDeathCue());
        }
    }

    public void SuspendControls()
    {
        // Chỉ khôi phục các script đang bật trước khi chết.
        foreach (var control in GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (control == null || !control.enabled) continue;
            if (control is FirstPersonCharacter || control is MouseRotator || control is WeaponSystem ||
                control is Weapon || control is TVRemote || control is FirstPersonHeadBob)
            {
                suspendedControls.Add(control);
                control.enabled = false;
            }
        }
    }

    private IEnumerator AnimateDeathCamera()
    {
        if (cameraTransform == null) yield break;

        Quaternion startRot = cameraTransform.localRotation;
        Quaternion targetRot = startRot * Quaternion.Euler(20f, 0f, 35f); // Nghiêng người khi gục ngã

        Vector3 startPos = cameraTransform.localPosition;
        Vector3 targetPos = startPos + new Vector3(0, -0.4f, 0); // Hạ thấp tầm nhìn

        float elapsed = 0f;
        float duration = 0.8f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0, 1, elapsed / duration);
            cameraTransform.localRotation = Quaternion.Slerp(startRot, targetRot, t);
            cameraTransform.localPosition = Vector3.Lerp(startPos, targetPos, t);
            yield return null;
        }
    }

    /// <summary>
    /// Hồi sinh người chơi và thiết lập lại toàn bộ trạng thái
    /// </summary>
    public void Respawn()
    {
        if (!dead || PlayerHUD.HasWon) return;

        if (deathCameraCoroutine != null)
        {
            StopCoroutine(deathCameraCoroutine);
            deathCameraCoroutine = null;
        }

        if (stopMusicCoroutine != null)
        {
            StopCoroutine(stopMusicCoroutine);
            stopMusicCoroutine = null;
        }

        // Đặt lại máu
        currentHealth = maxHealth;
        dead = false;

        // Khôi phục vị trí
        Vector3 spawnPos = (respawnPoint != null) ? respawnPoint.position : initialSpawnPosition;
        Quaternion spawnRot = (respawnPoint != null) ? respawnPoint.rotation : initialSpawnRotation;
        var body = GetComponent<Rigidbody>();
        if (body != null && !body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.position = spawnPos;
            body.rotation = spawnRot;
        }
        transform.SetPositionAndRotation(spawnPos, spawnRot);

        // Khôi phục camera
        if (cameraTransform != null)
        {
            cameraTransform.localPosition = cameraInitialLocalPos;
            cameraTransform.localRotation = cameraInitialLocalRot;
        }

        if (GameFlowManager.Instance != null)
        {
            suspendedControls.Clear();
            GameFlowManager.Instance.NotifyPlayerRespawned();
        }
        else
        {
            foreach (var control in suspendedControls)
            {
                if (control != null) control.enabled = true;
            }
            suspendedControls.Clear();

            // Khóa lại con trỏ chuột
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        Debug.Log("[PlayerHealth] Người chơi đã HỒI SINH!");

        // Bật lại nhạc nền BGM & cập nhật FMOD Health khi hồi sinh
        if (stopBGMOnDeath)
        {
            AudioManager.GetOrCreate().SetPlayerDead(false);
        }

        AudioSnapshotController.Instance?.UpdatePlayerHealth(currentHealth, maxHealth, dead);
        OnRespawnEvent?.Invoke();
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    private void PlayHurtSound(float impactIntensity = 0.5f)
    {
        if (AudioManager.Instance != null && AudioManager.Instance.IsSfxMuted) return;
        // Chống phát dồn dập khi trúng nhiều viên đạn liên tiếp
        if (Time.time < lastHurtSoundTime + hurtSoundCooldown)
            return;
        lastHurtSoundTime = Time.time;

        float volume = Mathf.Lerp(0.65f, 1.5f, impactIntensity);
        float pitch = Mathf.Lerp(1.08f, 0.84f, impactIntensity);

        if (!hurtSoundFMOD.IsNull)
        {
            PlayScaledFMODEvent(hurtSoundFMOD.Guid, volume * AudioManager.CategoryGain(AudioCategory.Player), pitch);
            return;
        }

        if (hurtSoundFallback != null && audioSource != null)
        {
            audioSource.pitch = pitch;
            float gain = volume * AudioManager.UnitySfxGain(AudioCategory.Player);
            audioSource.PlayOneShot(hurtSoundFallback, gain);
            AudioManager.KeyBgmFromUnity(gain);
            return;
        }

        // Nếu chưa gán Inspector, tự dùng Event Hurt có sẵn trong FMOD Bank
        try
        {
            var inst = RuntimeManager.CreateInstance("event:/Character/Player/Hurt");
            inst.set3DAttributes(RuntimeUtils.To3DAttributes(gameObject));
            inst.setVolume(volume * AudioManager.CategoryGain(AudioCategory.Player));
            inst.setPitch(pitch);
            inst.start();
            inst.release();
        }
        catch
        {
            Debug.Log("[PlayerHealth] >> HURT SOUND TRIGGERED (Chưa gán FMOD Event hoặc Fallback Clip)");
        }
    }

    private void QueueExplosionVoice(bool fatal, float impactIntensity = 0f)
    {
        if (explosionVoiceCoroutine != null) StopCoroutine(explosionVoiceCoroutine);
        explosionVoiceCoroutine = StartCoroutine(PlayExplosionVoice(fatal, impactIntensity));
    }

    private IEnumerator PlayExplosionVoice(bool fatal, float impactIntensity)
    {
        yield return new WaitForSeconds(ExplosionVoiceDelay);
        explosionVoiceCoroutine = null;
        if (dead != fatal) yield break;

        if (fatal) PlayDieSound();
        else PlayHurtSound(impactIntensity);
    }

    private IEnumerator StopMusicAfterDeathCue()
    {
        yield return new WaitForSeconds(ExplosionVoiceDelay + 1.25f);
        stopMusicCoroutine = null;
        if (dead) AudioManager.GetOrCreate().SetPlayerDead(true);
    }

    private void PlayScaledFMODEvent(FMOD.GUID guid, float volume, float pitch)
    {
        var inst = RuntimeManager.CreateInstance(guid);
        inst.set3DAttributes(RuntimeUtils.To3DAttributes(gameObject));
        inst.setVolume(volume);
        inst.setPitch(pitch);
        inst.start();
        inst.release();
    }

    private void SetupExplosionAudio()
    {
        var child = transform.Find("ExplosionReactionSFX");
        GameObject host = child != null ? child.gameObject : new GameObject("ExplosionReactionSFX");
        host.transform.SetParent(transform, false);
        explosionReactionSource = host.GetComponent<AudioSource>();
        if (explosionReactionSource == null) explosionReactionSource = host.AddComponent<AudioSource>();
        explosionReactionSource.playOnAwake = false;
        explosionReactionSource.loop = false;
        explosionReactionSource.spatialBlend = 0f;

        if (explosionHitLightClip == null) runtimeExpLight = CreateExplosionLightClip();
        if (explosionHitMediumClip == null) runtimeExpMedium = CreateExplosionMediumClip();
        if (explosionHitHeavyClip == null) runtimeExpHeavy = CreateExplosionHeavyClip();
    }

    private void OnDestroy()
    {
        if (runtimeExpLight != null) Destroy(runtimeExpLight);
        if (runtimeExpMedium != null) Destroy(runtimeExpMedium);
        if (runtimeExpHeavy != null) Destroy(runtimeExpHeavy);
    }

    private void PlayExplosionDamageSound(float damage)
    {
        if (explosionReactionSource == null) SetupExplosionAudio();

        AudioClip clip;
        float tierGain;
        if (damage >= heavyExplosionDamageThreshold)
        {
            LastExplosionTier = "Heavy (Ù tai)";
            clip = explosionHitHeavyClip != null ? explosionHitHeavyClip : runtimeExpHeavy;
            tierGain = 1.0f;
        }
        else if (damage >= mediumExplosionDamageThreshold)
        {
            LastExplosionTier = "Medium (Chấn động)";
            clip = explosionHitMediumClip != null ? explosionHitMediumClip : runtimeExpMedium;
            tierGain = 0.9f;
        }
        else
        {
            LastExplosionTier = "Light (Xây xát)";
            clip = explosionHitLightClip != null ? explosionHitLightClip : runtimeExpLight;
            tierGain = 0.78f;
        }
        LastExplosionDamage = damage;

        float sfxScale = AudioManager.UnitySfxGain(AudioCategory.Explosions);
        float vol = explosionDamageAudioVolume * tierGain * sfxScale;
        if (clip == null || explosionReactionSource == null || vol <= 0.001f) return;

        explosionReactionSource.PlayOneShot(clip, vol);
    }

    private static AudioClip CreateExplosionLightClip()
    {
        const int rate = 24000;
        const float duration = 0.35f;
        int n = Mathf.RoundToInt(rate * duration);
        var samples = new float[n];
        uint seed = 0x1234567u;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            seed = seed * 1664525u + 1013904223u;
            float noise = ((seed >> 16) / 32768f) - 1f;
            float thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(130f, 60f, t / duration) * t) * Mathf.Exp(-14f * t);
            float crackle = noise * Mathf.Exp(-20f * t) * 0.32f;
            samples[i] = Mathf.Clamp((thump * 0.65f + crackle) * 0.85f, -0.95f, 0.95f);
        }
        var clip = AudioClip.Create("ExplosionHit_Light", n, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip CreateExplosionMediumClip()
    {
        const int rate = 24000;
        const float duration = 0.95f;
        int n = Mathf.RoundToInt(rate * duration);
        var samples = new float[n];
        uint seed = 0x7654321u;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            seed = seed * 1664525u + 1013904223u;
            float noise = ((seed >> 16) / 32768f) - 1f;
            float freq = Mathf.Lerp(95f, 42f, Mathf.Clamp01(t * 2.4f));
            float thump = Mathf.Sin(2f * Mathf.PI * freq * t) * Mathf.Exp(-6.5f * t);
            float whoosh = noise * Mathf.Exp(-7.5f * t) * 0.35f;
            float softRing = Mathf.Sin(2f * Mathf.PI * 2450f * t) * Mathf.Min(t * 16f, 1f) * Mathf.Exp(-3.4f * t) * 0.14f;
            samples[i] = Mathf.Clamp(thump * 0.78f + whoosh + softRing, -0.95f, 0.95f);
        }
        var clip = AudioClip.Create("ExplosionHit_Medium", n, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip CreateExplosionHeavyClip()
    {
        const int rate = 24000;
        const float duration = 2.6f;
        int n = Mathf.RoundToInt(rate * duration);
        var samples = new float[n];
        uint seed = 0x9E3779B9u;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            seed = seed * 1664525u + 1013904223u;
            float noise = ((seed >> 16) / 32768f) - 1f;
            float bassFreq = Mathf.Lerp(110f, 32f, Mathf.Clamp01(t * 2.2f));
            float slam = Mathf.Sin(2f * Mathf.PI * bassFreq * t) * Mathf.Exp(-4.2f * t) * 0.85f;
            float blastNoise = noise * Mathf.Exp(-6.0f * t) * 0.42f;
            float ringEnv = Mathf.Min(t * 10f, 1f) * Mathf.Exp(-1.15f * Mathf.Max(0f, t - 0.08f));
            float tinnitus = (0.72f * Mathf.Sin(2f * Mathf.PI * 3500f * t) + 0.28f * Mathf.Sin(2f * Mathf.PI * 3518f * t)) * ringEnv * 0.32f;
            samples[i] = Mathf.Clamp(slam + blastNoise + tinnitus, -0.95f, 0.95f);
        }
        var clip = AudioClip.Create("ExplosionHit_Heavy", n, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void PlayDieSound()
    {
        if (AudioManager.Instance != null && AudioManager.Instance.IsSfxMuted) return;
        if (!dieSoundFMOD.IsNull)
        {
            AudioManager.PlayFmod(dieSoundFMOD, AudioCategory.Player, gameObject);
            return;
        }
        if (dieSoundFallback != null && audioSource != null)
        {
            float gain = AudioManager.UnitySfxGain(AudioCategory.Player);
            audioSource.PlayOneShot(dieSoundFallback, gain);
            AudioManager.KeyBgmFromUnity(gain, sustained: true);
            return;
        }
        try
        {
            var inst = RuntimeManager.CreateInstance("event:/Character/Player/Death");
            inst.set3DAttributes(RuntimeUtils.To3DAttributes(gameObject));
            inst.setVolume(AudioManager.CategoryGain(AudioCategory.Player));
            inst.start();
            inst.release();
        }
        catch
        {
            Debug.Log("[PlayerHealth] >> DIE SOUND TRIGGERED (Chưa gán FMOD Event hoặc Fallback Clip)");
        }
    }

    private void PlayFMODOrFallback(EventReference fmodEvent, AudioClip fallbackClip, string label)
    {
        // 1. Ưu tiên phát FMOD Event ở tọa độ 3D của nhân vật
        if (!fmodEvent.IsNull)
        {
            RuntimeManager.PlayOneShot(fmodEvent, transform.position);
        }
        // 2. Dự phòng AudioClip của Unity nếu chưa gán FMOD Event
        else if (fallbackClip != null && audioSource != null)
        {
            audioSource.PlayOneShot(fallbackClip);
        }
        // 3. Log hướng dẫn nếu thiếu cả hai
        else
        {
            Debug.Log($"[PlayerHealth] >> {label} SOUND TRIGGERED (Chưa gán FMOD Event hoặc Fallback Clip)");
        }
    }
}
