using UnityEngine;

/// <summary>
/// Vùng vang âm (Reverb Zone) gắn thủ công lên các khu vực như Hangar hoặc Container.
/// Khi người chơi bước vào Trigger, tự động kích hoạt FMOD Reverb Snapshot tương ứng
/// (và bật kèm Unity AudioReverbZone nếu có trên cùng GameObject).
/// </summary>
[RequireComponent(typeof(Collider))]
public class AudioReverbZoneTrigger : MonoBehaviour
{
    public enum ReverbPreset
    {
        CaveReverb,   // Phù hợp Hangar / Nhà xưởng lớn (snapshot:/Reverb/Cave Reverb)
        SewerReverb,  // Phù hợp Container / Hầm kín (snapshot:/Reverb/Sewer Reverb)
        Custom        // Tự nhập đường dẫn Snapshot riêng
    }

    [Header("=== CẤU HÌNH VÙNG VANG ÂM ===")]
    [Tooltip("Tên hiển thị của khu vực trên HUD Telemetry [F2]")]
    public string zoneName = "Hangar Reverb";

    public ReverbPreset preset = ReverbPreset.CaveReverb;

    [Tooltip("Chỉ dùng khi Preset = Custom")]
    public string customSnapshotPath = "snapshot:/Reverb/Cave Reverb";

    [Header("=== UNITY REVERB (TÙY CHỌN) ===")]
    [Tooltip("Tự động bật/tắt AudioReverbZone của Unity (nếu có) để các súng AudioSource cũng có độ vang")]
    public AudioReverbZone unityReverbZone;

    private bool playerInside;

    public string SnapshotPath
    {
        get
        {
            switch (preset)
            {
                case ReverbPreset.CaveReverb: return "snapshot:/Reverb/Cave Reverb";
                case ReverbPreset.SewerReverb: return "snapshot:/Reverb/Sewer Reverb";
                default: return customSnapshotPath;
            }
        }
    }

    private void Reset()
    {
        var col = GetComponent<Collider>();
        if (col != null) col.isTrigger = true;
        unityReverbZone = GetComponent<AudioReverbZone>();
    }

    private void Awake()
    {
        var col = GetComponent<Collider>();
        if (col != null && !col.isTrigger) col.isTrigger = true;

        if (unityReverbZone == null) unityReverbZone = GetComponent<AudioReverbZone>();
        if (unityReverbZone != null) unityReverbZone.enabled = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsPlayerCollider(other)) return;
        playerInside = true;
        if (unityReverbZone != null) unityReverbZone.enabled = true;
        // Trigger báo người chơi đã vào vùng. AudioSnapshotController chọn hiệu ứng vang cần bật.
        if (AudioSnapshotController.Instance != null)
        {
            AudioSnapshotController.Instance.EnterReverbZone(this);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsPlayerCollider(other)) return;
        LeaveZone();
    }

    private void OnDisable()
    {
        LeaveZone();
    }

    private void OnDestroy()
    {
        LeaveZone();
    }

    private void LeaveZone()
    {
        if (!playerInside) return;
        playerInside = false;
        if (unityReverbZone != null) unityReverbZone.enabled = false;
        if (AudioSnapshotController.Instance != null)
        {
            AudioSnapshotController.Instance.ExitReverbZone(this);
        }
    }

    private static bool IsPlayerCollider(Collider other)
    {
        if (other == null) return false;
        return other.GetComponentInParent<PlayerHealth>() != null
            || other.GetComponentInParent<FirstPersonCharacter>() != null;
    }

    private void OnDrawGizmos()
    {
        DrawZoneGizmo(selected: false);
    }

    private void OnDrawGizmosSelected()
    {
        DrawZoneGizmo(selected: true);
    }

    private void DrawZoneGizmo(bool selected)
    {
        Color baseColor = preset == ReverbPreset.SewerReverb
            ? new Color(1f, 0.68f, 0.15f, 1f)   // Vàng hổ phách cho Container/Hầm
            : new Color(0.15f, 0.85f, 1f, 1f);  // Xanh cyan cho Hangar/Nhà xưởng

        Gizmos.matrix = transform.localToWorldMatrix;

        var box = GetComponent<BoxCollider>();
        if (box != null)
        {
            Gizmos.color = new Color(baseColor.r, baseColor.g, baseColor.b, selected ? 0.28f : 0.12f);
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.color = new Color(baseColor.r, baseColor.g, baseColor.b, selected ? 0.95f : 0.55f);
            Gizmos.DrawWireCube(box.center, box.size);
            return;
        }

        var sphere = GetComponent<SphereCollider>();
        if (sphere != null)
        {
            Gizmos.color = new Color(baseColor.r, baseColor.g, baseColor.b, selected ? 0.28f : 0.12f);
            Gizmos.DrawSphere(sphere.center, sphere.radius);
            Gizmos.color = new Color(baseColor.r, baseColor.g, baseColor.b, selected ? 0.95f : 0.55f);
            Gizmos.DrawWireSphere(sphere.center, sphere.radius);
        }
    }
}
