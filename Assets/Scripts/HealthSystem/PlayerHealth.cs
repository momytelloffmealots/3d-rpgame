using System;
using System.Collections;
using UnityEngine;
using FMODUnity;
using FMOD.Studio;
using HealthSystem;

/// <summary>
/// Hệ thống máu của người chơi (Player Health).
/// Kế thừa từ Health để tương thích hoàn toàn với Easy Weapons (Weapon, Projectile, Explosion).
/// Hỗ trợ: FMOD Sound (tiếng tử trận và phản ứng theo sát thương), Death Camera, Respawn, Debug hotkeys.
/// </summary>
public class PlayerHealth : Health
{
    [Header("=== FMOD AUDIO (PLACEHOLDERS) ===")]
    [Tooltip("Kéo FMOD Event cho Die Sound vào đây (ví dụ: event:/Character/Player Die)")]
    public EventReference dieSoundFMOD;

    [Tooltip("Giọng đau phát cùng với tiếng phản ứng theo mức sát thương")]
    public EventReference hurtSoundFMOD;

    [Header("=== DAMAGE REACTION AUDIO (3 MỨC THEO SÁT THƯƠNG) ===")]
    [UnityEngine.Serialization.FormerlySerializedAs("explosionDamageAudioVolume")]
    [Range(0f, 1.5f)] public float damageReactionVolume = 1.15f;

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
    private readonly System.Collections.Generic.List<Behaviour> suspendedControls = new();
    private Transform cameraTransform;

    private Vector3 initialSpawnPosition;
    private Quaternion initialSpawnRotation;
    private Vector3 cameraInitialLocalPos;
    private Quaternion cameraInitialLocalRot;

    public float LastDamageIntensity { get; private set; }
    public float LastDamageReactionAmount { get; private set; }
    private Coroutine deathCameraCoroutine;
    private Coroutine damageVoiceCoroutine;
    private Coroutine stopMusicCoroutine;
    private const float DamageVoiceDelay = 0.25f;
    private bool warnedMissingDamageReaction;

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
        // Báo trước đòn chí mạng để FMOD tắt nhịp tim ngay khi máu về 0 và nhân vật có thể chết.
        AudioSnapshotController.Instance?.UpdatePlayerHealth(currentHealth, maxHealth, currentHealth <= 0 && canDie);

        // Âm phản ứng và giọng bị thương dùng lượng sát thương của từng đòn, bất kể nguồn.
        PlayDamageReactionSound(damage);
        PlayHurtSound(damage);

        if (currentHealth <= 0 && canDie)
            Die(true);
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

    private void Die(bool afterDamageReaction)
    {
        if (dead) return;
        if (GameFlowManager.Instance != null)
        {
            GameFlowManager.Instance.NotifyPlayerDied();
        }
        dead = true;

        Debug.Log("[PlayerHealth] Người chơi ĐÃ TỬ TRẬN!");

        // Phát âm thanh khi chết & tắt nhịp tim Low-Health
        if (afterDamageReaction) damageVoiceCoroutine = StartCoroutine(PlayDeathVoiceAfterReaction());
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

    private IEnumerator PlayDeathVoiceAfterReaction()
    {
        yield return new WaitForSeconds(DamageVoiceDelay);
        damageVoiceCoroutine = null;
        // Sau lớp âm phản ứng của đòn gây chết, phát thêm tiếng tử trận nếu người chơi vẫn đang chết.
        if (dead) PlayDieSound();
    }

    private IEnumerator StopMusicAfterDeathCue()
    {
        yield return new WaitForSeconds(DamageVoiceDelay + 1.25f);
        stopMusicCoroutine = null;
        // Kiểm tra lại sau thời gian chờ để tránh tắt nhạc nếu người chơi đã hồi sinh.
        if (dead) AudioManager.GetOrCreate().SetPlayerDead(true);
    }

    private void PlayDamageReactionSound(float damage)
    {
        LastDamageReactionAmount = damage;

        // Mức âm riêng của nhân vật. Bus FMOD xử lý mức SFX chung.
        float volume = damageReactionVolume * AudioManager.CategoryGain(AudioCategory.Player);
        if (volume <= 0.001f || (AudioManager.Instance != null && AudioManager.Instance.IsSfxMuted)) return;

        // Dùng ID cố định của event để phát trực tiếp từ SFX.bank.
        EventInstance reaction;
        try
        {
            reaction = RuntimeManager.CreateInstance("{a020e5aa-79a3-4130-ad70-45342f71d0cd}");
        }
        catch (EventNotFoundException)
        {
            if (!warnedMissingDamageReaction)
            {
                warnedMissingDamageReaction = true;
                Debug.LogWarning("Không tìm thấy FMOD Damage Reaction. Kiểm tra SFX.bank và vào lại Play Mode để nạp bank mới.", this);
            }
            return;
        }

        // Làm tròn xuống để 19,9 và 49,9 vẫn nằm đúng khoảng trong sheet Damage.
        reaction.setParameterByName("Damage", Mathf.Floor(damage), ignoreseekspeed: true);
        reaction.setVolume(volume);
        // FMOD phát đúng clip theo vùng Damage đã nhận trước khi gọi start.
        reaction.start();
        reaction.release();
    }

    private void PlayHurtSound(float damage)
    {
        float intensity = Mathf.Clamp01(damage / Mathf.Max(1f, maxHealth));
        float volume = Mathf.Lerp(0.65f, 1.5f, intensity);
        float pitch = Mathf.Lerp(1.08f, 0.84f, intensity);

        // Phát cùng lượt với Damage Reaction. Hai event điều khiển hai lớp tiếng riêng.
        PlayPlayerVoice(hurtSoundFMOD, "{ac8f5cba-a1c8-40b1-8d64-b648138c576e}", volume, pitch);
    }

    private void PlayDieSound()
    {
        PlayPlayerVoice(dieSoundFMOD, "event:/Character/Player/Death");
    }

    private void PlayPlayerVoice(EventReference voice, string defaultEvent, float volume = 1f, float pitch = 1f)
    {
        if (AudioManager.Instance != null && AudioManager.Instance.IsSfxMuted) return;

        EventInstance instance;
        try
        {
            instance = voice.IsNull ? RuntimeManager.CreateInstance(defaultEvent) : RuntimeManager.CreateInstance(voice);
        }
        catch (EventNotFoundException error)
        {
            Debug.LogWarning(error.Message, this);
            return;
        }

        instance.set3DAttributes(RuntimeUtils.To3DAttributes(gameObject));
        instance.setVolume(volume * AudioManager.CategoryGain(AudioCategory.Player));
        instance.setPitch(pitch);
        // Lệnh FMOD phát giọng Hurt hoặc Death sau khi đã chọn event và áp mức nhóm Player.
        instance.start();
        instance.release();
    }
}
