/// <summary>
/// Explosion.cs (Simplified for Audio-Focused Project)
/// Handles blast damage and explosion physics force without 3rd-party plugin hooks or camera shake.
/// </summary>

using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using HealthSystem;

public class Explosion : MonoBehaviour
{
	public float explosionForce = 5.0f;
	public float explosionRadius = 10.0f;
	public bool causeDamage = true;
	public float damage = 10.0f;

	IEnumerator Start()
	{
		// Prefab có thể tự phát tiếng nổ bằng Play On Awake. Đoạn này áp mức Explosions cho các AudioSource trên prefab.
		foreach (var source in GetComponentsInChildren<AudioSource>(true))
			// Giữ chênh lệch âm lượng giữa các nguồn trên prefab rồi áp dụng mức chung của nhóm tiếng nổ.
			source.volume *= AudioManager.UnitySfxGain(AudioCategory.Explosions);

		yield return null;

		Collider[] cols = Physics.OverlapSphere(transform.position, explosionRadius);

		if (causeDamage)
		{
			var hitHealth = new HashSet<Health>();
			foreach (Collider col in cols)
			{
				var health = col.GetComponentInParent<Health>();
				Vector3 targetPosition = health != null ? health.transform.position : col.transform.position;
				float distance = Vector3.Distance(transform.position, targetPosition);
				float damageAmount = damage / Mathf.Max(0.01f, distance);

				if (health is PlayerHealth playerHealth)
				{
					if (hitHealth.Add(health))
					{
						float intensity = Mathf.Clamp01(damageAmount / Mathf.Max(1f, playerHealth.maxHealth));
						// Sát thương vào người chơi kích hoạt thêm Damage Reaction và Hurt trong PlayerHealth.
						playerHealth.TakeDamage(damageAmount, DamageSource.Explosion, intensity);
					}
				}
				else if (health == null || hitHealth.Add(health))
				{
					col.SendMessageUpwards("ChangeHealth", -damageAmount, SendMessageOptions.DontRequireReceiver);
				}
			}
		}

		var rigidbodies = new HashSet<Rigidbody>();
		foreach (Collider col in cols)
		{
			if (col.attachedRigidbody != null)
				rigidbodies.Add(col.attachedRigidbody);
		}

		foreach (Rigidbody rb in rigidbodies)
		{
			rb.AddExplosionForce(explosionForce, transform.position, explosionRadius, 1f, ForceMode.Impulse);
		}
	}
}
