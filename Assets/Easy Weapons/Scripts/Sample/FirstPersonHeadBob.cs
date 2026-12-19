using UnityEngine;
using FMODUnity;
using FMOD.Studio;

// Tạo chuyển động camera và phát tiếng bước chân, rời mặt đất, tiếp đất.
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
    // Số giây còn lại trước bước tiếp theo.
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

        // Đo chuyển động ngang thật của Rigidbody để tính nhịp bước.
        float flatSpeed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
        UpdateHeadBob(flatSpeed, velocityChange.y, dt);
        UpdateMovementAudio(flatSpeed, dt);
    }

    private void UpdateHeadBob(float flatSpeed, float verticalVelocityChange, float dt)
    {
        // Mô phỏng lò xo để camera nhún khi nhảy hoặc tiếp đất.
        springVelocity -= verticalVelocityChange;
        springVelocity -= springPos * springElastic;
        springVelocity *= springDampen;
        springPos += springVelocity * dt;
        springPos = Mathf.Clamp(springPos, -.3f, .3f);

        if (Mathf.Abs(springVelocity) < springVelocityThreshold && Mathf.Abs(springPos) < springPositionThreshold)
        {
            springVelocity = 0;
            springPos = 0;
        }

        float strideLengthen = 1 + (flatSpeed * bobStrideSpeedLengthen);
        headBobCycle += (flatSpeed / strideLengthen) * (dt / headBobFrequency);

        float bobFactor = Mathf.Sin(headBobCycle * Mathf.PI * 2);
        float bobSwayFactor = Mathf.Sin(headBobCycle * Mathf.PI * 2 + Mathf.PI * .5f);
        bobFactor = 1 - (bobFactor * .5f + 1);
        bobFactor *= bobFactor;

        headBobFade = Mathf.Lerp(headBobFade, flatSpeed < 0.1f ? 0f : 1f, dt);

        if (head == null) return;

        float speedHeightFactor = 1 + (flatSpeed * bobHeightSpeedMultiplier);
        float xPos = -headBobSideMovement * bobSwayFactor;
        float yPos = springPos * jumpLandMove + bobFactor * headBobHeight * headBobFade * speedHeightFactor;
        float xTilt = -springPos * jumpLandTilt;
        float zTilt = bobSwayFactor * headBobSwayAngle * headBobFade;
        head.localPosition = originalLocalPos + new Vector3(xPos, yPos, 0);
        head.localRotation = Quaternion.Euler(xTilt, 0, zTilt);
    }

    private void UpdateMovementAudio(float flatSpeed, float dt)
    {
        bool wasGrounded = prevGrounded;
        prevGrounded = character.grounded;

        // So sánh hai lần cập nhật để bắt đúng lúc rời đất hoặc tiếp đất.
        if (!prevGrounded)
        {
            TrackAirborneMovement(wasGrounded);
            return;
        }

        if (!wasGrounded)
        {
            PlayLanding();
            return;
        }

        if (flatSpeed <= 0.1f)
        {
            // Đặt lại bộ đếm khi đứng yên để phát bước đầu ngay khi đi tiếp.
            TimeElapse = 0f;
            return;
        }

        TimeElapse -= dt;
        if (TimeElapse > 0f) return;

        bool sprinting = IsSprinting;
        Vector2 pitchRange = sprinting ? sprintPitchRange : walkPitchRange;
        // Bộ đếm vừa hết đợi thì gọi phát một tiếng bước qua FMOD, theo nhịp đi hoặc chạy hiện tại.
        PlaySurfaceSound(sprinting ? sprintVolume : walkVolume, pitchRange);
        TimeElapse = sprinting ? Mathf.Min(sprintStepInterval, TimeInterval) : TimeInterval;
    }

    private void TrackAirborneMovement(bool justLeftGround)
    {
        if (justLeftGround)
        {
            peakFallSpeed = 0f;
            // Nhánh này cũng chạy khi bước hụt khỏi mép sàn.
            if (jumpSound != null && cachedAudioSource != null)
            {
                cachedAudioSource.pitch = Random.Range(0.96f, 1.04f);
                // Lúc vừa rời mặt đất, Unity phát jumpSound nếu clip đã được gán.
                cachedAudioSource.PlayOneShot(jumpSound, 0.9f * AudioManager.UnitySfxGain(AudioCategory.Movement));
            }
        }

        // Trục Y âm khi rơi. Đổi dấu để lưu tốc độ rơi lớn nhất dưới dạng số dương.
        peakFallSpeed = Mathf.Max(peakFallSpeed, -cachedRigidbody.linearVelocity.y);
    }

    private void PlayLanding()
    {
        // Quy đổi tốc độ rơi sang mức 0–1. Rơi nhanh hơn thì tiếng to và trầm hơn.
        float intensity = Mathf.InverseLerp(minImpactSpeed, maxImpactSpeed, peakFallSpeed);
        LastLandingSpeed = peakFallSpeed;
        LastLandingIntensity = intensity;
        peakFallSpeed = 0f;

        if (landSound != null && cachedAudioSource != null)
        {
            cachedAudioSource.pitch = Mathf.Lerp(maxLandPitch, minLandPitch, intensity);
            float volume = Mathf.Lerp(minLandVolume, maxLandVolume, intensity);
            // Unity phát lớp tiếng tiếp đất chung. Dòng gọi PlaySurfaceSound bên dưới thêm lớp âm theo bề mặt.
            cachedAudioSource.PlayOneShot(landSound, volume * AudioManager.UnitySfxGain(AudioCategory.Movement));
        }

        // Ghép tiếng tiếp đất của Unity với tiếng bề mặt từ FMOD.
        PlaySurfaceSound(Mathf.Lerp(0.7f, 1.55f, intensity), Vector2.one * Mathf.Lerp(1.06f, 0.78f, intensity));
    }

    private (float value, string label) DetectSurface()
    {
        // Tia bắn từ nhân vật xuống dưới. hit.collider là Collider trúng tia.
        if (!Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, 2.2f, ~0, QueryTriggerInteraction.Ignore))
            return (0f, "Ground");

        // Tag xác định số gửi cho FMOD. Tên bên cạnh dùng cho bảng thông tin âm thanh.
        float surfaceValue;
        string surfaceLabel;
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

        return (surfaceValue, surfaceLabel);
    }

    private void PlaySurfaceSound(float volume, Vector2 pitchRange)
    {
        var (surfaceValue, surfaceLabel) = DetectSurface();
        CurrentSurfaceName = surfaceLabel;

        // Bus FMOD đã áp dụng mức SFX chung. Ở đây chỉ nhân mức riêng của nhóm Movement.
        float gain = AudioManager.CategoryGain(AudioCategory.Movement);
        if (footstepsound.IsNull || gain <= 0f) return;

        // FMOD nhận vị trí 3D và giá trị Surface để chọn tiếng bề mặt.
        EventInstance step = RuntimeManager.CreateInstance(footstepsound);
        step.set3DAttributes(RuntimeUtils.To3DAttributes(gameObject));
        step.setParameterByName("Surface", surfaceValue);
        step.setVolume(gain * volume);
        step.setPitch(pitchRange.x == pitchRange.y ? pitchRange.x : Random.Range(pitchRange.x, pitchRange.y));
        // FMOD bắt đầu phát sau khi đã nhận vị trí, Surface, âm lượng và cao độ.
        step.start();
        step.release(); // FMOD tự dọn bản phát sau khi tiếng kết thúc.
    }
}
