using UnityEngine;

/// <summary>
/// Phát âm thanh vỏ đạn rơi theo bề mặt va chạm.
/// Cơ chế:
///   1. Đọc Tag của vật thể vừa va chạm (ưu tiên Tag khớp chính xác -> "Any" -> "Untagged").
///   2. Chọn ngẫu nhiên 1 AudioClip trong danh sách của bề mặt đó và random nhẹ Pitch để tránh lặp âm đơn điệu.
///   3. Có cooldown ngắn để tránh phát dồn nhiều lần khi vỏ đạn nảy liên tiếp trên sàn.
/// </summary>
public class SurfaceInteractionAudio : MonoBehaviour
{
    [System.Serializable]
    public class SurfaceAudio
    {
        [Tooltip("Nhập tên Tag (VD: Ground, Wood). Nhập 'Any' để phát khi chạm bất kỳ bề mặt nào.")]
        public string targetTag = "Any";

        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 1f;
        [Range(-1.2f, 1.2f)] public float minPitch = 0.95f;
        [Range(0, 1.2f)] public float maxPitch = 1.05f;
    }

    [Header("Audio")]
    public AudioSource audioSource;
    public SurfaceAudio[] surfaces;
    [Tooltip("Thời gian nghỉ tối thiểu giữa 2 lần phát khi vật thể nảy liên tiếp")]
    public float collisionCooldown = 0.05f;

    private float lastPlayTime = -1f;

    private void OnCollisionEnter(Collision collision)
    {
        // Mỗi lần vỏ đạn chạm vật khác sẽ vào đây. Bỏ qua các lần nảy quá sát nhau để tránh chồng tiếng.
        if (Time.time < lastPlayTime + collisionCooldown) return;
        lastPlayTime = Time.time;

        if (audioSource == null) return;

        // Lấy Tag của vật mà vỏ đạn vừa đụng.
        SurfaceAudio data = GetSurfaceAudio(collision.gameObject.tag);
        if (data == null || data.clips == null || data.clips.Length == 0) return;

        AudioClip clip = data.clips[Random.Range(0, data.clips.Length)];
        if (clip == null) return;

        // Random nhẹ cao độ (Pitch) giúp tiếng va chạm tự nhiên hơn
        audioSource.pitch = Random.Range(data.minPitch, data.maxPitch);
        // Âm lượng theo chất liệu được nhân với mức SFX chung và mức riêng của vỏ đạn.
        audioSource.PlayOneShot(clip, data.volume * AudioManager.UnitySfxGain(AudioCategory.Casings));
    }

    private SurfaceAudio GetSurfaceAudio(string tag)
    {
        SurfaceAudio any = null;
        SurfaceAudio untagged = null;
        if (surfaces == null) return null;
        foreach (var surface in surfaces)
        {
            if (surface == null) continue;
            if (surface.targetTag == tag) return surface;
            if (surface.targetTag == "Any" && any == null) any = surface;
            if (surface.targetTag == "Untagged" && untagged == null) untagged = surface;
        }
        return any ?? untagged;
    }
}
