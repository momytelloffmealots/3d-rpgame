using System.Collections.Generic;
using UnityEngine;
using HealthSystem;

/// <summary>
/// Thùng thuốc nổ / Bom thử nghiệm trong màn chơi.
/// Có thể phát nổ khi bị bắn (nhận sát thương từ súng đạn) hoặc khi người chơi lại gần nhấn phím [E].
/// Khi nổ sẽ tạo hiệu ứng nổ và gây sát thương diện rộng cho người chơi.
/// </summary>
public class ExplosiveBarrel : MonoBehaviour
{
    [Header("=== THÔNG SỐ BOM / THÙNG NỔ ===")]
    [Tooltip("Lượng máu của thùng (bắn đạn trúng sẽ trừ máu, về 0 sẽ nổ)")]
    public float health = 25f;

    [Tooltip("Sát thương nổ gây ra tại tâm vụ nổ")]
    public float explosionDamage = 75f;

    [Tooltip("Bán kính sát thương nổ (mét)")]
    public float explosionRadius = 8f;

    [Tooltip("Lực nổ tác động lên vật thể vật lý Rigidbody")]
    public float explosionForce = 15f;

    [Tooltip("Prefab hiệu ứng nổ (ví dụ: Explosion 1 của Easy Weapons)")]
    public GameObject explosionPrefab;

    [Header("=== TƯƠNG TÁC THỬ NGHIỆM ===")]
    [Tooltip("Cho phép kích nổ bằng phím E khi người chơi đứng gần")]
    public bool allowKeyDetonation = true;
    public KeyCode detonateKey = KeyCode.E;
    public float interactionDistance = 4f;

    private bool exploded = false;
    private PlayerHealth player;

    private void Start()
    {
        player = FindAnyObjectByType<PlayerHealth>();

        var renderer = GetComponent<MeshRenderer>();
        if (renderer == null || renderer.sharedMaterial == null) return;
        var tint = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(tint, 0);
        var red = new Color(0.9f, 0.25f, 0.2f);
        tint.SetColor("_Color", red);
        tint.SetColor("_BaseColor", red);
        renderer.SetPropertyBlock(tint, 0);
    }

    private void Update()
    {
        if (exploded || !allowKeyDetonation || player == null || player.IsDead || !GameFlowManager.IsPlaying || PlayerHUD.HasWon) return;

        // Kiểm tra khoảng cách người chơi để bấm E kích nổ
        float dist = Vector3.Distance(transform.position, player.transform.position);
        if (dist <= interactionDistance && Input.GetKeyDown(detonateKey))
        {
            Debug.Log($"[ExplosiveBarrel] Người chơi bấm [{detonateKey}] kích nổ thùng bom!");
            Explode();
        }
    }

    /// <summary>
    /// Nhận sát thương khi bị đạn bắn trúng (từ Easy Weapons Weapon/Projectile)
    /// </summary>
    public void ChangeHealth(float amount)
    {
        if (exploded) return;

        health += amount;
        Debug.Log($"[ExplosiveBarrel] Thùng trúng đạn! Máu còn: {Mathf.Max(0, health):F1}");

        if (health <= 0)
        {
            Explode();
        }
    }

    /// <summary>
    /// Kích nổ thùng bom
    /// </summary>
    public void Explode()
    {
        if (exploded) return;
        exploded = true;

        Debug.Log($"[ExplosiveBarrel] BÙM! Bom nổ tại {transform.position}");

        // 1. Sinh Prefab hiệu ứng nổ nếu có
        if (explosionPrefab != null)
        {
            // Nếu có prefab vụ nổ, âm tại vị trí nổ do nguồn âm trên prefab xử lý.
            Instantiate(explosionPrefab, transform.position, Quaternion.identity);
        }
        else if (explosionRadius > 0f)
        {
            ApplyBlast();
        }

        gameObject.SetActive(false);
        Destroy(gameObject, 1.5f);
    }

    private void ApplyBlast()
    {
        var hitPlayers = new HashSet<PlayerHealth>();
        var pushedBodies = new HashSet<Rigidbody>();
        foreach (var collider in Physics.OverlapSphere(transform.position, explosionRadius))
        {
            var body = collider.attachedRigidbody;
            if (body != null && pushedBodies.Add(body))
                body.AddExplosionForce(explosionForce, transform.position, explosionRadius, 1f, ForceMode.Impulse);

            var target = collider.GetComponentInParent<PlayerHealth>();
            if (target != null && !hitPlayers.Add(target)) continue;
            var position = target != null ? target.transform.position : collider.transform.position;
            float distance = Vector3.Distance(transform.position, position);
            float damage = explosionDamage * (1f - Mathf.Clamp01(distance / explosionRadius));
            if (target != null)
            {
                float intensity = Mathf.Clamp01(damage / Mathf.Max(1f, target.maxHealth));
                // Vụ nổ tự tính sát thương rồi chuyển cho PlayerHealth để phát tiếng phản ứng của người chơi.
                target.TakeDamage(damage, DamageSource.Explosion, intensity);
            }
            else
            {
                collider.SendMessageUpwards("ChangeHealth", -damage, SendMessageOptions.DontRequireReceiver);
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, explosionRadius);
    }
}
