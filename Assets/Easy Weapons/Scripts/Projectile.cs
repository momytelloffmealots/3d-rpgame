/// <summary>
/// Projectile.cs (Simplified for Audio-Focused Project)
/// Handles standard and cluster-bomb projectiles, direct/explosion damage, and lifetime cleanup.
/// Stripped unused Seeker enemy-tracking AI, Bloody Mess hooks, and warmup multipliers.
/// </summary>

using UnityEngine;

public enum ProjectileType
{
	Standard = 0,
	Seeker = 1,       // Kept enum index for prefab serialization compatibility; behaves as Standard
	ClusterBomb = 2
}

public enum DamageType
{
	Direct,
	Explosion
}

public class Projectile : MonoBehaviour
{
	public ProjectileType projectileType = ProjectileType.Standard;
	public DamageType damageType = DamageType.Direct;
	public float damage = 100.0f;
	public float speed = 10.0f;
	public float initialForce = 1000.0f;
	public float lifetime = 30.0f;

	public GameObject explosion;
	public GameObject clusterBomb;
	public int clusterBombNum = 6;

	private float lifeTimer = 0.0f;
	private Rigidbody cachedRigidbody;

	void Start()
	{
		cachedRigidbody = GetComponent<Rigidbody>();
		if (cachedRigidbody != null && initialForce != 0f)
		{
			cachedRigidbody.AddRelativeForce(0f, 0f, initialForce);
		}
	}

	void Update()
	{
		lifeTimer += Time.deltaTime;
		if (lifeTimer >= lifetime)
		{
			Explode(transform.position);
			return;
		}

		if (initialForce == 0f && cachedRigidbody != null)
		{
			cachedRigidbody.linearVelocity = transform.forward * speed;
		}
	}

	void OnCollisionEnter(Collision col)
	{
		Vector3 point = col.GetContact(0).point;
		if (damageType == DamageType.Direct)
			// Truyền điểm va chạm thật của viên đạn để phát âm tại bề mặt bị bắn.
			// Viên đạn vật lý chạm vật thể thì báo điểm va chạm cho BulletImpactAudio.
			BulletImpactAudio.Play(col.collider, point);

		Explode(point);

		if (damageType == DamageType.Direct)
		{
			col.collider.gameObject.SendMessageUpwards("ChangeHealth", -damage, SendMessageOptions.DontRequireReceiver);
		}
	}

	void Explode(Vector3 position)
	{
		if (explosion != null)
		{
			Instantiate(explosion, position, Quaternion.identity);
		}

		if (projectileType == ProjectileType.ClusterBomb && clusterBomb != null)
		{
			for (int i = 0; i <= clusterBombNum; i++)
			{
				Instantiate(clusterBomb, transform.position, transform.rotation);
			}
		}

		Destroy(gameObject);
	}
}
