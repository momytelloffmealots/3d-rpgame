using UnityEngine;
using FMODUnity;
using FMOD.Studio;

/// <summary>
/// Điều khiển chuyển động lắc đầu khi bước (Head Bob), bước chân 3D theo bề mặt + tốc độ chạy (CapsLock),
/// và âm thanh tiếp đất biến thiên theo vận tốc rơi.
/// Cơ chế FMOD Surface Footsteps (3 bước):
///   1. Bắn tia Raycast xuống dưới chân để đọc Tag bề mặt (Ground, Grass, Wood, water).
///   2. Ánh xạ Tag sang giá trị số (0..3) tương ứng với Parameter "Surface" trong FMOD Studio.
///   3. Điều chỉnh tần suất, âm lượng & cao độ theo trạng thái Đi bộ / Chạy nhanh [CapsLock] hoặc vận tốc tiếp đất.
/// </summary>
public class FirstPersonHeadBob : MonoBehaviour
{
    [SerializeField] Transform head;

    [SerializeField] float headBobFrequency = 1.5f;
    [SerializeField] float headBobHeight = 0.3f;
    [SerializeField] float headBobSwayAngle = 0.5f;
    [SerializeField] float headBobSideMovement = 0.05f;
    [SerializeField] float bobHeightSpeedMultiplier = 0.3f;
    [SerializeField] float bobStrideSpeedLengthen = 0.3f;

    [SerializeField] float jumpLandMove = 3;
    [SerializeField] float jumpLandTilt = 60;

    [SerializeField] AudioClip jumpSound;
    [SerializeField] AudioClip landSound;

    FirstPersonCharacter character;
    AudioSource cachedAudioSource;
    Rigidbody cachedRigidbody;
    Vector3 originalLocalPos;

    float headBobCycle = 0;
    float headBobFade = 0;

    float springPos = 0;
    float springVelocity = 0;
    float springElastic = 1.1f;
    float springDampen = 0.8f;
    float springVelocityThreshold = 0.05f;
    float springPositionThreshold = 0.05f;

    Vector3 prevPosition;
    Vector3 prevVelocity = Vector3.zero;
    bool prevGrounded = true;
    float peakFallSpeed = 0f;

    [Header("=== FMOD FOOTSTEPS ===")]
    public EventReference footstepsound;
    public float TimeInterval = 0.3f;
    public float TimeElapse = 0f;

    [Header("=== SPRINT FOOTSTEPS (CAPSLOCK) ===")]
    [Tooltip("Nhịp bước khi bật chạy nhanh [CapsLock] (nhỏ hơn = bước dồn dập hơn)")]
    public float sprintStepInterval = 0.22f;
    public float walkVolume = 0.85f;
    public float sprintVolume = 1.25f;
    public Vector2 walkPitchRange = new Vector2(0.95f, 1.03f);
    public Vector2 sprintPitchRange = new Vector2(1.06f, 1.16f);

    [Header("=== LANDING IMPACT AUDIO ===")]
    [Tooltip("Vận tốc rơi (m/s) bắt đầu tính tiếng tiếp đất nhẹ -> nặng")]
    public float minImpactSpeed = 2.0f;
    public float maxImpactSpeed = 16.0f;
    public float minLandVolume = 0.35f;
    public float maxLandVolume = 1.45f;
    public float maxLandPitch = 1.12f;
    public float minLandPitch = 0.72f;

    public string CurrentSurfaceName { get; private set; } = "Ground";
    public float LastLandingSpeed { get; private set; }
    public float LastLandingIntensity { get; private set; }
    public bool IsSprinting => character != null && character.IsSprinting;

    void Start()
    {
        if (head != null) originalLocalPos = head.localPosition;
        character = GetComponent<FirstPersonCharacter>();
        cachedRigidbody = GetComponent<Rigidbody>();

        cachedAudioSource = GetComponent<AudioSource>();
        if (cachedAudioSource == null)
        {
            cachedAudioSource = gameObject.AddComponent<AudioSource>();
        }

        if (cachedRigidbody != null)
        {
            prevPosition = cachedRigidbody.position;
        }
    }

    void FixedUpdate()
    {
        if (cachedRigidbody == null || character == null) return;

        float dt = Time.deltaTime;
        if (dt <= 0.00001f) return;

        Vector3 velocity = (cachedRigidbody.position - prevPosition) / dt;
        Vector3 velocityChange = velocity - prevVelocity;
        prevPosition = cachedRigidbody.position;
        prevVelocity = velocity;

        // Mô phỏng lò xo theo phương thẳng đứng khi nhảy / tiếp đất
        springVelocity -= velocityChange.y;
        springVelocity -= springPos * springElastic;
        springVelocity *= springDampen;
        springPos += springVelocity * dt;
        springPos = Mathf.Clamp(springPos, -.3f, .3f);

        if (Mathf.Abs(springVelocity) < springVelocityThreshold && Mathf.Abs(springPos) < springPositionThreshold)
        {
            springVelocity = 0;
            springPos = 0;
        }

        float flatVelocity = new Vector3(velocity.x, 0, velocity.z).magnitude;
        float strideLengthen = 1 + (flatVelocity * bobStrideSpeedLengthen);
        headBobCycle += (flatVelocity / strideLengthen) * (dt / headBobFrequency);

        float bobFactor = Mathf.Sin(headBobCycle * Mathf.PI * 2);
        float bobSwayFactor = Mathf.Sin(headBobCycle * Mathf.PI * 2 + Mathf.PI * .5f);
        bobFactor = 1 - (bobFactor * .5f + 1);
        bobFactor *= bobFactor;

        headBobFade = Mathf.Lerp(headBobFade, flatVelocity < 0.1f ? 0f : 1f, dt);

        if (head != null)
        {
            float speedHeightFactor = 1 + (flatVelocity * bobHeightSpeedMultiplier);
            float xPos = -headBobSideMovement * bobSwayFactor;
            float yPos = springPos * jumpLandMove + bobFactor * headBobHeight * headBobFade * speedHeightFactor;
            float xTilt = -springPos * jumpLandTilt;
            float zTilt = bobSwayFactor * headBobSwayAngle * headBobFade;
            head.localPosition = originalLocalPos + new Vector3(xPos, yPos, 0);
            head.localRotation = Quaternion.Euler(xTilt, 0, zTilt);
        }

        // Xử lý âm thanh Nhảy / Tiếp đất theo vận tốc rơi / Bước chân theo chế độ Đi bộ vs Chạy nhanh
        if (character.grounded)
        {
            if (!prevGrounded)
            {
                float impactNorm = Mathf.Clamp01(Mathf.InverseLerp(minImpactSpeed, maxImpactSpeed, peakFallSpeed));
                LastLandingSpeed = peakFallSpeed;
                LastLandingIntensity = impactNorm;
                peakFallSpeed = 0f;

                if (landSound != null && cachedAudioSource != null)
                {
                    cachedAudioSource.pitch = Mathf.Lerp(maxLandPitch, minLandPitch, impactNorm);
                    cachedAudioSource.PlayOneShot(landSound, Mathf.Lerp(minLandVolume, maxLandVolume, impactNorm) *
                        AudioManager.UnitySfxGain(AudioCategory.Movement));
                }

                // Phát thêm tiếng va chạm bề mặt qua FMOD theo đúng chất liệu đất/cỏ/gỗ/nước
                PlayFootstepWithSurface(isLanding: true, impactIntensity: impactNorm);
            }
            else if (flatVelocity > 0.1f)
            {
                float stepInterval = character.IsSprinting
                    ? Mathf.Min(sprintStepInterval, TimeInterval)
                    : TimeInterval;

                TimeElapse -= dt;
                if (TimeElapse <= 0f)
                {
                    PlayFootstepWithSurface(isLanding: false, impactIntensity: 0f);
                    TimeElapse = stepInterval;
                }
            }
            else
            {
                TimeElapse = 0f;
            }
            prevGrounded = true;
        }
        else
        {
            if (prevGrounded)
            {
                peakFallSpeed = 0f;
                if (jumpSound != null && cachedAudioSource != null)
                {
                    cachedAudioSource.pitch = Random.Range(0.96f, 1.04f);
                    cachedAudioSource.PlayOneShot(jumpSound, 0.9f * AudioManager.UnitySfxGain(AudioCategory.Movement));
                }
            }

            // Ghi nhận vận tốc rơi lớn nhất trên không
            float downwardSpeed = -cachedRigidbody.linearVelocity.y;
            if (downwardSpeed > peakFallSpeed)
            {
                peakFallSpeed = downwardSpeed;
            }

            prevGrounded = false;
        }
    }

    /// <summary>
    /// Phát âm thanh bước chân / tiếp đất FMOD tự động đổi chất liệu theo bề mặt dưới chân nhân vật,
    /// đồng thời biến thiên âm lượng & cao độ theo chạy nhanh [CapsLock] hoặc vận tốc rơi.
    /// </summary>
    void PlayFootstepWithSurface(bool isLanding, float impactIntensity)
    {
        // Bước 1: Bắn tia Raycast thẳng xuống để kiểm tra bề mặt đang đứng
        float surfaceValue = 0f; // 0 = Carpet / Ground mặc định trong FMOD
        string surfaceLabel = "Ground";
        if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, 2.2f, ~0, QueryTriggerInteraction.Ignore))
        {
            // Bước 2: Quy đổi Tag Unity -> giá trị Parameter "Surface" của FMOD Studio
            switch (hit.collider.tag)
            {
                case "Grass":
                    surfaceValue = 1f;
                    surfaceLabel = "Grass";
                    break;
                case "Wood":
                    surfaceValue = 2f;
                    surfaceLabel = "Wood";
                    break;
                case "water":
                    surfaceValue = 3f;
                    surfaceLabel = "Water";
                    break;
                case "Ground":
                default:
                    surfaceValue = 0f;
                    surfaceLabel = "Ground";
                    break;
            }
        }
        CurrentSurfaceName = surfaceLabel;

        float gain = AudioManager.CategoryGain(AudioCategory.Movement);
        if (footstepsound.IsNull || gain <= 0f) return;

        // Bước 3: Tạo EventInstance 3D tại vị trí nhân vật, truyền tham số Surface + Volume/Pitch rồi phát
        EventInstance footstepInst = RuntimeManager.CreateInstance(footstepsound);
        footstepInst.set3DAttributes(RuntimeUtils.To3DAttributes(gameObject));
        footstepInst.setParameterByName("Surface", surfaceValue);

        if (isLanding)
        {
            footstepInst.setVolume(gain * Mathf.Lerp(0.7f, 1.55f, impactIntensity));
            footstepInst.setPitch(Mathf.Lerp(1.06f, 0.78f, impactIntensity));
        }
        else if (character != null && character.IsSprinting)
        {
            footstepInst.setVolume(gain * sprintVolume);
            footstepInst.setPitch(Random.Range(sprintPitchRange.x, sprintPitchRange.y));
        }
        else
        {
            footstepInst.setVolume(gain * walkVolume);
            footstepInst.setPitch(Random.Range(walkPitchRange.x, walkPitchRange.y));
        }

        footstepInst.start();
        footstepInst.release();
    }
}
