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

    [Header("=== ÂM THANH WIN / LOSE ===")]
    [Tooltip("Clip phát khi Chiến thắng (để trống sẽ tự tạo fanfare)")]
    public AudioClip victoryClip;
    [Tooltip("Clip phát khi Thua / Hết giờ / Tử trận (để trống sẽ tự tạo stinger)")]
    public AudioClip loseClip;
    [Range(0f, 1.5f)] public float resultSoundVolume = 1f;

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
    private AudioSource resultSfxSource;
    private AudioClip runtimeVictoryClip;
    private AudioClip runtimeLoseClip;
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
        SetupResultSfxSource();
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
        Time.fixedDeltaTime = 0.02f;
        AudioListener.pause = false;
        AudioManager.Instance?.SetInMainMenu(false);
        AudioSnapshotController.Instance?.SetSlowMotion(false);
        if (runtimeVictoryClip != null) Destroy(runtimeVictoryClip);
        if (runtimeLoseClip != null) Destroy(runtimeLoseClip);
        if (Instance == this) Instance = null;
    }

    private void SetupResultSfxSource()
    {
        var child = transform.Find("ResultSFX");
        GameObject host = child != null ? child.gameObject : new GameObject("ResultSFX");
        host.transform.SetParent(transform, false);
        resultSfxSource = host.GetComponent<AudioSource>();
        if (resultSfxSource == null) resultSfxSource = host.AddComponent<AudioSource>();
        resultSfxSource.playOnAwake = false;
        resultSfxSource.loop = false;
        resultSfxSource.spatialBlend = 0f;
        resultSfxSource.ignoreListenerPause = true;

        if (victoryClip == null) runtimeVictoryClip = CreateVictoryClip();
        if (loseClip == null) runtimeLoseClip = CreateLoseClip();
    }

    private void PlayResultSound(bool isVictory)
    {
        if (resultSfxSource == null) SetupResultSfxSource();
        AudioClip clip = isVictory
            ? (victoryClip != null ? victoryClip : runtimeVictoryClip)
            : (loseClip != null ? loseClip : runtimeLoseClip);
        if (clip == null || resultSfxSource == null) return;

        float vol = resultSoundVolume * AudioManager.UnitySfxGain(AudioCategory.Interface);
        if (vol <= 0.001f) return;
        // Phát clip thắng hoặc thua qua Unity. Nguồn dành riêng cho màn kết quả.
        resultSfxSource.PlayOneShot(clip, vol);
        // Âm kết quả kéo dài nên dùng tín hiệu Duck Result để hạ nhạc nền trong lúc phát.
        AudioManager.KeyBgmFromUnity(vol, sustained: true);
    }

    private static AudioClip CreateVictoryClip()
    {
        const int rate = 24000;
        const float duration = 1.25f;
        int totalSamples = Mathf.RoundToInt(rate * duration);
        var samples = new float[totalSamples];
        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f }; // C5 - E5 - G5 - C6
        float[] starts = { 0f, 0.11f, 0.22f, 0.34f };

        for (int i = 0; i < totalSamples; i++)
        {
            float t = i / (float)rate;
            float mix = 0f;
            for (int n = 0; n < notes.Length; n++)
            {
                float nt = t - starts[n];
                if (nt < 0f) continue;
                float env = Mathf.Min(nt * 90f, 1f) * Mathf.Exp((n == 3 ? -2.4f : -5.5f) * nt);
                float tone = 0.7f * Mathf.Sin(2f * Mathf.PI * notes[n] * nt)
                           + 0.3f * Mathf.Sin(2f * Mathf.PI * (notes[n] * 2f) * nt);
                mix += tone * env * (n == 3 ? 0.38f : 0.26f);
            }
            samples[i] = Mathf.Clamp(mix, -0.95f, 0.95f);
        }

        var clip = AudioClip.Create("Victory Fanfare", totalSamples, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip CreateLoseClip()
    {
        const int rate = 24000;
        const float duration = 1.35f;
        int totalSamples = Mathf.RoundToInt(rate * duration);
        var samples = new float[totalSamples];
        float[] notes = { 196.00f, 155.56f, 130.81f, 98.00f }; // G3 - Eb3 - C3 - G2
        float[] starts = { 0f, 0.16f, 0.32f, 0.50f };

        for (int i = 0; i < totalSamples; i++)
        {
            float t = i / (float)rate;
            float mix = 0f;
            for (int n = 0; n < notes.Length; n++)
            {
                float nt = t - starts[n];
                if (nt < 0f) continue;
                float env = Mathf.Min(nt * 65f, 1f) * Mathf.Exp((n == 3 ? -2.1f : -4.2f) * nt);
                float tone = 0.72f * Mathf.Sin(2f * Mathf.PI * notes[n] * nt)
                           + 0.28f * Mathf.Sin(2f * Mathf.PI * (notes[n] * 1.5f) * nt);
                mix += tone * env * (n == 3 ? 0.42f : 0.28f);
            }
            samples[i] = Mathf.Clamp(mix, -0.95f, 0.95f);
        }

        var clip = AudioClip.Create("Lose Stinger", totalSamples, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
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
        // Nhạc menu vẫn phải chạy khi AudioListener.pause đang tạm dừng các âm trong bản đồ.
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
        // Mức nhạc menu kết hợp thanh BGM chung, hệ số trong Inspector và thanh riêng MenuMusic.
        return am.CurrentBgmVolume * menuMusicVolumeMultiplier * AudioManager.CategoryGain(AudioCategory.MenuMusic);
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
                // Khi vào menu chính, Unity bắt đầu phát nhạc menu rồi tăng dần âm lượng bằng coroutine.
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
        if (!isPlaying)
        {
            AudioSnapshotController.Instance?.SetSlowMotion(false);
        }
        Time.timeScale = (isMainMenu || isPaused) ? 0f : 1f;
        Time.fixedDeltaTime = 0.02f;
        // Dòng này chỉ tạm dừng âm Unity. Hai lệnh FMOD bên dưới xử lý riêng menu chính và pause.
        AudioListener.pause = isMainMenu || isPaused;

        // Trong MainMenu: tạm dừng toàn bộ FMOD bus trong game và bật nhạc Main Menu riêng
        AudioManager.GetOrCreate().SetInMainMenu(isMainMenu);
        // Đổi trạng thái pause của game cũng kích hoạt hoặc tắt snapshot Pause trong FMOD.
        AudioSnapshotController.Instance?.SetPaused(isPaused);
        UpdateMenuMusic(isMainMenu);

        SetPlayerControlsEnabled(isPlaying);

        Cursor.lockState = isPlaying ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !isPlaying;

        if (force || previous != nextState)
        {
            if (!force && previous != nextState)
            {
                if (nextState == GameState.Victory)
                {
                    // Khi game vừa chuyển sang Victory, gọi phát tiếng thắng một lần.
                    PlayResultSound(isVictory: true);
                }
                else if (nextState == GameState.Dead || nextState == GameState.TVExpired)
                {
                    // Khi vừa chết hoặc hết giờ TV, gọi phát tiếng thua một lần.
                    PlayResultSound(isVictory: false);
                }
            }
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
        Time.fixedDeltaTime = 0.02f;
        AudioListener.pause = false;
        AudioManager.Instance?.SetInMainMenu(false);
        AudioSnapshotController.Instance?.SetPaused(false);
        AudioSnapshotController.Instance?.SetSlowMotion(false);
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void ReturnToMainMenu()
    {
        skipMainMenuOnNextLoad = false;
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        AudioListener.pause = false;
        AudioManager.Instance?.SetInMainMenu(false);
        AudioSnapshotController.Instance?.SetPaused(false);
        AudioSnapshotController.Instance?.SetSlowMotion(false);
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
