using UnityEngine;

/// <summary>
/// Tạo chuyển động lia nhẹ mang cảm giác điện ảnh cho MenuCamera khi đứng ở Main Menu 3D.
/// </summary>
[RequireComponent(typeof(Camera))]
public class MenuCameraOrbit : MonoBehaviour
{
    [Header("=== CHUYỂN ĐỘNG CAMERA MENU ===")]
    public float yawAmplitude = 5.5f;
    public float pitchAmplitude = 1.4f;
    public float positionDrift = 0.55f;
    public float speed = 0.16f;

    private Camera cachedCamera;
    private Vector3 initialPosition;
    private Quaternion initialRotation;

    private void Awake()
    {
        cachedCamera = GetComponent<Camera>();
        initialPosition = transform.position;
        initialRotation = transform.rotation;
    }

    private void Update()
    {
        if (cachedCamera != null && !cachedCamera.enabled) return;

        float t = Time.unscaledTime * speed;
        float yaw = Mathf.Sin(t) * yawAmplitude;
        float pitch = Mathf.Cos(t * 0.7f) * pitchAmplitude;

        transform.rotation = initialRotation * Quaternion.Euler(pitch, yaw, 0f);
        transform.position = initialPosition +
                             transform.right * (Mathf.Sin(t * 0.85f) * positionDrift) +
                             transform.up * (Mathf.Sin(t * 1.15f) * (positionDrift * 0.25f));
    }
}
