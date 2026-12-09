using UnityEngine;
using FMODUnity;
using System.Collections;

public class RollingDoor : MonoBehaviour
{
    [Header("FMOD Audio")]
    [Tooltip("Kéo Event âm thanh kéo cửa cuốn vào đây")]
    public EventReference doorSoundEvent;

    [Header("Cài đặt Cửa")]
    [Tooltip("Khoảng cách cửa sẽ trượt lên cao bao nhiêu mét")]
    public float moveDistance = 2f;
    public float animationSpeed = 5f;  // Tốc độ cửa cuộn lên/xuống

    private bool isOpen = false;
    private Vector3 closedPosition;
    private Vector3 openPosition;
    private Coroutine doorCoroutine;

    private void Awake()
    {
        closedPosition = transform.position;
        openPosition = closedPosition + Vector3.up * moveDistance;
    }

    public void ToggleDoor()
    {
        isOpen = !isOpen;

        // PlayOneShotAttached: Gắn nguồn âm 3D bám theo GameObject cửa khi cửa đang trượt lên/xuống
        if (!doorSoundEvent.IsNull)
        {
            RuntimeManager.PlayOneShotAttached(doorSoundEvent, gameObject);
        }

        // Chạy hiệu ứng trượt
        if (doorCoroutine != null) StopCoroutine(doorCoroutine);

        doorCoroutine = StartCoroutine(AnimateDoor(isOpen ? openPosition : closedPosition));
    }

    private IEnumerator AnimateDoor(Vector3 target)
    {
        while (animationSpeed > 0f && Vector3.Distance(transform.position, target) > 0.01f)
        {
            transform.position = Vector3.Lerp(transform.position, target, Time.deltaTime * animationSpeed);
            yield return null;
        }
        transform.position = target;
        doorCoroutine = null;
    }
}
