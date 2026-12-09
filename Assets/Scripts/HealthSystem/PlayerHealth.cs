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

    [Header("=== BACKGROUND MUSIC CONTROL ===")]
    [Tooltip("Tự động tắt nhạc nền (BGM) khi người chơi tử trận và bật lại khi hồi sinh")]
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
    private readonly System.Collections.Generic.List<Behaviour> suspendedControls = new();
    private Transform cameraTransform;

    private Vector3 initialSpawnPosition;
    private Quaternion initialSpawnRotation;
    private Vector3 cameraInitialLocalPos;
    private Quaternion cameraInitialLocalRot;

    private float lastHurtSoundTime = -1f;
    private Coroutine deathCameraCoroutine;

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
    /// Gây sát thương cho người chơi theo nguồn chỉ định
    /// </summary>
    public void TakeDamage(float damage, DamageSource source = DamageSource.Generic)
    {
        if (dead || PlayerHUD.HasWon || !GameFlowManager.IsPlaying || damage <= 0) return;

        currentHealth = Mathf.Clamp(currentHealth - damage, 0f, maxHealth);

        Debug.Log($"[PlayerHealth] Người chơi nhận {damage:F1} sát thương từ [{source}]. Còn lại: {currentHealth:F1}/{maxHealth:F1} HP");

        // Gọi sự kiện & cập nhật FMOD Health (nếu < 25% sẽ tự bật nhịp tim + Health Low snapshot)
        OnDamageTaken?.Invoke(damage, source);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        AudioSnapshotController.Instance?.UpdatePlayerHealth(currentHealth, maxHealth, currentHealth <= 0 && canDie);

        if (currentHealth <= 0 && canDie)
        {
            Die();
        }
        else
        {
            PlayHurtSound();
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
    public override void Die()
    {
        if (dead) return;
        if (GameFlowManager.Instance != null)
        {
            GameFlowManager.Instance.NotifyPlayerDied();
        }
        dead = true;

        Debug.Log("[PlayerHealth] Người chơi ĐÃ TỬ TRẬN!");

        // Phát âm thanh khi chết & tắt nhịp tim Low-Health
        PlayDieSound();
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

        // Tắt nhạc nền BGM khi chết
        if (stopBGMOnDeath)
        {
            AudioManager.GetOrCreate().SetPlayerDead(true);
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

    private void PlayHurtSound()
    {
        // Chống phát dồn dập khi trúng nhiều viên đạn liên tiếp
        if (Time.time < lastHurtSoundTime + hurtSoundCooldown)
            return;
        lastHurtSoundTime = Time.time;

        PlayFMODOrFallback(hurtSoundFMOD, hurtSoundFallback, "HURT");
    }

    private void PlayDieSound()
    {
        PlayFMODOrFallback(dieSoundFMOD, dieSoundFallback, "DIE");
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
