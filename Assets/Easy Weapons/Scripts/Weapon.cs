/// <summary>
/// Weapon.cs (Simplified for Audio-Focused Project)
/// Core weapon script supporting 3 modes: Raycast, Projectile, and Beam.
/// Stripped non-audio gameplay bloat (recoil, accuracy/crosshair bloom, warmup,
/// burst, AI firing, 3rd-party plugin hooks, beam reflections).
/// Preserves all audio clips, shell ejection (SurfaceInteractionAudio),
/// bullet holes (SurfaceInteractionAudio), muzzle/hit FX, and HUD ammo/heat APIs.
/// </summary>

using UnityEngine;
using System.Collections.Generic;

public enum WeaponType
{
	Projectile,
	Raycast,
	Beam
}

public enum Auto
{
	Full,
	Semi
}

public enum BulletHoleSystem
{
	Tag,
	Material,
	Physic_Material
}

[System.Serializable]
public class SmartBulletHoleGroup
{
	public string tag;
	public Material material;
	public PhysicsMaterial physicMaterial;
	public BulletHolePool bulletHole;

	public SmartBulletHoleGroup()
	{
		tag = "Everything";
		material = null;
		physicMaterial = null;
		bulletHole = null;
	}

	public SmartBulletHoleGroup(string t, Material m, PhysicsMaterial pm, BulletHolePool bh)
	{
		tag = t;
		material = m;
		physicMaterial = pm;
		bulletHole = bh;
	}
}

public class Weapon : MonoBehaviour
{
	// Weapon Type & Mode
	public WeaponType type = WeaponType.Projectile;
	public Auto auto = Auto.Full;

	// General
	public GameObject weaponModel;
	public Transform raycastStartSpot;

	// Projectile
	public GameObject projectile;
	public Transform projectileSpawnSpot;

	// Beam
	public string beamTypeName = "laser_beam";
	public float maxBeamHeat = 1.0f;
	public bool infiniteBeam = false;
	public Material beamMaterial;
	public Color beamColor = Color.red;
	public float startBeamWidth = 0.5f;
	public float endBeamWidth = 1.0f;
	private float beamHeat = 0.0f;
	private bool coolingDown = false;
	private GameObject beamGO;
	private bool beaming = false;

	// Power & Range
	public float power = 80.0f;
	public float forceMultiplier = 10.0f;
	public float beamPower = 1.0f;
	public float range = 9999.0f;

	// Rate of Fire
	public float rateOfFire = 10;
	private float actualROF;
	private float fireTimer;

	// Ammo
	public bool infiniteAmmo = false;
	public int ammoCapacity = 12;
	public int shotPerRound = 1;
	private int currentAmmo;
	public float reloadTime = 2.0f;
	public bool showCurrentAmmo = true;
	public bool reloadAutomatically = true;

	public int CurrentAmmo => currentAmmo;
	public float BeamHeat => beamHeat;
	public float MaxBeamHeat => maxBeamHeat;
	public bool IsBeam => type == WeaponType.Beam;

	// Effects & Shells (shells/bullet holes drive SurfaceInteractionAudio)
	public bool spitShells = false;
	public GameObject shell;
	public float shellSpitForce = 1.0f;
	public float shellForceRandom = 0.5f;
	public float shellSpitTorqueX = 0.0f;
	public float shellSpitTorqueY = 0.0f;
	public float shellTorqueRandom = 1.0f;
	public Transform shellSpitPosition;

	public bool makeMuzzleEffects = true;
	public GameObject[] muzzleEffects = new GameObject[] { null };
	public Transform muzzleEffectsPosition;
	public bool makeHitEffects = true;
	public GameObject[] hitEffects = new GameObject[] { null };

	// Bullet Holes
	public bool makeBulletHoles = true;
	public BulletHoleSystem bhSystem = BulletHoleSystem.Tag;
	public List<string> bulletHolePoolNames = new List<string>();
	public List<string> defaultBulletHolePoolNames = new List<string>();
	public List<SmartBulletHoleGroup> bulletHoleGroups = new List<SmartBulletHoleGroup>();
	public List<BulletHolePool> defaultBulletHoles = new List<BulletHolePool>();
	public List<SmartBulletHoleGroup> bulletHoleExceptions = new List<SmartBulletHoleGroup>();

	// Static Crosshair
	public bool showCrosshair = true;
	public Texture2D crosshairTexture;
	public int crosshairLength = 10;
	public int crosshairWidth = 4;
	public float startingCrosshairSize = 10.0f;

	// Audio
	public AudioClip fireSound;
	public AudioClip reloadSound;
	public AudioClip dryFireSound;

	private AudioSource cachedAudioSource;
	private float sourceBaseVolume;
	private bool canFire = true;
	private readonly List<BulletHolePool> matchingPools = new List<BulletHolePool>();

	void Start()
	{
		actualROF = rateOfFire != 0f ? 1.0f / rateOfFire : 0.01f;
		fireTimer = 0.0f;
		currentAmmo = ammoCapacity;

		cachedAudioSource = GetComponent<AudioSource>();
		if (cachedAudioSource == null)
		{
			cachedAudioSource = gameObject.AddComponent<AudioSource>();
		}
		sourceBaseVolume = cachedAudioSource.volume;

		if (raycastStartSpot == null) raycastStartSpot = transform;
		if (muzzleEffectsPosition == null) muzzleEffectsPosition = transform;
		if (projectileSpawnSpot == null) projectileSpawnSpot = transform;
		if (weaponModel == null) weaponModel = gameObject;
		if (crosshairTexture == null) crosshairTexture = Texture2D.whiteTexture;

		for (int i = 0; i < bulletHolePoolNames.Count && i < bulletHoleGroups.Count; i++)
		{
			var pool = FindPool(bulletHolePoolNames[i]);
			if (pool != null && bulletHoleGroups[i] != null) bulletHoleGroups[i].bulletHole = pool;
		}

		for (int i = 0; i < defaultBulletHolePoolNames.Count; i++)
		{
			var pool = FindPool(defaultBulletHolePoolNames[i]);
			if (i >= defaultBulletHoles.Count) defaultBulletHoles.Add(pool);
			else if (pool != null) defaultBulletHoles[i] = pool;
		}
	}

	private static BulletHolePool FindPool(string name)
	{
		if (string.IsNullOrEmpty(name)) return null;
		var target = GameObject.Find(name);
		return target != null ? target.GetComponent<BulletHolePool>() : null;
	}

	private void OnDisable()
	{
		canFire = true;
		if (type == WeaponType.Beam && (beaming || beamGO != null))
		{
			StopBeam();
			beaming = false;
		}
	}

	void Update()
	{
		if (!GameFlowManager.IsPlaying)
		{
			if (type == WeaponType.Beam && (beaming || beamGO != null))
			{
				StopBeam();
				beaming = false;
			}
			return;
		}

		fireTimer += Time.deltaTime;
		CheckForUserInput();

		if (reloadAutomatically && currentAmmo <= 0)
		{
			Reload();
		}

		if (type == WeaponType.Beam)
		{
			if (!beaming) StopBeam();
			beaming = false;
		}
	}

	void CheckForUserInput()
	{
		if (type == WeaponType.Raycast || type == WeaponType.Projectile)
		{
			// Nhấn Fire1 và đủ nhịp bắn mới gọi Fire hoặc Launch. Hai hàm này chọn tiếng bắn hay tiếng hết đạn.
			if (fireTimer >= actualROF && canFire && Input.GetButton("Fire1"))
			{
				if (type == WeaponType.Raycast) Fire();
				else Launch();
			}
		}
		else if (type == WeaponType.Beam)
		{
			// Giữ Fire1 và súng tia chưa quá nhiệt thì gọi Beam để duy trì tia và âm đi cùng.
			if (Input.GetButton("Fire1") && beamHeat <= maxBeamHeat && !coolingDown)
			{
				Beam();
			}
			else
			{
				StopBeam();
			}

			if (beamHeat >= maxBeamHeat) coolingDown = true;
			else if (beamHeat <= maxBeamHeat * 0.5f) coolingDown = false;
		}

		// Nút Reload gọi cùng hàm nạp đạn với nhánh tự nạp. Tiếng nạp được gọi bên trong Reload.
		if (Input.GetButtonDown("Reload"))
		{
			Reload();
		}

		if (Input.GetButtonUp("Fire1"))
		{
			canFire = true;
		}
	}

	void OnGUI()
	{
		if (!GameFlowManager.IsPlaying) return;

		if (showCrosshair)
		{
			Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
			float gap = startingCrosshairSize;

			GUI.DrawTexture(new Rect(center.x - crosshairLength - gap, center.y - (crosshairWidth * 0.5f), crosshairLength, crosshairWidth), crosshairTexture, ScaleMode.StretchToFill);
			GUI.DrawTexture(new Rect(center.x + gap, center.y - (crosshairWidth * 0.5f), crosshairLength, crosshairWidth), crosshairTexture, ScaleMode.StretchToFill);
			GUI.DrawTexture(new Rect(center.x - (crosshairWidth * 0.5f), center.y - crosshairLength - gap, crosshairWidth, crosshairLength), crosshairTexture, ScaleMode.StretchToFill);
			GUI.DrawTexture(new Rect(center.x - (crosshairWidth * 0.5f), center.y + gap, crosshairWidth, crosshairLength), crosshairTexture, ScaleMode.StretchToFill);
		}

		if (showCurrentAmmo && !PlayerHUD.HasModernWeaponUI)
		{
			if (type == WeaponType.Raycast || type == WeaponType.Projectile)
				GUI.Label(new Rect(10, Screen.height - 30, 100, 20), "Ammo: " + currentAmmo);
			else if (type == WeaponType.Beam)
				GUI.Label(new Rect(10, Screen.height - 30, 100, 20), "Heat: " + (int)(beamHeat * 100) + "/" + (int)(maxBeamHeat * 100));
		}
	}

	void Fire()
	{
		fireTimer = 0.0f;
		if (auto == Auto.Semi) canFire = false;

		if (currentAmmo <= 0)
		{
			DryFire();
			return;
		}

		if (!infiniteAmmo) currentAmmo--;

		Ray ray = new Ray(raycastStartSpot.position, raycastStartSpot.forward);
		bool playedImpact = false;
		for (int i = 0; i < shotPerRound; i++)
		{
			if (Physics.Raycast(ray, out RaycastHit hit, range))
			{
				// Pellets currently share this ray. Play one impact for the shot.
				if (!playedImpact)
				{
					// Chuyển Collider và điểm trúng cho BulletImpactAudio để phát tiếng va chạm tại đúng vị trí.
					BulletImpactAudio.Play(hit.collider, hit.point);
					playedImpact = true;
				}

				hit.collider.gameObject.SendMessageUpwards("ChangeHealth", -power, SendMessageOptions.DontRequireReceiver);

				if (makeBulletHoles) PlaceBulletHole(hit);

				if (makeHitEffects)
				{
					foreach (GameObject hitEffect in hitEffects)
					{
						if (hitEffect != null)
							Instantiate(hitEffect, hit.point, Quaternion.FromToRotation(Vector3.up, hit.normal));
					}
				}

				if (hit.rigidbody != null)
				{
					hit.rigidbody.AddForce(ray.direction * power * forceMultiplier);
				}
			}
		}

		SpawnMuzzleAndShellEffects();
		// Gửi clip bắn sang PlayClip. Tiếng súng phát ngay khi bắn và gửi thêm tín hiệu hạ nhạc nền.
		PlayClip(fireSound, duckBgm: true);
	}

	public void Launch()
	{
		fireTimer = 0.0f;
		if (auto == Auto.Semi) canFire = false;

		if (currentAmmo <= 0)
		{
			DryFire();
			return;
		}

		if (!infiniteAmmo) currentAmmo--;

		for (int i = 0; i < shotPerRound; i++)
		{
			if (projectile != null)
			{
				Instantiate(projectile, projectileSpawnSpot.position, projectileSpawnSpot.rotation);
			}
			else
			{
				Debug.LogWarning("[Weapon] Projectile prefab is null on " + name);
			}
		}

		SpawnMuzzleAndShellEffects();
		// Gửi clip bắn sang PlayClip. Tiếng súng phát ngay khi bắn và gửi thêm tín hiệu hạ nhạc nền.
		PlayClip(fireSound, duckBgm: true);
	}

	void Beam()
	{
		beaming = true;
		if (!infiniteBeam) beamHeat += Time.deltaTime;

		if (beamGO == null)
		{
			beamGO = new GameObject(beamTypeName, typeof(LineRenderer));
			beamGO.transform.parent = transform;
		}

		LineRenderer beamLR = beamGO.GetComponent<LineRenderer>();
		beamLR.material = beamMaterial;
		beamLR.material.SetColor("_TintColor", beamColor);
		beamLR.startWidth = startBeamWidth;
		beamLR.endWidth = endBeamWidth;

		Vector3 startPoint = raycastStartSpot.position;
		Ray ray = new Ray(startPoint, raycastStartSpot.forward);
		Vector3 endPoint = startPoint + ray.direction * range;

		if (Physics.Raycast(ray, out RaycastHit hit, range))
		{
			endPoint = hit.point;

			if (makeHitEffects)
			{
				foreach (GameObject hitEffect in hitEffects)
				{
					if (hitEffect != null)
						Instantiate(hitEffect, hit.point, Quaternion.FromToRotation(Vector3.up, hit.normal));
				}
			}

			hit.collider.gameObject.SendMessageUpwards("ChangeHealth", -beamPower, SendMessageOptions.DontRequireReceiver);
		}

		beamLR.positionCount = 2;
		beamLR.SetPosition(0, startPoint);
		beamLR.SetPosition(1, endPoint);

		if (makeMuzzleEffects && muzzleEffects.Length > 0)
		{
			GameObject muzfx = muzzleEffects[Random.Range(0, muzzleEffects.Length)];
			if (muzfx != null)
			{
				GameObject mfxGO = Instantiate(muzfx, muzzleEffectsPosition.position, muzzleEffectsPosition.rotation);
				mfxGO.transform.parent = raycastStartSpot;
			}
		}

		if (cachedAudioSource != null && fireSound != null)
		{
			// Tính từ âm lượng gốc để tiếng súng tia không bị nhỏ dần qua từng khung hình.
			cachedAudioSource.volume = sourceBaseVolume * AudioManager.UnitySfxGain(AudioCategory.Weapons);
			if (!cachedAudioSource.isPlaying && cachedAudioSource.volume > 0f)
			{
				cachedAudioSource.clip = fireSound;
				// Súng tia bắt đầu phát fireSound khi AudioSource chưa phát. StopBeam dừng nguồn này khi tia tắt.
				cachedAudioSource.Play();
			}
			if (cachedAudioSource.isPlaying) AudioManager.KeyBgmFromUnity(cachedAudioSource.volume);
		}
	}

	public void StopBeam()
	{
		beamHeat = Mathf.Max(0f, beamHeat - Time.deltaTime);
		if (cachedAudioSource != null && cachedAudioSource.isPlaying && cachedAudioSource.clip == fireSound)
		{
			cachedAudioSource.Stop();
		}

		if (beamGO != null)
		{
			Destroy(beamGO);
		}
	}

	void Reload()
	{
		currentAmmo = ammoCapacity;
		fireTimer = -reloadTime;
		// Phát tiếng nạp sau khi cập nhật băng đạn và thời gian chờ.
		PlayClip(reloadSound);
	}

	void DryFire()
	{
		// Khi cố bắn mà hết đạn, DryFire gửi clip tiếng cò sang PlayClip.
		PlayClip(dryFireSound);
	}

	private void PlayClip(AudioClip clip, bool duckBgm = false)
	{
		if (cachedAudioSource != null && clip != null)
		{
			float gain = AudioManager.UnitySfxGain(AudioCategory.Weapons);
			if (gain <= 0f) return;
			// PlayOneShot cho phép các phát súng chồng tiếng. Nếu bật duckBgm, mỗi phát còn báo FMOD hạ nhạc nền.
			cachedAudioSource.PlayOneShot(clip, gain);
			if (duckBgm) AudioManager.KeyBgmFromUnity(gain * cachedAudioSource.volume);
		}
	}

	private void SpawnMuzzleAndShellEffects()
	{
		if (makeMuzzleEffects && muzzleEffects.Length > 0)
		{
			GameObject muzfx = muzzleEffects[Random.Range(0, muzzleEffects.Length)];
			if (muzfx != null)
				Instantiate(muzfx, muzzleEffectsPosition.position, muzzleEffectsPosition.rotation);
		}

		if (spitShells && shell != null && shellSpitPosition != null)
		{
			// Sinh vỏ đạn vật lý. SurfaceInteractionAudio trên prefab phát tiếng sau khi vỏ va chạm.
			GameObject shellGO = Instantiate(shell, shellSpitPosition.position, shellSpitPosition.rotation);
			Rigidbody rb = shellGO.GetComponent<Rigidbody>();
			if (rb != null)
			{
				rb.AddRelativeForce(new Vector3(shellSpitForce + Random.Range(0f, shellForceRandom), 0f, 0f), ForceMode.Impulse);
				rb.AddRelativeTorque(new Vector3(
					shellSpitTorqueX + Random.Range(-shellTorqueRandom, shellTorqueRandom),
					shellSpitTorqueY + Random.Range(-shellTorqueRandom, shellTorqueRandom),
					0f), ForceMode.Impulse);
			}
		}
	}

	private void PlaceBulletHole(RaycastHit hit)
	{
		var collider = hit.collider;
		var mesh = bhSystem == BulletHoleSystem.Material ? FindMeshRenderer(collider.gameObject) : null;
		foreach (var group in bulletHoleExceptions)
		{
			if (MatchesSurface(group, collider, mesh)) return;
		}

		matchingPools.Clear();
		foreach (var group in bulletHoleGroups)
		{
			if (MatchesSurface(group, collider, mesh) && group.bulletHole != null)
				matchingPools.Add(group.bulletHole);
		}

		var pools = matchingPools.Count > 0 ? matchingPools : defaultBulletHoles;
		if (pools.Count == 0) return;
		var pool = pools[Random.Range(0, pools.Count)];
		if (pool != null) pool.PlaceBulletHole(hit.point, Quaternion.FromToRotation(Vector3.up, hit.normal));
	}

	private bool MatchesSurface(SmartBulletHoleGroup group, Collider collider, MeshRenderer mesh)
	{
		if (group == null) return false;
		switch (bhSystem)
		{
			case BulletHoleSystem.Tag: return collider.tag == group.tag;
			case BulletHoleSystem.Material: return mesh != null && mesh.sharedMaterial == group.material;
			case BulletHoleSystem.Physic_Material: return collider.sharedMaterial == group.physicMaterial;
			default: return false;
		}
	}

	private static MeshRenderer FindMeshRenderer(GameObject target)
	{
		var mesh = target.GetComponentInChildren<MeshRenderer>();
		return mesh != null ? mesh : target.GetComponentInParent<MeshRenderer>();
	}
}
