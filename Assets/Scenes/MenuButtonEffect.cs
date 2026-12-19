using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Hiệu ứng tương tác hiện đại cho nút UI: Hover phóng nhẹ + đổi màu + nhấn lún + âm thanh Hover/Click.
/// Dùng unscaledDeltaTime để chạy mượt cả khi game đang Pause (Time.timeScale == 0).
/// </summary>
public class MenuButtonEffect : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
{
    [Header("Scale Effect")]
    public float hoverScale = 1.04f;
    public float bounceScale = 1.07f;
    public float pressScale = 0.96f;
    public float animationSpeed = 18f;

    [Header("Color Accent (Tùy chọn)")]
    public Graphic targetGraphic;
    public bool useColorTint = false;
    public Color normalColor = Color.white;
    public Color hoverColor = new Color(1f, 0.72f, 0.2f, 1f);
    public Color pressColor = new Color(0.85f, 0.55f, 0.1f, 1f);

    [Header("UI Audio")]
    public AudioSource audioSource;
    public AudioClip hoverSound;
    public AudioClip clickSound;
    [Range(0f, 1f)] public float hoverVolume = 0.65f;
    [Range(0f, 1f)] public float clickVolume = 0.85f;

    private RectTransform rectTransform;
    private Vector3 originalScale;
    private Coroutine animationCoroutine;
    private bool isPointerInside;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        if (rectTransform != null)
        {
            originalScale = rectTransform.localScale;
        }

        if (targetGraphic == null)
        {
            targetGraphic = GetComponent<Graphic>();
        }
    }

    private void OnEnable()
    {
        isPointerInside = false;
        if (rectTransform != null)
        {
            rectTransform.localScale = originalScale;
        }
        if (useColorTint && targetGraphic != null)
        {
            targetGraphic.color = normalColor;
        }
    }

    private void OnDisable()
    {
        isPointerInside = false;
        if (animationCoroutine != null)
        {
            StopCoroutine(animationCoroutine);
            animationCoroutine = null;
        }
        if (rectTransform != null)
        {
            rectTransform.localScale = originalScale;
        }
        if (useColorTint && targetGraphic != null)
        {
            targetGraphic.color = normalColor;
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isPointerInside = true;
        StartScaleAnimation(BounceAnimation());
        ApplyColor(hoverColor);
        // Trỏ chuột vừa vào nút thì gửi clip hover cho PlaySound.
        PlaySound(hoverSound, hoverVolume);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isPointerInside = false;
        StartScaleAnimation(ScaleTo(originalScale));
        ApplyColor(normalColor);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        StartScaleAnimation(ScaleTo(originalScale * pressScale));
        ApplyColor(pressColor);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        Vector3 target = isPointerInside ? originalScale * hoverScale : originalScale;
        StartScaleAnimation(ScaleTo(target));
        ApplyColor(isPointerInside ? hoverColor : normalColor);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        // Unity báo đã nhấp nút thì gửi clip click cho PlaySound.
        PlaySound(clickSound, clickVolume);
    }

    private void ApplyColor(Color target)
    {
        if (useColorTint && targetGraphic != null)
        {
            targetGraphic.color = target;
        }
    }

    private void PlaySound(AudioClip clip, float volume)
    {
        if (clip == null) return;
        EnsureAudioSource();
        if (audioSource != null)
        {
            float sfxScale = AudioManager.UnitySfxGain(AudioCategory.Interface);
            if (sfxScale <= 0.001f) return;
            // Nguồn Unity thực sự phát clip sau khi đã tính mức nhóm Interface.
            audioSource.PlayOneShot(clip, volume * sfxScale);
        }
    }

    private void EnsureAudioSource()
    {
        if (audioSource != null)
        {
            // Cho phép nghe tiếng nút ngay cả khi game đã tạm dừng âm thanh trong bản đồ.
            audioSource.ignoreListenerPause = true;
            return;
        }

        var canvas = GetComponentInParent<Canvas>();
        if (canvas != null)
        {
            audioSource = canvas.GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = canvas.gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 0f;
            }
            audioSource.ignoreListenerPause = true;
        }
    }

    private void StartScaleAnimation(IEnumerator routine)
    {
        if (!gameObject.activeInHierarchy || rectTransform == null) return;
        if (animationCoroutine != null) StopCoroutine(animationCoroutine);
        animationCoroutine = StartCoroutine(routine);
    }

    private IEnumerator BounceAnimation()
    {
        yield return ScaleTo(originalScale * bounceScale);
        yield return ScaleTo(originalScale * hoverScale);
        animationCoroutine = null;
    }

    private IEnumerator ScaleTo(Vector3 target)
    {
        while (rectTransform != null && animationSpeed > 0f && Vector3.Distance(rectTransform.localScale, target) > 0.001f)
        {
            rectTransform.localScale = Vector3.Lerp(
                rectTransform.localScale,
                target,
                Time.unscaledDeltaTime * animationSpeed
            );
            yield return null;
        }

        if (rectTransform != null)
        {
            rectTransform.localScale = target;
        }
    }
}
