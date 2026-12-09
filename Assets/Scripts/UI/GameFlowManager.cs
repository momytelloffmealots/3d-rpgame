using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum GameState
{
    MainMenu,
    Playing,
    Paused,
    Dead,
    Victory,
    TVPuzzle,
    TVExpired
}

/// <summary>
/// Điều phối toàn bộ vòng đời game trong 1 Scene duy nhất:
/// MainMenu (Game Paused + Live 3D Camera + Nhạc Menu riêng) -> Playing -> Paused / Dead / Victory.
/// Quản lý tập trung Camera, Con trỏ chuột, TimeScale, AudioListener.pause, FMOD Bus/Snapshot và Control scripts.
/// </summary>
[DefaultExecutionOrder(-90)]
public class GameFlowManager : MonoBehaviour
{
    public static GameFlowManager Instance { get; private set; }

    public static GameState CurrentState => Instance != null ? Instance.currentState : GameState.Playing;
    public static bool IsPlaying => Instance == null || Instance.currentState == GameState.Playing;
    public static bool IsPaused => Instance != null && Instance.currentState == GameState.Paused;
    public static bool IsInMainMenu => Instance != null && Instance.currentState == GameState.MainMenu;
    public static bool IsDead => Instance != null && Instance.currentState == GameState.Dead;
    public static bool IsVictory => Instance != null && Instance.currentState == GameState.Victory;

    private static bool skipMainMenuOnNextLoad;

    [Header("=== THAM CHIẾU SCENE ===")]
    public Camera menuCamera;
    public Camera playerCamera;
    public PlayerHealth playerHealth;
    public UIManager uiManager;

    [Header("=== CẤU HÌNH ===")]
    [Tooltip("Bắt đầu game ở màn hình Main Menu khi mở game lần đầu")]
    public bool startInMainMenu = true;

    [Header("=== NHẠC NỀN MAIN MENU ===")]
    [Tooltip("Nhạc nền riêng cho Main Menu (khác với nhạc FMOD ngày/đêm trong gameplay)")]
    public AudioClip mainMenuMusic;
    [Range(0f, 1f)] public float menuMusicVolumeMultiplier = 0.85f;
    public float menuMusicFadeDuration = 0.45f;

    public event Action<GameState, GameState> OnStateChanged;

    public const float RunDuration = 180f;
    public float SecondsLeft => Mathf.Max(0f, RunDuration - RunElapsedTime);
    public bool IsRunActive => currentState == GameState.Playing || currentState == GameState.TVPuzzle;
    public float RunElapsedTime { get; private set; }
    public bool IsMenuMusicPlaying => menuMusicSource != null && menuMusicSource.isPlaying;

    private GameState currentState = GameState.MainMenu;
    private readonly List<MonoBehaviour> playerControlScripts = new();
    private Rigidbody playerRigidbody;
    private bool controlsCached;

    private AudioSource menuMusicSource;
    private Coroutine menuMusicFadeCoroutine;
    private float menuMusicFadeFactor = 0f;
    private AudioManager subscribedAudioManager;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        bool shouldStartPlaying = skipMainMenuOnNextLoad || !startInMainMenu;
        skipMainMenuOnNextLoad = false;
        currentState = shouldStartPlaying ? GameState.Playing : GameState.MainMenu;

        // Khóa ngay từ Awake (trước frame đầu) để ngăn toàn bộ AudioSource playOnAwake trong map phát tiếng lọt vào Main Menu
        bool startPaused = currentState == GameState.MainMenu;
        Time.timeScale = startPaused ? 0f : 1f;
        AudioListener.pause = startPaused;
        AudioManager.Instance?.SetInMainMenu(startPaused);

        SetupMenuMusicSource();
    }

    private void Start()
    {
        ResolveReferences();
        CachePlayerControls();
        BindAudioManagerEvents();

        ApplyState(currentState, force: true);
    }

    private void Update()
    {
        if (IsRunActive)
        {
            RunElapsedTime += Time.deltaTime;
            if (SecondsLeft <= 0f)
            {
                SetState(GameState.TVExpired);
                TVController.Instance?.Explode();
                return;
            }

            if (IsPlaying && TVController.Instance != null && TVController.Instance.CanInteract &&
                (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            {
                SetState(GameState.TVPuzzle);
                return;
            }
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            HandleEscape();
        }

        if ((currentState == GameState.Dead || currentState == GameState.TVExpired) && Input.GetKeyDown(KeyCode.R))
        {
            RespawnPlayer();
        }
        else if (currentState == GameState.Victory &&
                 (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
        {
            RestartRun();
        }
    }

    private void OnDestroy()
    {
        if (subscribedAudioManager != null)
        {
            subscribedAudioManager.OnVolumeChanged -= SyncMenuMusicVolume;
            subscribedAudioManager = null;
        }
        Time.timeScale = 1f;
        AudioListener.pause = false;
        AudioManager.Instance?.SetInMainMenu(false);
        if (Instance == this) Instance = null;
    }

    private void SetupMenuMusicSource()
    {
        menuMusicSource = GetComponent<AudioSource>();
        if (menuMusicSource == null)
        {
            menuMusicSource = gameObject.AddComponent<AudioSource>();
        }
        menuMusicSource.playOnAwake = false;
        menuMusicSource.loop = true;
        menuMusicSource.spatialBlend = 0f;
        menuMusicSource.ignoreListenerPause = true;
        menuMusicSource.volume = 0f;
    }

    private void BindAudioManagerEvents()
    {
        AudioManager am = AudioManager.GetOrCreate();
        if (am != null && subscribedAudioManager != am)
        {
            if (subscribedAudioManager != null)
            {
                subscribedAudioManager.OnVolumeChanged -= SyncMenuMusicVolume;
            }
            subscribedAudioManager = am;
            subscribedAudioManager.OnVolumeChanged += SyncMenuMusicVolume;
        }
    }

    private float GetTargetMenuMusicVolume()
    {
        AudioManager am = AudioManager.Instance;
        if (am == null) return 0.25f * menuMusicVolumeMultiplier;
        if (am.IsBgmMuted) return 0f;
        return am.CurrentBgmVolume * menuMusicVolumeMultiplier;
    }

    private void SyncMenuMusicVolume()
    {
        if (menuMusicSource == null) return;
        menuMusicSource.volume = GetTargetMenuMusicVolume() * menuMusicFadeFactor;
    }

    private void UpdateMenuMusic(bool shouldPlay)
    {
        if (menuMusicSource == null) SetupMenuMusicSource();

        if (menuMusicFadeCoroutine != null)
        {
            StopCoroutine(menuMusicFadeCoroutine);
            menuMusicFadeCoroutine = null;
        }

        if (shouldPlay && mainMenuMusic != null)
        {
            if (menuMusicSource.clip != mainMenuMusic)
            {
                menuMusicSource.clip = mainMenuMusic;
            }
            if (!menuMusicSource.isPlaying)
            {
                menuMusicFadeFactor = 0f;
                SyncMenuMusicVolume();
                menuMusicSource.Play();
            }
            menuMusicFadeCoroutine = StartCoroutine(FadeMenuMusicRoutine(1f, stopWhenZero: false));
        }
        else if (menuMusicSource.isPlaying)
        {
            menuMusicFadeCoroutine = StartCoroutine(FadeMenuMusicRoutine(0f, stopWhenZero: true));
        }
        else
        {
            menuMusicFadeFactor = 0f;
            menuMusicSource.volume = 0f;
        }
    }

    private IEnumerator FadeMenuMusicRoutine(float targetFactor, bool stopWhenZero)
    {
        float startFactor = menuMusicFadeFactor;
        float duration = Mathf.Max(0.05f, menuMusicFadeDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            menuMusicFadeFactor = Mathf.Lerp(startFactor, targetFactor, Mathf.Clamp01(elapsed / duration));
            SyncMenuMusicVolume();
            yield return null;
        }

        menuMusicFadeFactor = targetFactor;
        SyncMenuMusicVolume();

        if (stopWhenZero && targetFactor <= 0.001f && menuMusicSource != null)
        {
            menuMusicSource.Stop();
        }

        menuMusicFadeCoroutine = null;
    }

    private void HandleEscape()
    {
        switch (currentState)
        {
            case GameState.MainMenu:
                uiManager?.HandleEscapeInMainMenu();
                break;
            case GameState.Playing:
                PauseGame();
                break;
            case GameState.TVPuzzle:
                SetState(GameState.Playing);
                break;
            case GameState.Paused:
                if (uiManager != null && uiManager.HandleEscapeInPause()) return;
                ResumeGame();
                break;
        }
    }

    private void ResolveReferences()
    {
        if (playerHealth == null) playerHealth = FindAnyObjectByType<PlayerHealth>();
        if (uiManager == null) uiManager = FindAnyObjectByType<UIManager>();

        if (playerCamera == null && playerHealth != null)
        {
            playerCamera = playerHealth.GetComponentInChildren<Camera>(true);
        }

        if (menuCamera == null)
        {
            var orbit = FindAnyObjectByType<MenuCameraOrbit>(FindObjectsInactive.Include);
            if (orbit != null) menuCamera = orbit.GetComponent<Camera>();
        }
    }

    private void CachePlayerControls()
    {
        if (controlsCached) return;
        controlsCached = true;
        playerControlScripts.Clear();

        Transform root = playerHealth != null ? playerHealth.transform : null;
        if (root == null)
        {
            var fps = FindAnyObjectByType<FirstPersonCharacter>(FindObjectsInactive.Include);
            if (fps != null) root = fps.transform;
        }

        if (root == null) return;

        playerRigidbody = root.GetComponent<Rigidbody>();
        foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (behaviour == null) continue;
            if (behaviour is FirstPersonCharacter ||
                behaviour is MouseRotator ||
                behaviour is WeaponSystem ||
                behaviour is Weapon ||
                behaviour is TVRemote ||
                behaviour is FirstPersonHeadBob)
            {
                playerControlScripts.Add(behaviour);
            }
        }
    }

    private void SetPlayerControlsEnabled(bool enabled)
    {
        CachePlayerControls();
        foreach (var script in playerControlScripts)
        {
            if (script != null) script.enabled = enabled;
        }

        if (!enabled && playerRigidbody != null && !playerRigidbody.isKinematic)
        {
            playerRigidbody.linearVelocity = Vector3.zero;
            playerRigidbody.angularVelocity = Vector3.zero;
        }
    }

    private void SetState(GameState nextState)
    {
        if (currentState == nextState) return;
        ApplyState(nextState, force: false);
    }

    private void ApplyState(GameState nextState, bool force)
    {
        GameState previous = currentState;
        currentState = nextState;

        bool isMainMenu = nextState == GameState.MainMenu;
        bool isPlaying = nextState == GameState.Playing;
        bool isPaused = nextState == GameState.Paused;

        if (menuCamera != null) menuCamera.enabled = isMainMenu;
        if (playerCamera != null) playerCamera.enabled = !isMainMenu;

        // MainMenu và Pause đều tạm dừng thời gian game + dừng mọi AudioSource SFX trong map
        Time.timeScale = (isMainMenu || isPaused) ? 0f : 1f;
        AudioListener.pause = isMainMenu || isPaused;

        // Trong MainMenu: tạm dừng toàn bộ FMOD bus trong game và bật nhạc Main Menu riêng
        AudioManager.GetOrCreate().SetInMainMenu(isMainMenu);
        AudioSnapshotController.Instance?.SetPaused(isPaused);
        UpdateMenuMusic(isMainMenu);

        SetPlayerControlsEnabled(isPlaying);

        Cursor.lockState = isPlaying ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !isPlaying;

        if (force || previous != nextState)
        {
            OnStateChanged?.Invoke(previous, nextState);
        }
    }

    public void StartGame()
    {
        if (currentState != GameState.MainMenu) return;
        RunElapsedTime = 0f;
        uiManager?.PlayTransitionFlash();
        SetState(GameState.Playing);
    }

    public void PauseGame()
    {
        if (currentState != GameState.Playing) return;
        SetState(GameState.Paused);
    }

    public void ResumeGame()
    {
        if (currentState != GameState.Paused) return;
        SetState(GameState.Playing);
    }

    public void RestartRun()
    {
        skipMainMenuOnNextLoad = true;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        AudioManager.Instance?.SetInMainMenu(false);
        AudioSnapshotController.Instance?.SetPaused(false);
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void ReturnToMainMenu()
    {
        skipMainMenuOnNextLoad = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        AudioManager.Instance?.SetInMainMenu(false);
        AudioSnapshotController.Instance?.SetPaused(false);
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void NotifyPlayerDied()
    {
        if (!IsRunActive) return;
        SetState(GameState.Dead);
    }

    public void RespawnPlayer()
    {
        if (currentState == GameState.TVExpired)
        {
            RestartRun();
            return;
        }
        if (currentState != GameState.Dead) return;
        if (playerHealth != null)
        {
            playerHealth.Respawn();
        }
    }

    public void NotifyPlayerRespawned()
    {
        if (currentState != GameState.Dead) return;
        SetState(GameState.Playing);
    }

    public void CompleteTVPuzzle()
    {
        if (currentState != GameState.TVPuzzle || SecondsLeft <= 0f) return;
        SetState(GameState.Victory);
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
