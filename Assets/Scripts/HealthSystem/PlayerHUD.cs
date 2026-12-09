using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using HealthSystem;

/// <summary>
/// Giao diện Tactical HUD hiện đại (100% UGUI + TextMeshPro):
/// - Thanh máu mượt kèm damage trail và đổi màu theo ngưỡng nguy hiểm.
/// - Thẻ vũ khí & đạn / nhiệt độ Laser đồng bộ trực tiếp từ WeaponSystem.
/// - Mục tiêu TV, đồng hồ đếm ngược và gợi ý tương tác.
/// - Hiệu ứng chớp đỏ khi trúng đạn & viền cảnh báo khi máu <= 25%.
/// - Bảng gợi ý phím tắt thu gọn, bấm [F1] để bung/thu.
/// </summary>
public class PlayerHUD : MonoBehaviour
{
    public static PlayerHUD Instance { get; private set; }

    public static bool HasWon => GameFlowManager.IsVictory;

    public static bool HasModernWeaponUI => Instance != null && Instance.weaponNameText != null;

    [Header("=== THAM CHIẾU GAMEPLAY ===")]
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private WeaponSystem weaponSystem;

    [Header("=== HEALTH HUD ===")]
    public Image healthFillImage;
    public Image healthTrailImage;
    public TMP_Text healthValueText;

    [Header("=== SCREEN FEEDBACK ===")]
    public CanvasGroup damageFlashGroup;
    public CanvasGroup lowHealthPulseGroup;

    [Header("=== WEAPON & AMMO HUD ===")]
    public TMP_Text weaponNameText;
    public TMP_Text ammoValueText;
    public TMP_Text ammoSubLabelText;
    public Image ammoFillImage;

    [Header("=== OBJECTIVE & TV BOSS BAR ===")]
    public TMP_Text objectiveTitleText;
    public GameObject tvBossBarContainer;
    public Image tvBossFillImage;
    public TMP_Text tvBossHpText;

    [Header("=== HƯỚNG DẪN PHÍM TẮT [F1] ===")]
    public KeyCode toggleGuideKey = KeyCode.F1;
    public bool showGuide = false;
    public GameObject collapsedHintBadge;
    public GameObject expandedGuidePanel;

    private readonly Color healthyColor = new Color(0.18f, 0.80f, 0.44f, 1f);
    private readonly Color warningColor = new Color(0.96f, 0.62f, 0.04f, 1f);
    private readonly Color criticalColor = new Color(0.94f, 0.27f, 0.27f, 1f);

    private float displayedHealth = 100f;
    private float trailHealth = 100f;
    private float damageFlashAlpha = 0f;

    private int lastTimerSecond = -1;

    private GameObject lastWeaponObj;
    private Weapon cachedWeapon;
    private bool eventsBound;

    private void Awake()
    {
        if (Instance == null || Instance == this)
        {
            Instance = this;
        }

        ResolveGameplayReferences();
    }

    private void OnEnable()
    {
        if (Instance == null || Instance == this)
        {
            Instance = this;
        }

        ResolveGameplayReferences();
        BindEvents();

        if (playerHealth != null)
        {
            displayedHealth = playerHealth.CurrentHealth;
            trailHealth = playerHealth.CurrentHealth;
        }

        ApplyGuideState();
        RefreshObjectiveUI();
        RefreshHealthUI(immediate: true);
        RefreshWeaponUI();
    }

    private void Start()
    {
        ResolveGameplayReferences();
        BindEvents();
        RefreshObjectiveUI();
        RefreshHealthUI(immediate: true);
        RefreshWeaponUI();
    }

    private void OnDisable()
    {
        UnbindEvents();
    }

    private void OnDestroy()
    {
        UnbindEvents();
        if (Instance == this) Instance = null;
    }

    private void ResolveGameplayReferences()
    {
        if (playerHealth == null) playerHealth = FindAnyObjectByType<PlayerHealth>();
        if (weaponSystem == null && playerHealth != null)
        {
            weaponSystem = playerHealth.GetComponentInChildren<WeaponSystem>(true);
        }
        if (weaponSystem == null) weaponSystem = FindAnyObjectByType<WeaponSystem>();
    }

    private void BindEvents()
    {
        if (eventsBound) return;
        eventsBound = true;

        if (playerHealth != null)
        {
            playerHealth.OnDamageTaken += OnPlayerDamageTaken;
            playerHealth.OnRespawnEvent += OnPlayerRespawn;
        }
    }

    private void UnbindEvents()
    {
        if (!eventsBound) return;
        eventsBound = false;

        if (playerHealth != null)
        {
            playerHealth.OnDamageTaken -= OnPlayerDamageTaken;
            playerHealth.OnRespawnEvent -= OnPlayerRespawn;
        }
    }

    private void OnPlayerDamageTaken(float damage, DamageSource source)
    {
        damageFlashAlpha = Mathf.Clamp(damageFlashAlpha + 0.55f, 0f, 0.8f);
    }

    private void OnPlayerRespawn()
    {
        damageFlashAlpha = 0f;
        if (playerHealth != null)
        {
            displayedHealth = playerHealth.maxHealth;
            trailHealth = playerHealth.maxHealth;
        }
        RefreshHealthUI(immediate: true);
    }

    private void Update()
    {
        if (!GameFlowManager.IsPlaying)
        {
            if (damageFlashGroup != null) damageFlashGroup.alpha = 0f;
            if (lowHealthPulseGroup != null) lowHealthPulseGroup.alpha = 0f;
            return;
        }

        if (Input.GetKeyDown(toggleGuideKey))
        {
            showGuide = !showGuide;
            ApplyGuideState();
        }

        RefreshObjectiveUI();
        RefreshHealthUI(immediate: false);
        RefreshWeaponUI();
        RefreshScreenFeedback();
    }

    private void RefreshHealthUI(bool immediate)
    {
        if (playerHealth == null) return;

        float maxHp = Mathf.Max(1f, playerHealth.maxHealth);
        float currentHp = Mathf.Clamp(playerHealth.CurrentHealth, 0f, maxHp);

        if (immediate)
        {
            displayedHealth = currentHp;
            trailHealth = currentHp;
        }
        else
        {
            displayedHealth = Mathf.Lerp(displayedHealth, currentHp, Time.deltaTime * 12f);
            trailHealth = currentHp < trailHealth
                ? Mathf.MoveTowards(trailHealth, currentHp, Time.deltaTime * (maxHp * 0.38f))
                : displayedHealth;
        }

        float pct = Mathf.Clamp01(displayedHealth / maxHp);
        float trailPct = Mathf.Clamp01(trailHealth / maxHp);

        Color barColor = pct <= 0.25f
            ? criticalColor
            : (pct <= 0.5f ? Color.Lerp(criticalColor, warningColor, (pct - 0.25f) / 0.25f) : Color.Lerp(warningColor, healthyColor, (pct - 0.5f) / 0.5f));

        if (healthFillImage != null)
        {
            healthFillImage.fillAmount = pct;
            healthFillImage.color = barColor;
        }

        if (healthTrailImage != null)
        {
            healthTrailImage.fillAmount = Mathf.Max(pct, trailPct);
        }

        if (healthValueText != null)
        {
            healthValueText.text = $"{Mathf.CeilToInt(currentHp)} / {Mathf.CeilToInt(maxHp)}";
            healthValueText.color = pct <= 0.25f ? criticalColor : Color.white;
        }
    }

    private void RefreshScreenFeedback()
    {
        if (damageFlashAlpha > 0f)
        {
            damageFlashAlpha = Mathf.MoveTowards(damageFlashAlpha, 0f, Time.deltaTime * 1.6f);
        }

        if (damageFlashGroup != null)
        {
            damageFlashGroup.alpha = damageFlashAlpha;
        }

        if (lowHealthPulseGroup != null)
        {
            bool critical = playerHealth != null && !playerHealth.IsDead &&
                            playerHealth.CurrentHealth <= playerHealth.maxHealth * 0.25f;
            lowHealthPulseGroup.alpha = critical ? (0.18f + Mathf.PingPong(Time.time * 2.4f, 0.42f)) : 0f;
        }
    }

    private void RefreshWeaponUI()
    {
        if (weaponSystem == null) return;

        GameObject activeObj = weaponSystem.ActiveWeapon;
        if (activeObj != lastWeaponObj)
        {
            lastWeaponObj = activeObj;
            cachedWeapon = activeObj != null ? activeObj.GetComponent<Weapon>() : null;
        }

        if (activeObj == null || cachedWeapon == null)
        {
            if (weaponNameText != null) weaponNameText.text = "KHÔNG CÓ VŨ KHÍ";
            if (ammoValueText != null) ammoValueText.text = "--";
            if (ammoSubLabelText != null) ammoSubLabelText.text = "ĐẠN";
            if (ammoFillImage != null) ammoFillImage.fillAmount = 0f;
            return;
        }

        if (weaponNameText != null)
        {
            weaponNameText.text = activeObj.name.Replace("(Clone)", "").Replace('_', ' ').Trim().ToUpperInvariant();
        }

        if (cachedWeapon.IsBeam)
        {
            float maxHeat = Mathf.Max(0.01f, cachedWeapon.MaxBeamHeat);
            float heatRatio = Mathf.Clamp01(cachedWeapon.BeamHeat / maxHeat);
            if (ammoSubLabelText != null) ammoSubLabelText.text = "NHIỆT LASER";
            if (ammoValueText != null) ammoValueText.text = $"{Mathf.RoundToInt(heatRatio * 100f)}%";
            if (ammoFillImage != null)
            {
                ammoFillImage.fillAmount = heatRatio;
                ammoFillImage.color = heatRatio > 0.75f ? criticalColor : new Color(0.22f, 0.74f, 0.97f, 1f);
            }
        }
        else if (cachedWeapon.infiniteAmmo)
        {
            if (ammoSubLabelText != null) ammoSubLabelText.text = "ĐẠN VÔ HẠN";
            if (ammoValueText != null) ammoValueText.text = "∞";
            if (ammoFillImage != null)
            {
                ammoFillImage.fillAmount = 1f;
                ammoFillImage.color = new Color(0.96f, 0.62f, 0.04f, 1f);
            }
        }
        else
        {
            int cap = Mathf.Max(1, cachedWeapon.ammoCapacity);
            int cur = Mathf.Clamp(cachedWeapon.CurrentAmmo, 0, cap);
            float ratio = (float)cur / cap;
            if (ammoSubLabelText != null) ammoSubLabelText.text = "BĂNG ĐẠN";
            if (ammoValueText != null) ammoValueText.text = $"{cur} / {cap}";
            if (ammoFillImage != null)
            {
                ammoFillImage.fillAmount = ratio;
                ammoFillImage.color = ratio <= 0.25f ? criticalColor : new Color(0.96f, 0.62f, 0.04f, 1f);
            }
        }
    }

    private void RefreshObjectiveUI()
    {
        var flow = GameFlowManager.Instance;
        var tv = TVController.Instance;
        if (flow == null || tv == null) return;
        if (tvBossBarContainer != null && !tvBossBarContainer.activeSelf) tvBossBarContainer.SetActive(true);
        if (objectiveTitleText != null)
            objectiveTitleText.text = tv.CanInteract ? "[ENTER]  GIẢI CÂU ĐỐ TRÊN TV" : "TÌM TV VÀ GIẢI CÂU ĐỐ";
        if (tvBossFillImage != null) tvBossFillImage.fillAmount = flow.SecondsLeft / GameFlowManager.RunDuration;
        int second = Mathf.CeilToInt(flow.SecondsLeft);
        if (tvBossHpText != null && second != lastTimerSecond)
        {
            tvBossHpText.text = $"{second / 60:00}:{second % 60:00}";
            lastTimerSecond = second;
        }
    }

    private void ApplyGuideState()
    {
        if (collapsedHintBadge != null) collapsedHintBadge.SetActive(!showGuide);
        if (expandedGuidePanel != null) expandedGuidePanel.SetActive(showGuide);
    }

    public void RestartGame()
    {
        if (GameFlowManager.Instance != null)
        {
            GameFlowManager.Instance.RestartRun();
            return;
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
