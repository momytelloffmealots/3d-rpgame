using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Quản lý hiển thị và hiệu ứng chuyển tiếp mượt (CanvasGroup fade) cho toàn bộ các Panel UI
/// trong 1 Scene duy nhất: MainMenu, HUD, Pause, Settings, Controls, Death, Victory.
/// </summary>
public class UIManager : MonoBehaviour
{
    private enum SubPanel
    {
        None,
        Settings,
        Controls
    }

    [Header("=== PANELS CHÍNH ===")]
    public CanvasGroup mainMenuPanel;
    public CanvasGroup hudPanel;
    public CanvasGroup pauseMenuPanel;
    public CanvasGroup settingsPanel;
    public CanvasGroup controlsPanel;
    public CanvasGroup deathPanel;
    public CanvasGroup victoryPanel;
    public CanvasGroup screenFadeOverlay;

    [Header("=== THAM CHIẾU BỔ SUNG ===")]
    public MenuAudioManager settingsAudioManager;
    public TMP_Text victoryTimeText;
    public TMP_Text victoryDetailText;
    public TMP_Text deathTitleText;
    public TMP_Text deathSubtitleText;
    public TMP_Text respawnLabel;
    private TVBlockPuzzle tvPuzzle;

    [Header("=== HIỆU ỨNG CHUYỂN CẢNH ===")]
    public float fadeDuration = 0.16f;
    public float transitionFlashDuration = 0.35f;

    private SubPanel activeSubPanel = SubPanel.None;
    private Coroutine transitionFlashCoroutine;
    private Coroutine[] panelCoroutines;
    private CanvasGroup[] allPanels;

    private void Awake()
    {
        allPanels = new[]
        {
            mainMenuPanel, hudPanel, pauseMenuPanel, settingsPanel, controlsPanel, deathPanel, victoryPanel
        };
        panelCoroutines = new Coroutine[allPanels.Length];

        foreach (var panel in allPanels)
        {
            SetPanelImmediate(panel, false, interactive: false);
        }

        if (screenFadeOverlay != null)
        {
            screenFadeOverlay.gameObject.SetActive(true);
            screenFadeOverlay.alpha = 0f;
            screenFadeOverlay.interactable = false;
            screenFadeOverlay.blocksRaycasts = false;
        }
    }

    private void OnEnable()
    {
        if (GameFlowManager.Instance != null)
        {
            GameFlowManager.Instance.OnStateChanged += HandleGameStateChanged;
        }
    }

    private void Start()
    {
        if (GameFlowManager.Instance != null)
        {
            // Đảm bảo đăng ký kể cả khi thứ tự Awake khác nhau
            GameFlowManager.Instance.OnStateChanged -= HandleGameStateChanged;
            GameFlowManager.Instance.OnStateChanged += HandleGameStateChanged;
            SyncPanelsToState(GameFlowManager.CurrentState, immediate: true);
        }
    }

    private void OnDisable()
    {
        if (GameFlowManager.Instance != null)
        {
            GameFlowManager.Instance.OnStateChanged -= HandleGameStateChanged;
        }
    }

    private void HandleGameStateChanged(GameState previous, GameState next)
    {
        activeSubPanel = SubPanel.None;
        SyncPanelsToState(next, immediate: false);
    }

    public void OpenSettings()
    {
        activeSubPanel = SubPanel.Settings;
        SyncPanelsToState(GameFlowManager.CurrentState, immediate: false);
        settingsAudioManager?.RefreshUIAndAudio();
    }

    public void OpenControls()
    {
        activeSubPanel = SubPanel.Controls;
        SyncPanelsToState(GameFlowManager.CurrentState, immediate: false);
    }

    public void CloseSubPanel()
    {
        if (activeSubPanel == SubPanel.None) return;
        activeSubPanel = SubPanel.None;
        SyncPanelsToState(GameFlowManager.CurrentState, immediate: false);
    }

    /// <summary>
    /// Trả về true nếu đang mở panel con (Settings/Controls) và đã đóng lại.
    /// </summary>
    public bool HandleEscapeInPause()
    {
        if (activeSubPanel == SubPanel.None) return false;
        CloseSubPanel();
        return true;
    }

    public void HandleEscapeInMainMenu()
    {
        if (activeSubPanel != SubPanel.None)
        {
            CloseSubPanel();
        }
    }

    public void PlayTransitionFlash()
    {
        if (screenFadeOverlay == null || !gameObject.activeInHierarchy) return;
        if (transitionFlashCoroutine != null) StopCoroutine(transitionFlashCoroutine);
        transitionFlashCoroutine = StartCoroutine(TransitionFlashRoutine());
    }

    private IEnumerator TransitionFlashRoutine()
    {
        screenFadeOverlay.gameObject.SetActive(true);
        screenFadeOverlay.alpha = 0.85f;
        float elapsed = 0f;
        while (elapsed < transitionFlashDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            screenFadeOverlay.alpha = Mathf.Lerp(0.85f, 0f, elapsed / transitionFlashDuration);
            yield return null;
        }

        screenFadeOverlay.alpha = 0f;
        screenFadeOverlay.gameObject.SetActive(false);
        transitionFlashCoroutine = null;
    }

    private void SyncPanelsToState(GameState state, bool immediate)
    {
        bool showMainMenu = state == GameState.MainMenu && activeSubPanel == SubPanel.None;
        bool showHud = state == GameState.Playing;
        bool showPause = state == GameState.Paused && activeSubPanel == SubPanel.None;
        bool showSettings = (state == GameState.MainMenu || state == GameState.Paused) && activeSubPanel == SubPanel.Settings;
        bool showControls = (state == GameState.MainMenu || state == GameState.Paused) && activeSubPanel == SubPanel.Controls;
        bool showDeath = state == GameState.Dead;
        bool expired = state == GameState.TVExpired;
        if (expired || showDeath)
        {
            if (deathTitleText != null) deathTitleText.text = expired ? "TV ĐÃ PHÁT NỔ" : "BẠN ĐÃ TỬ TRẬN";
            if (deathSubtitleText != null) deathSubtitleText.text = expired ? "00:00   •   Đã hết thời gian giải câu đố." : "Nhấn [R] hoặc chọn bên dưới để tiếp tục";
            if (respawnLabel != null) respawnLabel.text = expired ? "CHƠI LẠI  [R]" : "HỒI SINH  [R]";
        }
        bool solving = state == GameState.TVPuzzle;
        // Khi mở mini-game lần đầu, Create dựng bảng chơi và khởi tạo nguồn âm TV Puzzle SFX.
        if (solving && tvPuzzle == null)
            tvPuzzle = TVBlockPuzzle.Create(hudPanel.transform.parent, victoryTimeText.font);
        if (tvPuzzle != null) tvPuzzle.gameObject.SetActive(solving);
        bool showVictory = state == GameState.Victory;

        if (showVictory)
        {
            UpdateVictoryStats();
        }

        ApplyPanel(0, mainMenuPanel, showMainMenu, interactive: showMainMenu, immediate);
        ApplyPanel(1, hudPanel, showHud, interactive: false, immediate);
        ApplyPanel(2, pauseMenuPanel, showPause, interactive: showPause, immediate);
        ApplyPanel(3, settingsPanel, showSettings, interactive: showSettings, immediate);
        ApplyPanel(4, controlsPanel, showControls, interactive: showControls, immediate);
        ApplyPanel(5, deathPanel, showDeath || expired, interactive: showDeath || expired, immediate);
        ApplyPanel(6, victoryPanel, showVictory, interactive: showVictory, immediate);
    }

    private void UpdateVictoryStats()
    {
        if (victoryTimeText != null && GameFlowManager.Instance != null)
        {
            float elapsed = Mathf.Max(0f, GameFlowManager.Instance.RunElapsedTime);
            int minutes = Mathf.FloorToInt(elapsed / 60f);
            int seconds = Mathf.FloorToInt(elapsed % 60f);
            victoryTimeText.text = $"Thời gian hoàn thành: {minutes:00}:{seconds:00}";
        }

        if (victoryDetailText != null)
        {
            victoryDetailText.text = "Bạn đã giải câu đố và vô hiệu hóa TV!";
        }
    }

    private void ApplyPanel(int index, CanvasGroup panel, bool visible, bool interactive, bool immediate)
    {
        if (panel == null) return;

        if (panelCoroutines != null && index >= 0 && index < panelCoroutines.Length && panelCoroutines[index] != null)
        {
            StopCoroutine(panelCoroutines[index]);
            panelCoroutines[index] = null;
        }

        if (immediate || fadeDuration <= 0.01f || !gameObject.activeInHierarchy)
        {
            SetPanelImmediate(panel, visible, interactive);
            return;
        }

        panelCoroutines[index] = StartCoroutine(FadePanelRoutine(index, panel, visible, interactive));
    }

    private static void SetPanelImmediate(CanvasGroup panel, bool visible, bool interactive)
    {
        if (panel == null) return;
        panel.alpha = visible ? 1f : 0f;
        panel.interactable = visible && interactive;
        panel.blocksRaycasts = visible && interactive;
        panel.gameObject.SetActive(visible);
    }

    private IEnumerator FadePanelRoutine(int index, CanvasGroup panel, bool visible, bool interactive)
    {
        if (visible && !panel.gameObject.activeSelf)
        {
            panel.alpha = 0f;
            panel.gameObject.SetActive(true);
        }

        panel.interactable = visible && interactive;
        panel.blocksRaycasts = visible && interactive;

        float startAlpha = panel.alpha;
        float targetAlpha = visible ? 1f : 0f;
        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / fadeDuration);
            panel.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
            yield return null;
        }

        panel.alpha = targetAlpha;
        if (!visible)
        {
            panel.gameObject.SetActive(false);
        }

        if (panelCoroutines != null && index >= 0 && index < panelCoroutines.Length)
        {
            panelCoroutines[index] = null;
        }
    }
}
