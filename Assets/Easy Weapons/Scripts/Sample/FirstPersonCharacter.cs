using System.Collections.Generic;
using UnityEngine;

public class FirstPersonCharacter : MonoBehaviour
{
	[SerializeField] private float runSpeed = 8f;                                       // The speed at which we want the character to move
	[SerializeField] private float strafeSpeed = 4f;                                    // The speed at which we want the character to be able to strafe
	[SerializeField] private float jumpPower = 5f;                                      // The power behind the characters jump. increase for higher jumps

	[SerializeField] private AdvancedSettings advanced = new AdvancedSettings();        // The container for the advanced settings
	[SerializeField] private bool lockCursor = true;

	[Header("Sprint (CapsLock)")]
	public KeyCode sprintToggleKey = KeyCode.CapsLock;
	public float sprintSpeedMultiplier = 1.65f;

	[Header("Ground & Jump Stability")]
	[SerializeField] private float maxSlopeAngle = 55f;
	[SerializeField] private float groundCheckTolerance = 0.10f;
	[SerializeField] private float coyoteTime = 0.10f;
	[SerializeField] private float jumpBufferTime = 0.12f;
	[SerializeField] private float jumpGroundLockTime = 0.15f;

	[System.Serializable]
	public class AdvancedSettings
	{
		public float gravityMultiplier = 1f;                                            // Changes the way gravity effect the player
		public PhysicsMaterial zeroFrictionMaterial;                                    // Material used for zero friction simulation
		public PhysicsMaterial highFrictionMaterial;                                    // Material used for high friction (stop sliding down slopes)
		public float groundStickyEffect = 5f;                                           // Legacy setting kept for serialization compatibility
	}

	private CapsuleCollider capsule;
	private Rigidbody rb;
	private PhysicsMaterial runtimeZeroFriction;
	private PhysicsMaterial runtimeHighFriction;

	public bool grounded { get; private set; }
	public bool IsSprinting { get; private set; }
	public float CurrentHorizontalSpeed { get; private set; }
	private Vector3 groundNormal = Vector3.up;
	private Vector2 input;

	private float coyoteTimer;
	private float jumpBufferTimer;
	private float jumpLockTimer;
	private readonly List<Vector3> wallNormals = new List<Vector3>(8);

	void Awake()
	{
		capsule = GetComponent<CapsuleCollider>();
		rb = GetComponent<Rigidbody>();
		grounded = true;

		if (rb != null)
		{
			rb.freezeRotation = true;
			if (rb.collisionDetectionMode == CollisionDetectionMode.Discrete)
			{
				rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
			}
		}

		EnsurePhysicsMaterials();

		if (GameFlowManager.Instance == null)
		{
			if (lockCursor)
			{
				Cursor.lockState = CursorLockMode.Locked;
				Cursor.visible = false;
			}
			else
			{
				Cursor.lockState = CursorLockMode.None;
				Cursor.visible = true;
			}
		}
	}

	void OnEnable()
	{
		wallNormals.Clear();
		jumpBufferTimer = 0f;
		jumpLockTimer = 0f;
	}

	void OnDisable()
	{
		wallNormals.Clear();
		jumpBufferTimer = 0f;
		IsSprinting = false;
		CurrentHorizontalSpeed = 0f;

		if (GameFlowManager.Instance == null)
		{
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
		}
	}

	void OnDestroy()
	{
		if (runtimeZeroFriction != null) Destroy(runtimeZeroFriction);
		if (runtimeHighFriction != null) Destroy(runtimeHighFriction);
	}

	private void EnsurePhysicsMaterials()
	{
		if (advanced.zeroFrictionMaterial == null)
		{
			runtimeZeroFriction = new PhysicsMaterial("FPS_ZeroFriction_Runtime")
			{
				dynamicFriction = 0f,
				staticFriction = 0f,
				bounciness = 0f,
				frictionCombine = PhysicsMaterialCombine.Minimum,
				bounceCombine = PhysicsMaterialCombine.Minimum
			};
			advanced.zeroFrictionMaterial = runtimeZeroFriction;
		}

		if (advanced.highFrictionMaterial == null)
		{
			runtimeHighFriction = new PhysicsMaterial("FPS_HighFriction_Runtime")
			{
				dynamicFriction = 1f,
				staticFriction = 1f,
				bounciness = 0f,
				frictionCombine = PhysicsMaterialCombine.Maximum,
				bounceCombine = PhysicsMaterialCombine.Minimum
			};
			advanced.highFrictionMaterial = runtimeHighFriction;
		}
	}

	void Update()
	{
		if (GameFlowManager.IsPlaying)
		{
			if (Input.GetKeyDown(sprintToggleKey))
			{
				IsSprinting = !IsSprinting;
			}

			if (Input.GetButtonDown("Jump"))
			{
				jumpBufferTimer = jumpBufferTime;
			}

			if (Input.GetMouseButtonUp(0))
			{
				Cursor.lockState = CursorLockMode.Locked;
				Cursor.visible = false;
			}
		}

		if (GameFlowManager.Instance == null && Input.GetKeyDown(KeyCode.Escape))
		{
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
		}
	}

	private void OnCollisionStay(Collision collision)
	{
		if (collision == null || collision.collider == null || collision.collider.isTrigger) return;

		int count = collision.contactCount;
		for (int i = 0; i < count; i++)
		{
			Vector3 normal = collision.GetContact(i).normal;
			// Chỉ ghi nhận mặt tường dựng đứng (không tính sàn hoặc trần) để tránh kẹt tường/góc khi nhảy
			if (normal.y > -0.45f && normal.y < 0.45f)
			{
				Vector3 horiz = new Vector3(normal.x, 0f, normal.z);
				if (horiz.sqrMagnitude > 0.001f)
				{
					wallNormals.Add(horiz.normalized);
				}
			}
		}
	}

	public void FixedUpdate()
	{
		if (rb == null || capsule == null) return;

		float dt = Time.fixedDeltaTime;
		if (jumpLockTimer > 0f) jumpLockTimer = Mathf.Max(0f, jumpLockTimer - dt);
		if (jumpBufferTimer > 0f) jumpBufferTimer = Mathf.Max(0f, jumpBufferTimer - dt);

		// 1. Kiểm tra chạm đất bằng SphereCast (bỏ qua collider của chính Player & lọc góc dốc)
		CheckGrounded();

		if (grounded)
		{
			coyoteTimer = coyoteTime;
		}
		else if (coyoteTimer > 0f)
		{
			coyoteTimer = Mathf.Max(0f, coyoteTimer - dt);
		}

		// 2. Đọc input di chuyển
		float h = Input.GetAxis("Horizontal");
		float v = Input.GetAxis("Vertical");
		input = new Vector2(h, v);
		if (input.sqrMagnitude > 1f) input.Normalize();

		float speedMult = IsSprinting ? sprintSpeedMultiplier : 1f;
		Vector3 desiredMove = transform.forward * input.y * (runSpeed * speedMult) + transform.right * input.x * (strafeSpeed * speedMult);

		// 3. Tránh đâm kẹt vào tường / góc vuông khi di chuyển hoặc đang nhảy trên không
		if (wallNormals.Count > 0 && desiredMove.sqrMagnitude > 0.0001f)
		{
			desiredMove = ResolveWallBlocking(desiredMove);
		}

		float yv = rb.linearVelocity.y;

		// 4. Xử lý nhảy (có Jump Buffer + Coyote Time + khóa ground check ngắn sau khi cất cánh)
		bool wantsJump = jumpBufferTimer > 0f || (grounded && Input.GetButton("Jump") && jumpLockTimer <= 0f);
		bool canJump = (grounded || coyoteTimer > 0f) && jumpLockTimer <= 0f;

		if (canJump && wantsJump)
		{
			yv = jumpPower;
			grounded = false;
			groundNormal = Vector3.up;
			coyoteTimer = 0f;
			jumpBufferTimer = 0f;
			jumpLockTimer = jumpGroundLockTime;
		}

		// 5. Chiếu vận tốc theo độ dốc khi đang đứng trên sàn để leo dốc/bậc mượt mà và không bị lơ lửng
		Vector3 finalVelocity;
		if (grounded && desiredMove.sqrMagnitude > 0.0001f)
		{
			Vector3 slopeMove = Vector3.ProjectOnPlane(desiredMove, groundNormal);
			if (slopeMove.sqrMagnitude > 0.0001f)
			{
				slopeMove = slopeMove.normalized * desiredMove.magnitude;
			}
			float finalY = slopeMove.y > 0.01f
				? Mathf.Max(yv, slopeMove.y)
				: Mathf.Min(yv, slopeMove.y);
			finalVelocity = new Vector3(slopeMove.x, finalY, slopeMove.z);
		}
		else
		{
			finalVelocity = new Vector3(desiredMove.x, yv, desiredMove.z);
		}

		rb.linearVelocity = finalVelocity;
		CurrentHorizontalSpeed = new Vector2(finalVelocity.x, finalVelocity.z).magnitude;

		// 6. Chuyển PhysicsMaterial: 0 ma sát khi di chuyển/trên không để không dính tường, ma sát cao khi đứng yên trên dốc
		if (desiredMove.sqrMagnitude > 0.001f || !grounded)
		{
			capsule.material = advanced.zeroFrictionMaterial;
		}
		else
		{
			capsule.material = advanced.highFrictionMaterial;
		}

		// 7. Trọng lực bổ sung (chỉ áp dụng khi đang trên không để tránh ép dính sàn gây kẹt cạnh)
		if (!grounded && !Mathf.Approximately(advanced.gravityMultiplier, 1f))
		{
			rb.AddForce(Physics.gravity * (advanced.gravityMultiplier - 1f), ForceMode.Acceleration);
		}

		wallNormals.Clear();
	}

	private Vector3 ResolveWallBlocking(Vector3 move)
	{
		Vector3 adjusted = move;
		for (int i = 0; i < wallNormals.Count; i++)
		{
			Vector3 n = wallNormals[i];
			float intoWall = Vector3.Dot(adjusted, n);
			if (intoWall < 0f)
			{
				adjusted -= n * intoWall;
			}
		}

		// Nếu kẹt giữa 2 mặt tường tạo góc hẹp/vuông, không ép vận tốc ngang đâm sâu vào góc
		if (wallNormals.Count > 1)
		{
			for (int i = 0; i < wallNormals.Count; i++)
			{
				if (Vector3.Dot(adjusted, wallNormals[i]) < -0.01f)
				{
					return Vector3.zero;
				}
			}
		}

		return adjusted;
	}

	private void CheckGrounded()
	{
		if (jumpLockTimer > 0f)
		{
			grounded = false;
			groundNormal = Vector3.up;
			return;
		}

		float scaleY = Mathf.Abs(transform.lossyScale.y);
		float scaleXZ = Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));

		float radius = Mathf.Max(0.05f, capsule.radius * scaleXZ);
		float height = Mathf.Max(radius * 2f, capsule.height * scaleY);
		float halfHeight = height * 0.5f;

		float castRadius = radius * 0.88f;
		Vector3 worldCenter = transform.TransformPoint(capsule.center);
		// Bắt đầu từ tâm capsule để tránh đâm trần và tránh overlap sàn ngay điểm xuất phát
		Vector3 origin = worldCenter + Vector3.up * 0.04f;
		float extraDist = grounded ? (groundCheckTolerance + 0.08f) : groundCheckTolerance;
		float castDistance = Mathf.Max(0.05f, (halfHeight - castRadius) + 0.04f + extraDist);

		RaycastHit[] hits = Physics.SphereCastAll(origin, castRadius, Vector3.down, castDistance, ~0, QueryTriggerInteraction.Ignore);

		bool foundGround = false;
		float bestDistance = float.MaxValue;
		Vector3 bestNormal = Vector3.up;
		float minGroundNormalY = Mathf.Cos(maxSlopeAngle * Mathf.Deg2Rad);

		for (int i = 0; i < hits.Length; i++)
		{
			RaycastHit hit = hits[i];
			if (hit.collider == null || hit.collider.isTrigger) continue;
			if (hit.collider.transform.IsChildOf(transform)) continue;
			if (hit.distance <= 0f && hit.point == Vector3.zero) continue;
			if (hit.normal.y < minGroundNormalY) continue;

			if (hit.distance < bestDistance)
			{
				bestDistance = hit.distance;
				bestNormal = hit.normal;
				foundGround = true;
			}
		}

		grounded = foundGround;
		groundNormal = foundGround ? bestNormal : Vector3.up;

		Debug.DrawRay(origin, Vector3.down * (castDistance + castRadius), grounded ? Color.green : Color.red);
	}
}
