using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

/// <summary>
/// Công cụ Editor tự động dựng toàn bộ kiến trúc 1 Scene duy nhất + UI/UX Modern Tactical FPS
/// trực tiếp trong Hierarchy của Assets/Scenes/main.unity và cập nhật EditorBuildSettings.
/// </summary>
public static class SingleSceneUISetup
{
    private const string MainScenePath = "Assets/Scenes/main.unity";
    private const string FontsFolder = "Assets/UI/Fonts";
    private const string SpritesFolder = "Assets/UI/Sprites";
    private const string RegularTtfPath = FontsFolder + "/SegoeUI.ttf";
    private const string BoldTtfPath = FontsFolder + "/SegoeUI-Bold.ttf";
    private const string RegularSdfPath = FontsFolder + "/SegoeUI_VN_SDF.asset";
    private const string BoldSdfPath = FontsFolder + "/SegoeUI_Bold_VN_SDF.asset";

    private const string HoverSfxPath = "Assets/Scenes/dragon-studio-mouse-click-sfx-444806.mp3";
    private const string ClickSfxPath = "Assets/Scenes/freesoundeffects-button-click-289742.mp3";
    private const string MenuMusicPath = "Assets/Scenes/nhac_nen_kich_tinh_bi_an_va_Dang_so-www_tiengdong_com.mp3";

    // Bảng màu Modern Dark Tactical FPS
    private static readonly Color BgDeep = new Color(0.05f, 0.07f, 0.09f, 0.92f);
    private static readonly Color BgCard = new Color(0.08f, 0.11f, 0.14f, 0.95f);
    private static readonly Color BgRow = new Color(0.12f, 0.16f, 0.21f, 0.90f);
    private static readonly Color AccentAmber = new Color(0.96f, 0.62f, 0.04f, 1f);
    private static readonly Color AccentAmberHover = new Color(1.00f, 0.72f, 0.20f, 1f);
    private static readonly Color AccentAmberPress = new Color(0.80f, 0.48f, 0.02f, 1f);
    private static readonly Color AccentCyan = new Color(0.22f, 0.74f, 0.97f, 1f);
    private static readonly Color DangerRed = new Color(0.94f, 0.27f, 0.27f, 1f);
    private static readonly Color SuccessGreen = new Color(0.18f, 0.80f, 0.44f, 1f);
    private static readonly Color BtnNeutral = new Color(0.14f, 0.18f, 0.24f, 0.95f);
    private static readonly Color BtnNeutralHover = new Color(0.21f, 0.27f, 0.35f, 1f);
    private static readonly Color BtnNeutralPress = new Color(0.10f, 0.13f, 0.18f, 1f);
    private static readonly Color TextPrimary = new Color(0.97f, 0.98f, 0.99f, 1f);
    private static readonly Color TextMuted = new Color(0.58f, 0.64f, 0.72f, 1f);
    private static readonly Color DividerColor = new Color(1f, 1f, 1f, 0.10f);

    private class UiAssets
    {
        public TMP_FontAsset RegularFont;
        public TMP_FontAsset BoldFont;
        public Sprite CardSprite;
        public Sprite PillSprite;
        public Sprite LeftGradientSprite;
        public Sprite VignetteSprite;
        public AudioClip HoverSfx;
        public AudioClip ClickSfx;
        public AudioSource UiAudioSource;
    }

    [MenuItem("Tools/RPG Setup/Build Single-Scene UI-UX")]
    public static void RunMenuSetup()
    {
        ExecuteSetup();
        EditorUtility.DisplayDialog(
            "Single-Scene Setup",
            "Đã hoàn tất hợp nhất 1 Scene (main.unity) và dựng toàn bộ UI/UX trong Hierarchy!",
            "OK"
        );
    }

    public static void RunBatchSetup()
    {
        try
        {
            ExecuteSetup();
            Debug.Log("[SingleSceneUISetup] BATCH_SETUP_COMPLETE");
        }
        catch (Exception ex)
        {
            Debug.LogError($"[SingleSceneUISetup] FAILED: {ex}");
            EditorApplication.Exit(1);
        }
    }

    [MenuItem("Tools/RPG Setup/Verify Single-Scene Setup")]
    public static void VerifyScene()
    {
        Scene scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        var flow = UnityEngine.Object.FindAnyObjectByType<GameFlowManager>(FindObjectsInactive.Include);
        var ui = UnityEngine.Object.FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
        var hud = UnityEngine.Object.FindAnyObjectByType<PlayerHUD>(FindObjectsInactive.Include);
        var menuAudio = UnityEngine.Object.FindAnyObjectByType<MenuAudioManager>(FindObjectsInactive.Include);

        Debug.Log($"[Verify] Scene={scene.path}, BuildScenes={EditorBuildSettings.scenes.Length}");
        Debug.Log($"[Verify] Flow={(flow != null ? "OK" : "NULL")}, menuCam={(flow?.menuCamera != null ? flow.menuCamera.name : "NULL")}, playerCam={(flow?.playerCamera != null ? flow.playerCamera.name : "NULL")}, playerHealth={(flow?.playerHealth != null ? flow.playerHealth.name : "NULL")}, uiManager={(flow?.uiManager != null ? "OK" : "NULL")}");
        Debug.Log($"[Verify] UIManager={(ui != null ? "OK" : "NULL")}, main={ui?.mainMenuPanel != null}, hud={ui?.hudPanel != null}, pause={ui?.pauseMenuPanel != null}, settings={ui?.settingsPanel != null}, controls={ui?.controlsPanel != null}, death={ui?.deathPanel != null}, victory={ui?.victoryPanel != null}");
        Debug.Log($"[Verify] HUD={(hud != null ? "OK" : "NULL")}, hpFill={hud?.healthFillImage != null}, weaponText={hud?.weaponNameText != null}, bossBar={hud?.tvBossBarContainer != null}");
        Debug.Log($"[Verify] MenuAudio={(menuAudio != null ? "OK" : "NULL")}, bgmSlider={menuAudio?.bgmSlider != null}, sfxSlider={menuAudio?.sfxSlider != null}, bgmText={menuAudio?.bgmValueText != null}");

        foreach (var cam in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Debug.Log($"[Verify] Camera: {cam.name} (active={cam.gameObject.activeInHierarchy}, enabled={cam.enabled}, tag={cam.tag}, depth={cam.depth})");
        }
        foreach (var al in UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Debug.Log($"[Verify] AudioListener on: {al.gameObject.name} (active={al.gameObject.activeInHierarchy}, enabled={al.enabled})");
        }
        foreach (var btn in UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Debug.Log($"[Verify] Button: {btn.name} persistentCount={btn.onClick.GetPersistentEventCount()}");
        }
    }

    private static void ExecuteSetup()
    {
        EnsureDirectories();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        UiAssets assets = PrepareUiAssets();

        if (!File.Exists(MainScenePath))
        {
            throw new FileNotFoundException("Không tìm thấy scene chính tại: " + MainScenePath);
        }

        Scene scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

        CleanupLegacyObjects();

        GameObject systemsRoot = CreateRootGroup("--- SYSTEMS ---");
        GameObject camerasRoot = CreateRootGroup("--- CAMERAS ---");
        GameObject uiRoot = CreateUiRoot("--- UI_ROOT ---", out AudioSource uiAudio);
        assets.UiAudioSource = uiAudio;

        PlayerHealth playerHealth = UnityEngine.Object.FindAnyObjectByType<PlayerHealth>(FindObjectsInactive.Include);
        if (playerHealth == null)
        {
            throw new InvalidOperationException("Không tìm thấy PlayerHealth (Regular_Character) trong main.unity!");
        }

        WeaponSystem weaponSystem = playerHealth.GetComponentInChildren<WeaponSystem>(true);
        Camera playerCamera = playerHealth.GetComponentInChildren<Camera>(true);
        if (playerCamera == null)
        {
            throw new InvalidOperationException("Không tìm thấy Camera gắn trên Player!");
        }

        EnsureAudioSystem(systemsRoot.transform);
        EnsureEventSystem(systemsRoot.transform);
        Camera menuCamera = CreateMenuCamera(camerasRoot.transform, playerHealth.transform);

        GameObject flowObj = new GameObject("GameFlowManager");
        flowObj.transform.SetParent(systemsRoot.transform, false);
        GameFlowManager flowManager = flowObj.AddComponent<GameFlowManager>();

        UIManager uiManager = uiRoot.AddComponent<UIManager>();

        // Xây dựng các Panel UI theo thứ tự vẽ (Bottom -> Top)
        CanvasGroup hudGroup = BuildHudPanel(uiRoot.transform, assets, playerHealth, weaponSystem);
        CanvasGroup mainMenuGroup = BuildMainMenuPanel(uiRoot.transform, assets, flowManager, uiManager);
        CanvasGroup pauseGroup = BuildPausePanel(uiRoot.transform, assets, flowManager, uiManager);
        CanvasGroup settingsGroup = BuildSettingsPanel(uiRoot.transform, assets, uiManager, out MenuAudioManager settingsAudio);
        CanvasGroup controlsGroup = BuildControlsPanel(uiRoot.transform, assets, uiManager);
        CanvasGroup deathGroup = BuildDeathPanel(uiRoot.transform, assets, flowManager);
        CanvasGroup victoryGroup = BuildVictoryPanel(uiRoot.transform, assets, flowManager, out TMP_Text victoryTimeText, out TMP_Text victoryDetailText);
        CanvasGroup screenFadeGroup = BuildScreenFadeOverlay(uiRoot.transform);

        // Nối tham chiếu cho UIManager
        SerializedObject uiSo = new SerializedObject(uiManager);
        uiSo.FindProperty("mainMenuPanel").objectReferenceValue = mainMenuGroup;
        uiSo.FindProperty("hudPanel").objectReferenceValue = hudGroup;
        uiSo.FindProperty("pauseMenuPanel").objectReferenceValue = pauseGroup;
        uiSo.FindProperty("settingsPanel").objectReferenceValue = settingsGroup;
        uiSo.FindProperty("controlsPanel").objectReferenceValue = controlsGroup;
        uiSo.FindProperty("deathPanel").objectReferenceValue = deathGroup;
        uiSo.FindProperty("victoryPanel").objectReferenceValue = victoryGroup;
        uiSo.FindProperty("screenFadeOverlay").objectReferenceValue = screenFadeGroup;
        uiSo.FindProperty("settingsAudioManager").objectReferenceValue = settingsAudio;
        uiSo.FindProperty("victoryTimeText").objectReferenceValue = victoryTimeText;
        uiSo.FindProperty("deathTitleText").objectReferenceValue = deathGroup.transform.Find("DeathCard/DeathTitle").GetComponent<TMP_Text>();
        uiSo.FindProperty("deathSubtitleText").objectReferenceValue = deathGroup.transform.Find("DeathCard/DeathSubtitle").GetComponent<TMP_Text>();
        uiSo.FindProperty("respawnLabel").objectReferenceValue = deathGroup.transform.Find("DeathCard/DeathButtons/Btn_Respawn").GetComponentInChildren<TMP_Text>(true);
        uiSo.FindProperty("victoryDetailText").objectReferenceValue = victoryDetailText;
        uiSo.ApplyModifiedPropertiesWithoutUndo();

        // Nối tham chiếu cho GameFlowManager
        AudioClip menuMusicClip = AssetDatabase.LoadAssetAtPath<AudioClip>(MenuMusicPath);
        SerializedObject flowSo = new SerializedObject(flowManager);
        flowSo.FindProperty("menuCamera").objectReferenceValue = menuCamera;
        flowSo.FindProperty("playerCamera").objectReferenceValue = playerCamera;
        flowSo.FindProperty("playerHealth").objectReferenceValue = playerHealth;
        flowSo.FindProperty("uiManager").objectReferenceValue = uiManager;
        flowSo.FindProperty("startInMainMenu").boolValue = true;
        flowSo.FindProperty("mainMenuMusic").objectReferenceValue = menuMusicClip;
        flowSo.ApplyModifiedPropertiesWithoutUndo();

        // Đặt trạng thái xem trước ban đầu trong Editor khớp với MainMenu
        menuCamera.enabled = true;
        playerCamera.enabled = false;
        mainMenuGroup.gameObject.SetActive(true);
        mainMenuGroup.alpha = 1f;
        hudGroup.gameObject.SetActive(false);
        pauseGroup.gameObject.SetActive(false);
        settingsGroup.gameObject.SetActive(false);
        controlsGroup.gameObject.SetActive(false);
        deathGroup.gameObject.SetActive(false);
        victoryGroup.gameObject.SetActive(false);

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, MainScenePath))
        {
            throw new IOException("Không thể lưu scene: " + MainScenePath);
        }

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(MainScenePath, true)
        };
        AssetDatabase.SaveAssets();

        int canvasCount = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        int listenerCount = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        int hudCount = UnityEngine.Object.FindObjectsByType<PlayerHUD>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        int eventSystemCount = UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;

        Debug.Log($"[SingleSceneUISetup] SUCCESS: Scene={MainScenePath}, BuildScenes={EditorBuildSettings.scenes.Length}, " +
                  $"Player={playerHealth.name}, PlayerCam={playerCamera.name}, MenuCam={menuCamera.name}@{menuCamera.transform.position}, " +
                  $"Canvases={canvasCount}, AudioListeners={listenerCount}, PlayerHUDs={hudCount}, EventSystems={eventSystemCount}");
    }

    private static void EnsureDirectories()
    {
        if (!Directory.Exists("Assets/UI")) Directory.CreateDirectory("Assets/UI");
        if (!Directory.Exists(FontsFolder)) Directory.CreateDirectory(FontsFolder);
        if (!Directory.Exists(SpritesFolder)) Directory.CreateDirectory(SpritesFolder);
    }

    private static UiAssets PrepareUiAssets()
    {
        UiAssets assets = new UiAssets();
        assets.RegularFont = EnsureVietnameseSdfFont(RegularTtfPath, RegularSdfPath, "SegoeUI_VN_SDF");
        assets.BoldFont = EnsureVietnameseSdfFont(BoldTtfPath, BoldSdfPath, "SegoeUI_Bold_VN_SDF");

        assets.CardSprite = EnsureRoundedSprite(
            SpritesFolder + "/UI_RoundedCard.png", 64, 64, 14f, new Vector4(16, 16, 16, 16));
        assets.PillSprite = EnsureRoundedSprite(
            SpritesFolder + "/UI_PillBar.png", 64, 32, 8f, new Vector4(10, 10, 10, 10));
        assets.LeftGradientSprite = EnsureLeftGradientSprite(SpritesFolder + "/UI_LeftGradient.png");
        assets.VignetteSprite = EnsureVignetteSprite(SpritesFolder + "/UI_Vignette.png");

        assets.HoverSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(HoverSfxPath);
        assets.ClickSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ClickSfxPath);

        if (assets.RegularFont == null || assets.BoldFont == null)
        {
            throw new InvalidOperationException("Không thể tạo TMP Font Asset hỗ trợ tiếng Việt!");
        }

        return assets;
    }

    private static TMP_FontAsset EnsureVietnameseSdfFont(string ttfPath, string assetPath, string assetName)
    {
        TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        if (existing != null && existing.material != null && existing.atlasTextures != null && existing.atlasTextures.Length > 0)
        {
            return existing;
        }

        if (File.Exists(assetPath))
        {
            AssetDatabase.DeleteAsset(assetPath);
        }

        AssetDatabase.ImportAsset(ttfPath, ImportAssetOptions.ForceSynchronousImport);
        Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
        if (sourceFont == null)
        {
            throw new FileNotFoundException("Không load được file font TTF tại: " + ttfPath);
        }

        TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
            sourceFont, 64, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
        if (fontAsset == null)
        {
            throw new InvalidOperationException("TMP_FontAsset.CreateFontAsset trả về null cho: " + ttfPath);
        }

        fontAsset.name = assetName;
        AssetDatabase.CreateAsset(fontAsset, assetPath);

        if (fontAsset.material != null)
        {
            fontAsset.material.name = assetName + " Material";
            AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
        }

        if (fontAsset.atlasTextures != null)
        {
            for (int i = 0; i < fontAsset.atlasTextures.Length; i++)
            {
                Texture2D atlas = fontAsset.atlasTextures[i];
                if (atlas == null) continue;
                atlas.name = assetName + " Atlas " + i;
                AssetDatabase.AddObjectToAsset(atlas, fontAsset);
            }
        }

        EditorUtility.SetDirty(fontAsset);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
        return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
    }

    private static Sprite EnsureRoundedSprite(string path, int width, int height, float radius, Vector4 border)
    {
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[width * height];

        float halfW = width * 0.5f;
        float halfH = height * 0.5f;
        Vector2 boxHalf = new Vector2(halfW - radius, halfH - radius);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) - halfW, (y + 0.5f) - halfH);
                Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - boxHalf;
                float dist = Mathf.Sqrt(Mathf.Pow(Mathf.Max(q.x, 0f), 2f) + Mathf.Pow(Mathf.Max(q.y, 0f), 2f))
                             + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
                float alpha = Mathf.Clamp01(0.5f - dist);
                pixels[y * width + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);

        return ImportSprite(path, border);
    }

    private static Sprite EnsureLeftGradientSprite(string path)
    {
        int width = 256;
        int height = 8;
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[width * height];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float u = x / (float)(width - 1);
                float alpha = u < 0.35f
                    ? Mathf.Lerp(0.92f, 0.72f, u / 0.35f)
                    : Mathf.Lerp(0.72f, 0f, Mathf.SmoothStep(0f, 1f, (u - 0.35f) / 0.65f));
                pixels[y * width + x] = new Color(0.03f, 0.05f, 0.07f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);

        return ImportSprite(path, Vector4.zero);
    }

    private static Sprite EnsureVignetteSprite(string path)
    {
        int size = 256;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x / (float)(size - 1)) * 2f - 1f;
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                float dist = Mathf.Sqrt(nx * nx + ny * ny);
                float edge = Mathf.Clamp01((dist - 0.42f) / 0.90f);
                float alpha = Mathf.Pow(edge, 1.65f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);

        return ImportSprite(path, Vector4.zero);
    }

    private static Sprite ImportSprite(string path, Vector4 border)
    {
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = border;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static void CleanupLegacyObjects()
    {
        DestroyByExactName("--- SYSTEMS ---");
        DestroyByExactName("--- CAMERAS ---");
        DestroyByExactName("--- UI_ROOT ---");

        // Gỡ bỏ các PlayerHUD cũ gắn trực tiếp trên Regular_Character hoặc object khác
        foreach (PlayerHUD hud in UnityEngine.Object.FindObjectsByType<PlayerHUD>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            UnityEngine.Object.DestroyImmediate(hud);
        }

        // Gỡ bỏ các Canvas MenuAudioManager cũ còn sót lại
        foreach (MenuAudioManager oldAudioMenu in UnityEngine.Object.FindObjectsByType<MenuAudioManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Canvas parentCanvas = oldAudioMenu.GetComponentInParent<Canvas>(true);
            if (parentCanvas != null)
            {
                UnityEngine.Object.DestroyImmediate(parentCanvas.gameObject);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(oldAudioMenu.gameObject);
            }
        }
    }

    private static void DestroyByExactName(string exactName)
    {
        Scene active = SceneManager.GetActiveScene();
        foreach (GameObject root in active.GetRootGameObjects())
        {
            if (root.name == exactName)
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }

    private static GameObject CreateRootGroup(string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetAsFirstSibling();
        return go;
    }

    private static GameObject CreateUiRoot(string name, out AudioSource uiAudio)
    {
        GameObject root = new GameObject(name);
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        root.AddComponent<GraphicRaycaster>();

        uiAudio = root.AddComponent<AudioSource>();
        uiAudio.playOnAwake = false;
        uiAudio.spatialBlend = 0f;
        uiAudio.ignoreListenerPause = true;

        return root;
    }

    private static void EnsureAudioSystem(Transform systemsParent)
    {
        AudioManager existingManager = UnityEngine.Object.FindAnyObjectByType<AudioManager>(FindObjectsInactive.Include);
        AudioSnapshotController existingSnapshot = UnityEngine.Object.FindAnyObjectByType<AudioSnapshotController>(FindObjectsInactive.Include);

        GameObject audioHost;
        if (existingManager != null)
        {
            audioHost = existingManager.gameObject;
        }
        else if (existingSnapshot != null)
        {
            audioHost = existingSnapshot.gameObject;
        }
        else
        {
            audioHost = new GameObject("AudioSystem");
        }

        audioHost.name = "AudioSystem";
        audioHost.transform.SetParent(systemsParent, false);

        if (audioHost.GetComponent<AudioManager>() == null) audioHost.AddComponent<AudioManager>();
        if (audioHost.GetComponent<AudioSnapshotController>() == null) audioHost.AddComponent<AudioSnapshotController>();
    }

    private static void EnsureEventSystem(Transform systemsParent)
    {
        EventSystem[] systems = UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        EventSystem primary = systems.Length > 0 ? systems[0] : null;
        for (int i = 1; i < systems.Length; i++)
        {
            UnityEngine.Object.DestroyImmediate(systems[i].gameObject);
        }

        if (primary == null)
        {
            GameObject esGo = new GameObject("EventSystem");
            primary = esGo.AddComponent<EventSystem>();
        }

        primary.transform.SetParent(systemsParent, false);
        primary.gameObject.SetActive(true);

        StandaloneInputModule legacyModule = primary.GetComponent<StandaloneInputModule>();
        if (legacyModule != null)
        {
            UnityEngine.Object.DestroyImmediate(legacyModule);
        }

        InputSystemUIInputModule inputModule = primary.GetComponent<InputSystemUIInputModule>();
        if (inputModule == null)
        {
            inputModule = primary.gameObject.AddComponent<InputSystemUIInputModule>();
        }
        inputModule.AssignDefaultActions();
    }

    private static Camera CreateMenuCamera(Transform parent, Transform playerTransform)
    {
        GameObject camGo = new GameObject("MenuCamera");
        camGo.transform.SetParent(parent, false);
        camGo.tag = "Untagged"; // Không đè tag MainCamera của người chơi và không gắn AudioListener

        TVController tv = UnityEngine.Object.FindAnyObjectByType<TVController>(FindObjectsInactive.Include);
        Vector3 focus = tv != null
            ? Vector3.Lerp(playerTransform.position, tv.transform.position, 0.55f) + Vector3.up * 1.6f
            : playerTransform.position + playerTransform.forward * 6f + Vector3.up * 1.5f;

        Vector3[] candidateOffsets =
        {
            (playerTransform.right * 8.5f) - (playerTransform.forward * 6.5f) + (Vector3.up * 5.2f),
            (-playerTransform.right * 8.5f) - (playerTransform.forward * 6.5f) + (Vector3.up * 5.2f),
            (playerTransform.right * 6.0f) + (playerTransform.forward * 7.5f) + (Vector3.up * 4.5f),
            (-playerTransform.forward * 7.0f) + (Vector3.up * 4.5f)
        };

        Vector3 bestPos = focus + candidateOffsets[0];
        float bestClearDist = -1f;
        foreach (Vector3 offset in candidateOffsets)
        {
            Vector3 desired = focus + offset;
            Vector3 dir = desired - focus;
            float targetDist = dir.magnitude;
            if (!Physics.Raycast(focus, dir.normalized, out RaycastHit hit, targetDist))
            {
                bestPos = desired;
                break;
            }

            float usableDist = Mathf.Max(2.5f, hit.distance - 0.8f);
            if (usableDist > bestClearDist)
            {
                bestClearDist = usableDist;
                bestPos = focus + dir.normalized * usableDist;
            }
        }

        camGo.transform.position = bestPos;
        camGo.transform.LookAt(focus);

        Camera cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 52f;
        cam.nearClipPlane = 0.2f;
        cam.farClipPlane = 500f;
        cam.depth = 5f;
        cam.clearFlags = CameraClearFlags.Skybox;

        if (camGo.GetComponent<UniversalAdditionalCameraData>() == null)
        {
            camGo.AddComponent<UniversalAdditionalCameraData>();
        }

        camGo.AddComponent<MenuCameraOrbit>();
        return cam;
    }

    // =========================================================================
    // XÂY DỰNG TỪNG PANEL GIAO DIỆN
    // =========================================================================

    private static CanvasGroup BuildHudPanel(Transform parent, UiAssets assets, PlayerHealth playerHealth, WeaponSystem weaponSystem)
    {
        CanvasGroup hudGroup = CreateFullScreenPanel("HUD_Panel", parent, interactive: false);
        PlayerHUD hud = hudGroup.gameObject.AddComponent<PlayerHUD>();

        // 1. Damage Flash Overlay & Low Health Vignette (dùng UI_Vignette)
        Image flashImg = CreateFullStretchImage("DamageFlashOverlay", hudGroup.transform, assets.VignetteSprite, new Color(0.88f, 0.08f, 0.08f, 1f));
        flashImg.raycastTarget = false;
        CanvasGroup flashGroup = flashImg.gameObject.AddComponent<CanvasGroup>();
        flashGroup.alpha = 0f;
        flashGroup.interactable = false;
        flashGroup.blocksRaycasts = false;

        Image lowHpImg = CreateFullStretchImage("LowHealthVignette", hudGroup.transform, assets.VignetteSprite, new Color(0.70f, 0.02f, 0.02f, 1f));
        lowHpImg.raycastTarget = false;
        CanvasGroup lowHpGroup = lowHpImg.gameObject.AddComponent<CanvasGroup>();
        lowHpGroup.alpha = 0f;
        lowHpGroup.interactable = false;
        lowHpGroup.blocksRaycasts = false;

        // 2. Top-Center Objective + TV Boss Health Bar
        RectTransform objCard = CreateAnchoredCard(
            "TopObjectiveCard", hudGroup.transform, assets.CardSprite, BgDeep,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -22f), new Vector2(520f, 76f));

        TMP_Text objTitle = CreateText(
            "ObjectiveTitle", objCard, assets.BoldFont, "TÌM TV VÀ GIẢI CÂU ĐỐ",
            17f, AccentAmber, TextAlignmentOptions.Center,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -10f), new Vector2(-24f, 26f));

        GameObject bossBarContainer = new GameObject("TVBossBar", typeof(RectTransform));
        bossBarContainer.transform.SetParent(objCard, false);
        RectTransform bossRt = bossBarContainer.GetComponent<RectTransform>();
        bossRt.anchorMin = new Vector2(0f, 0f);
        bossRt.anchorMax = new Vector2(1f, 0f);
        bossRt.pivot = new Vector2(0.5f, 0f);
        bossRt.anchoredPosition = new Vector2(0f, 10f);
        bossRt.sizeDelta = new Vector2(-36f, 26f);

        CreateBar(bossRt, assets.PillSprite, new Color(0.03f, 0.04f, 0.06f, 0.95f), new Color(0.95f, 0.38f, 0.10f, 1f),
            out Image tvFill, out _);
        TMP_Text tvHpText = CreateText(
            "TVBossHpText", bossRt, assets.BoldFont, "03:00",
            14f, TextPrimary, TextAlignmentOptions.Center,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero);
        bossBarContainer.SetActive(true);

        // 3. Top-Right Hint Badge (gọn) & Expanded Guide Panel [F1]
        RectTransform collapsedHint = CreateAnchoredCard(
            "CollapsedHintBadge", hudGroup.transform, assets.PillSprite, BgDeep,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-26f, -22f), new Vector2(280f, 40f));
        CreateText(
            "HintLabel", collapsedHint, assets.RegularFont, "[F1] Phím tắt   •   [ESC] Menu",
            15f, TextMuted, TextAlignmentOptions.Center,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero);

        RectTransform expandedGuide = CreateAnchoredCard(
            "ExpandedGuidePanel", hudGroup.transform, assets.CardSprite, BgCard,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-26f, -22f), new Vector2(360f, 286f));
        CreateText(
            "GuideHeader", expandedGuide, assets.BoldFont, "HƯỚNG DẪN NHANH  [F1 ĐỂ ẨN]",
            16f, AccentAmber, TextAlignmentOptions.Left,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -14f), new Vector2(-32f, 26f));
        CreateDivider(expandedGuide, new Vector2(0f, -46f), -32f);
        string guideLines =
            "<b>[W A S D]</b>  Di chuyển   •   <b>[Space]</b>  Nhảy\n" +
            "<b>[Chuột trái]</b>  Bắn   •   <b>[1-8 / Cuộn]</b>  Đổi súng\n" +
            "<b>[X]</b>  Bật/Tắt TV hoặc Đóng/Mở cửa\n" +
            "<b>[F]</b>  Đổi kênh TV   •   <b>[, / .]</b>  Âm lượng TV\n" +
            "<b>[Enter]</b>  Giải đố tại TV   •   <b>[E]</b>  Kích nổ thùng bom\n" +
            "<b>[ESC]</b>  Tạm dừng\n" +
            "<b>[H]</b> -15 HP   <b>[J]</b> +25 HP   <b>[K]</b> Tự sát   <b>[R]</b> Hồi sinh";
        CreateText(
            "GuideBody", expandedGuide, assets.RegularFont, guideLines,
            14f, TextPrimary, TextAlignmentOptions.TopLeft,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -26f), new Vector2(-32f, -66f));
        expandedGuide.gameObject.SetActive(false);

        // 4. Bottom-Left Health Card
        RectTransform healthCard = CreateAnchoredCard(
            "BottomLeft_HealthCard", hudGroup.transform, assets.CardSprite, BgDeep,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(30f, 28f), new Vector2(360f, 92f));

        CreateText(
            "HealthLabel", healthCard, assets.BoldFont, "SINH LỰC",
            14f, TextMuted, TextAlignmentOptions.Left,
            new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 1f),
            new Vector2(20f, -14f), new Vector2(0f, 24f));

        TMP_Text hpValueText = CreateText(
            "HealthValueText", healthCard, assets.BoldFont, "100 / 100",
            26f, TextPrimary, TextAlignmentOptions.Right,
            new Vector2(0.35f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-20f, -10f), new Vector2(0f, 34f));

        RectTransform hpBarHost = CreateBarHost("HealthBarHost", healthCard, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(-40f, 22f));
        CreateBarWithTrail(hpBarHost, assets.PillSprite, new Color(0.03f, 0.05f, 0.07f, 0.95f),
            new Color(1f, 1f, 1f, 0.55f), SuccessGreen, out Image hpTrail, out Image hpFill);

        // 5. Bottom-Right Weapon & Ammo Card
        RectTransform weaponCard = CreateAnchoredCard(
            "BottomRight_WeaponCard", hudGroup.transform, assets.CardSprite, BgDeep,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-30f, 28f), new Vector2(340f, 96f));

        TMP_Text weaponName = CreateText(
            "WeaponNameText", weaponCard, assets.BoldFont, "VŨ KHÍ",
            17f, AccentAmber, TextAlignmentOptions.Left,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -12f), new Vector2(-40f, 24f));

        TMP_Text ammoSub = CreateText(
            "AmmoSubLabel", weaponCard, assets.RegularFont, "BĂNG ĐẠN",
            13f, TextMuted, TextAlignmentOptions.Left,
            new Vector2(0f, 0.5f), new Vector2(0.45f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(20f, -2f), new Vector2(0f, 22f));

        TMP_Text ammoValue = CreateText(
            "AmmoValueText", weaponCard, assets.BoldFont, "12 / 12",
            26f, TextPrimary, TextAlignmentOptions.Right,
            new Vector2(0.4f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-20f, -2f), new Vector2(0f, 34f));

        RectTransform ammoBarHost = CreateBarHost("AmmoBarHost", weaponCard, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(-40f, 12f));
        CreateBar(ammoBarHost, assets.PillSprite, new Color(0.03f, 0.05f, 0.07f, 0.95f), AccentAmber,
            out Image ammoFill, out _);

        // Nối tham chiếu PlayerHUD
        SerializedObject hudSo = new SerializedObject(hud);
        hudSo.FindProperty("playerHealth").objectReferenceValue = playerHealth;
        hudSo.FindProperty("weaponSystem").objectReferenceValue = weaponSystem;
        hudSo.FindProperty("healthFillImage").objectReferenceValue = hpFill;
        hudSo.FindProperty("healthTrailImage").objectReferenceValue = hpTrail;
        hudSo.FindProperty("healthValueText").objectReferenceValue = hpValueText;
        hudSo.FindProperty("damageFlashGroup").objectReferenceValue = flashGroup;
        hudSo.FindProperty("lowHealthPulseGroup").objectReferenceValue = lowHpGroup;
        hudSo.FindProperty("weaponNameText").objectReferenceValue = weaponName;
        hudSo.FindProperty("ammoValueText").objectReferenceValue = ammoValue;
        hudSo.FindProperty("ammoSubLabelText").objectReferenceValue = ammoSub;
        hudSo.FindProperty("ammoFillImage").objectReferenceValue = ammoFill;
        hudSo.FindProperty("objectiveTitleText").objectReferenceValue = objTitle;
        hudSo.FindProperty("tvBossBarContainer").objectReferenceValue = bossBarContainer;
        hudSo.FindProperty("tvBossFillImage").objectReferenceValue = tvFill;
        hudSo.FindProperty("tvBossHpText").objectReferenceValue = tvHpText;
        hudSo.FindProperty("collapsedHintBadge").objectReferenceValue = collapsedHint.gameObject;
        hudSo.FindProperty("expandedGuidePanel").objectReferenceValue = expandedGuide.gameObject;
        hudSo.FindProperty("showGuide").boolValue = false;
        hudSo.ApplyModifiedPropertiesWithoutUndo();

        return hudGroup;
    }

    private static CanvasGroup BuildMainMenuPanel(Transform parent, UiAssets assets, GameFlowManager flow, UIManager ui)
    {
        CanvasGroup group = CreateFullScreenPanel("MainMenu_Panel", parent, interactive: true);

        // Gradient tối bên trái để nổi bật chữ mà vẫn khoe trọn cảnh 3D bên phải
        Image grad = CreateFullStretchImage("LeftGradientBackdrop", group.transform, assets.LeftGradientSprite, Color.white);
        grad.raycastTarget = true;

        // Cột menu bên trái
        GameObject col = new GameObject("LeftMenuColumn", typeof(RectTransform));
        col.transform.SetParent(group.transform, false);
        RectTransform colRt = col.GetComponent<RectTransform>();
        colRt.anchorMin = new Vector2(0f, 0.5f);
        colRt.anchorMax = new Vector2(0f, 0.5f);
        colRt.pivot = new Vector2(0f, 0.5f);
        colRt.anchoredPosition = new Vector2(96f, 0f);
        colRt.sizeDelta = new Vector2(460f, 640f);

        CreateText(
            "EyebrowTag", colRt, assets.BoldFont, "UNITY 6  •  FMOD DYNAMIC AUDIO  •  SINGLE SCENE",
            14f, AccentCyan, TextAlignmentOptions.Left,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, 0f), new Vector2(0f, 24f));

        CreateText(
            "GameTitle", colRt, assets.BoldFont, "INDUSTRIAL\nPROTOCOL",
            58f, TextPrimary, TextAlignmentOptions.Left,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -32f), new Vector2(0f, 134f));

        CreateText(
            "Subtitle", colRt, assets.RegularFont, "Lần theo tiếng tích tắc và giải câu đố trên TV trong 3 phút.",
            17f, TextMuted, TextAlignmentOptions.Left,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -172f), new Vector2(0f, 48f));

        // Thanh nhấn Amber
        Image bar = CreateImage("AccentBar", colRt, assets.PillSprite, AccentAmber);
        RectTransform barRt = bar.rectTransform;
        barRt.anchorMin = new Vector2(0f, 1f);
        barRt.anchorMax = new Vector2(0f, 1f);
        barRt.pivot = new Vector2(0f, 1f);
        barRt.anchoredPosition = new Vector2(0f, -236f);
        barRt.sizeDelta = new Vector2(96f, 5f);

        RectTransform stack = CreateVerticalButtonStack("ButtonStack", colRt, new Vector2(0f, 1f), new Vector2(0f, -270f), 420f, 16f);
        Button playBtn = CreateStyledButton("Btn_Start", stack, assets, "BẮT ĐẦU", 64f, primary: true);
        Button settingsBtn = CreateStyledButton("Btn_Settings", stack, assets, "CÀI ĐẶT", 56f, primary: false);
        Button controlsBtn = CreateStyledButton("Btn_Controls", stack, assets, "ĐIỀU KHIỂN", 56f, primary: false);
        Button quitBtn = CreateStyledButton("Btn_Quit", stack, assets, "THOÁT GAME", 56f, primary: false);

        UnityEventTools.AddVoidPersistentListener(playBtn.onClick, new UnityAction(flow.StartGame));
        UnityEventTools.AddVoidPersistentListener(settingsBtn.onClick, new UnityAction(ui.OpenSettings));
        UnityEventTools.AddVoidPersistentListener(controlsBtn.onClick, new UnityAction(ui.OpenControls));
        UnityEventTools.AddVoidPersistentListener(quitBtn.onClick, new UnityAction(flow.QuitGame));

        CreateText(
            "FooterHint", colRt, assets.RegularFont, "Nhấn [ESC] bất kỳ lúc nào trong trận để mở Menu tạm dừng",
            14f, TextMuted, TextAlignmentOptions.Left,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
            new Vector2(0f, 0f), new Vector2(0f, 24f));

        return group;
    }

    private static CanvasGroup BuildPausePanel(Transform parent, UiAssets assets, GameFlowManager flow, UIManager ui)
    {
        CanvasGroup group = CreateFullScreenPanel("PauseMenu_Panel", parent, interactive: true);
        CreateFullStretchImage("DimBackdrop", group.transform, null, new Color(0.02f, 0.03f, 0.05f, 0.74f));

        RectTransform card = CreateCenteredCard("PauseCard", group.transform, assets.CardSprite, BgCard, new Vector2(460f, 580f));
        CreateAccentTopStrip(card, assets.PillSprite, AccentAmber);

        CreateText(
            "PauseTitle", card, assets.BoldFont, "TẠM DỪNG",
            34f, TextPrimary, TextAlignmentOptions.Center,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -26f), new Vector2(-48f, 44f));

        CreateText(
            "PauseSubtitle", card, assets.RegularFont, "FMOD Snapshot: Pause Active",
            14f, AccentCyan, TextAlignmentOptions.Center,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -72f), new Vector2(-48f, 22f));

        CreateDivider(card, new Vector2(0f, -104f), -64f);

        RectTransform stack = CreateVerticalButtonStack("PauseButtons", card, new Vector2(0.5f, 1f), new Vector2(0f, -128f), 372f, 12f);
        Button resumeBtn = CreateStyledButton("Btn_Resume", stack, assets, "TIẾP TỤC", 56f, primary: true);
        Button restartBtn = CreateStyledButton("Btn_Restart", stack, assets, "CHƠI LẠI", 52f, primary: false);
        Button settingsBtn = CreateStyledButton("Btn_Settings", stack, assets, "CÀI ĐẶT", 52f, primary: false);
        Button controlsBtn = CreateStyledButton("Btn_Controls", stack, assets, "ĐIỀU KHIỂN", 52f, primary: false);
        Button mainMenuBtn = CreateStyledButton("Btn_MainMenu", stack, assets, "VỀ MENU CHÍNH", 52f, primary: false);
        Button quitBtn = CreateStyledButton("Btn_Quit", stack, assets, "THOÁT GAME", 52f, primary: false, dangerStyle: true);

        UnityEventTools.AddVoidPersistentListener(resumeBtn.onClick, new UnityAction(flow.ResumeGame));
        UnityEventTools.AddVoidPersistentListener(restartBtn.onClick, new UnityAction(flow.RestartRun));
        UnityEventTools.AddVoidPersistentListener(settingsBtn.onClick, new UnityAction(ui.OpenSettings));
        UnityEventTools.AddVoidPersistentListener(controlsBtn.onClick, new UnityAction(ui.OpenControls));
        UnityEventTools.AddVoidPersistentListener(mainMenuBtn.onClick, new UnityAction(flow.ReturnToMainMenu));
        UnityEventTools.AddVoidPersistentListener(quitBtn.onClick, new UnityAction(flow.QuitGame));

        return group;
    }

    private static CanvasGroup BuildSettingsPanel(Transform parent, UiAssets assets, UIManager ui, out MenuAudioManager audioMenu)
    {
        CanvasGroup group = CreateFullScreenPanel("Settings_Panel", parent, interactive: true);
        CreateFullStretchImage("DimBackdrop", group.transform, null, new Color(0.02f, 0.03f, 0.05f, 0.78f));

        RectTransform card = CreateCenteredCard("SettingsCard", group.transform, assets.CardSprite, BgCard, new Vector2(620f, 460f));
        CreateAccentTopStrip(card, assets.PillSprite, AccentCyan);

        audioMenu = group.gameObject.AddComponent<MenuAudioManager>();

        CreateText(
            "SettingsTitle", card, assets.BoldFont, "CÀI ĐẶT ÂM THANH",
            30f, TextPrimary, TextAlignmentOptions.Center,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -26f), new Vector2(-48f, 40f));

        CreateText(
            "SettingsSub", card, assets.RegularFont, "Điều chỉnh trực tiếp FMOD Mixer (bus:/BGM & bus:/SFX)",
            14f, TextMuted, TextAlignmentOptions.Center,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -68f), new Vector2(-48f, 22f));

        CreateDivider(card, new Vector2(0f, -100f), -64f);

        CreateAudioRow("BGM_Row", card, assets, "Nhạc nền (BGM)", new Vector2(0f, -124f),
            out Slider bgmSlider, out TMP_Text bgmText, out Toggle bgmMute);
        CreateAudioRow("SFX_Row", card, assets, "Hiệu ứng (SFX)", new Vector2(0f, -234f),
            out Slider sfxSlider, out TMP_Text sfxText, out Toggle sfxMute);

        // Nút Reset & Quay lại
        Button resetBtn = CreateStyledButton("Btn_ResetAudio", card, assets, "MẶC ĐỊNH", 52f, primary: false);
        RectTransform resetRt = resetBtn.GetComponent<RectTransform>();
        resetRt.anchorMin = new Vector2(0f, 0f);
        resetRt.anchorMax = new Vector2(0f, 0f);
        resetRt.pivot = new Vector2(0f, 0f);
        resetRt.anchoredPosition = new Vector2(40f, 32f);
        resetRt.sizeDelta = new Vector2(210f, 52f);

        Button backBtn = CreateStyledButton("Btn_Back", card, assets, "QUAY LẠI", 52f, primary: true);
        RectTransform backRt = backBtn.GetComponent<RectTransform>();
        backRt.anchorMin = new Vector2(1f, 0f);
        backRt.anchorMax = new Vector2(1f, 0f);
        backRt.pivot = new Vector2(1f, 0f);
        backRt.anchoredPosition = new Vector2(-40f, 32f);
        backRt.sizeDelta = new Vector2(300f, 52f);

        UnityEventTools.AddVoidPersistentListener(resetBtn.onClick, new UnityAction(audioMenu.ResetToDefault));
        UnityEventTools.AddVoidPersistentListener(backBtn.onClick, new UnityAction(ui.CloseSubPanel));

        SerializedObject audioSo = new SerializedObject(audioMenu);
        audioSo.FindProperty("defaultBgmVolume").floatValue = 0.25f;
        audioSo.FindProperty("defaultSfxVolume").floatValue = 1.0f;
        audioSo.FindProperty("bgmSlider").objectReferenceValue = bgmSlider;
        audioSo.FindProperty("sfxSlider").objectReferenceValue = sfxSlider;
        audioSo.FindProperty("muteBgmToggle").objectReferenceValue = bgmMute;
        audioSo.FindProperty("muteSfxToggle").objectReferenceValue = sfxMute;
        audioSo.FindProperty("bgmValueText").objectReferenceValue = bgmText;
        audioSo.FindProperty("sfxValueText").objectReferenceValue = sfxText;
        audioSo.ApplyModifiedPropertiesWithoutUndo();

        return group;
    }

    private static CanvasGroup BuildControlsPanel(Transform parent, UiAssets assets, UIManager ui)
    {
        CanvasGroup group = CreateFullScreenPanel("Controls_Panel", parent, interactive: true);
        CreateFullStretchImage("DimBackdrop", group.transform, null, new Color(0.02f, 0.03f, 0.05f, 0.78f));

        RectTransform card = CreateCenteredCard("ControlsCard", group.transform, assets.CardSprite, BgCard, new Vector2(760f, 560f));
        CreateAccentTopStrip(card, assets.PillSprite, AccentCyan);

        CreateText(
            "ControlsTitle", card, assets.BoldFont, "HƯỚNG DẪN ĐIỀU KHIỂN",
            30f, TextPrimary, TextAlignmentOptions.Center,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -26f), new Vector2(-48f, 40f));

        CreateDivider(card, new Vector2(0f, -78f), -64f);

        string leftCol =
            "<color=#F59E0B><b>DI CHUYỂN & CHIẾN ĐẤU</b></color>\n\n" +
            "<b>[W A S D]</b>   Di chuyển\n" +
            "<b>[Space]</b>   Nhảy\n" +
            "<b>[Chuột]</b>   Xoay góc nhìn / Ngắm\n" +
            "<b>[Chuột trái]</b>   Bắn vũ khí\n" +
            "<b>[1 - 8 / Cuộn chuột]</b>   Đổi vũ khí\n" +
            "<b>[R]</b>   Hồi sinh sau khi tử trận / Chơi lại";

        string rightCol =
            "<color=#38BDF8><b>TƯƠNG TÁC & THỬ NGHIỆM</b></color>\n\n" +
            "<b>[X]</b>   Bật/Tắt TV hoặc Đóng/Mở cửa cuốn\n" +
            "<b>[F]</b>   Đổi kênh   •   <b>[Enter]</b>   Giải đố tại TV\n" +
            "<b>[, / .]</b>   Giảm / Tăng âm lượng TV\n" +
            "<b>[E]</b>   Kích nổ thùng bom đỏ ở gần\n" +
            "<b>[H / J / K]</b>   Test -15 HP / +25 HP / Tự sát\n" +
            "<b>[F1 / ESC]</b>   Mở gợi ý / Tạm dừng";

        CreateText(
            "LeftColumnText", card, assets.RegularFont, leftCol,
            17f, TextPrimary, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 0f), new Vector2(0.48f, 1f), new Vector2(0f, 1f),
            new Vector2(40f, -104f), new Vector2(-48f, -200f));

        CreateText(
            "RightColumnText", card, assets.RegularFont, rightCol,
            17f, TextPrimary, TextAlignmentOptions.TopLeft,
            new Vector2(0.52f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(12f, -104f), new Vector2(-48f, -200f));

        Button backBtn = CreateStyledButton("Btn_BackControls", card, assets, "QUAY LẠI", 54f, primary: true);
        RectTransform backRt = backBtn.GetComponent<RectTransform>();
        backRt.anchorMin = new Vector2(0.5f, 0f);
        backRt.anchorMax = new Vector2(0.5f, 0f);
        backRt.pivot = new Vector2(0.5f, 0f);
        backRt.anchoredPosition = new Vector2(0f, 30f);
        backRt.sizeDelta = new Vector2(280f, 54f);

        UnityEventTools.AddVoidPersistentListener(backBtn.onClick, new UnityAction(ui.CloseSubPanel));

        return group;
    }

    private static CanvasGroup BuildDeathPanel(Transform parent, UiAssets assets, GameFlowManager flow)
    {
        CanvasGroup group = CreateFullScreenPanel("Death_Panel", parent, interactive: true);
        CreateFullStretchImage("CrimsonBackdrop", group.transform, null, new Color(0.12f, 0.01f, 0.02f, 0.78f));

        RectTransform card = CreateCenteredCard("DeathCard", group.transform, assets.CardSprite, BgCard, new Vector2(520f, 340f));
        CreateAccentTopStrip(card, assets.PillSprite, DangerRed);

        CreateText(
            "DeathTitle", card, assets.BoldFont, "BẠN ĐÃ TỬ TRẬN",
            38f, DangerRed, TextAlignmentOptions.Center,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -34f), new Vector2(-48f, 48f));

        CreateText(
            "DeathSubtitle", card, assets.RegularFont, "Nhấn [R] hoặc chọn bên dưới để tiếp tục",
            17f, TextMuted, TextAlignmentOptions.Center,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -92f), new Vector2(-48f, 30f));

        RectTransform stack = CreateVerticalButtonStack("DeathButtons", card, new Vector2(0.5f, 1f), new Vector2(0f, -154f), 360f, 14f);
        Button respawnBtn = CreateStyledButton("Btn_Respawn", stack, assets, "HỒI SINH  [R]", 58f, primary: true);
        Button menuBtn = CreateStyledButton("Btn_DeathMainMenu", stack, assets, "VỀ MENU CHÍNH", 52f, primary: false);

        UnityEventTools.AddVoidPersistentListener(respawnBtn.onClick, new UnityAction(flow.RespawnPlayer));
        UnityEventTools.AddVoidPersistentListener(menuBtn.onClick, new UnityAction(flow.ReturnToMainMenu));

        return group;
    }

    private static CanvasGroup BuildVictoryPanel(Transform parent, UiAssets assets, GameFlowManager flow,
        out TMP_Text victoryTimeText, out TMP_Text victoryDetailText)
    {
        CanvasGroup group = CreateFullScreenPanel("Victory_Panel", parent, interactive: true);
        CreateFullStretchImage("VictoryBackdrop", group.transform, null, new Color(0.02f, 0.05f, 0.03f, 0.84f));

        RectTransform card = CreateCenteredCard("VictoryCard", group.transform, assets.CardSprite, BgCard, new Vector2(560f, 400f));
        CreateAccentTopStrip(card, assets.PillSprite, AccentAmber);

        CreateText(
            "VictoryTitle", card, assets.BoldFont, "CHIẾN THẮNG!",
            42f, AccentAmber, TextAlignmentOptions.Center,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -32f), new Vector2(-48f, 52f));

        victoryDetailText = CreateText(
            "VictoryDetailText", card, assets.RegularFont, "Bạn đã giải câu đố và vô hiệu hóa TV!",
            19f, TextPrimary, TextAlignmentOptions.Center,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -94f), new Vector2(-48f, 32f));

        victoryTimeText = CreateText(
            "VictoryTimeText", card, assets.BoldFont, "Thời gian hoàn thành: 00:00",
            17f, AccentCyan, TextAlignmentOptions.Center,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -132f), new Vector2(-48f, 28f));

        RectTransform stack = CreateVerticalButtonStack("VictoryButtons", card, new Vector2(0.5f, 1f), new Vector2(0f, -192f), 360f, 14f);
        Button replayBtn = CreateStyledButton("Btn_Replay", stack, assets, "CHƠI LẠI  [R]", 58f, primary: true);
        Button menuBtn = CreateStyledButton("Btn_VictoryMainMenu", stack, assets, "VỀ MENU CHÍNH", 52f, primary: false);

        UnityEventTools.AddVoidPersistentListener(replayBtn.onClick, new UnityAction(flow.RestartRun));
        UnityEventTools.AddVoidPersistentListener(menuBtn.onClick, new UnityAction(flow.ReturnToMainMenu));

        return group;
    }

    private static CanvasGroup BuildScreenFadeOverlay(Transform parent)
    {
        CanvasGroup group = CreateFullScreenPanel("ScreenFade", parent, interactive: false);
        Image img = group.gameObject.AddComponent<Image>();
        img.color = Color.black;
        img.raycastTarget = false;
        group.alpha = 0f;
        return group;
    }

    // =========================================================================
    // HELPERS TẠO UI PRIMITIVES
    // =========================================================================

    private static CanvasGroup CreateFullScreenPanel(string name, Transform parent, bool interactive)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        CanvasGroup cg = go.GetComponent<CanvasGroup>();
        cg.interactable = interactive;
        cg.blocksRaycasts = interactive;
        return cg;
    }

    private static Image CreateFullStretchImage(string name, Transform parent, Sprite sprite, Color color)
    {
        Image img = CreateImage(name, parent, sprite, color);
        RectTransform rt = img.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return img;
    }

    private static RectTransform CreateCenteredCard(string name, Transform parent, Sprite sprite, Color bgColor, Vector2 size)
    {
        return CreateAnchoredCard(name, parent, sprite, bgColor,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
    }

    private static RectTransform CreateAnchoredCard(string name, Transform parent, Sprite sprite, Color bgColor,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        Image img = CreateImage(name, parent, sprite, bgColor);
        img.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
        RectTransform rt = img.rectTransform;
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    private static void CreateAccentTopStrip(RectTransform card, Sprite pillSprite, Color accentColor)
    {
        Image strip = CreateImage("AccentStrip", card, pillSprite, accentColor);
        strip.type = Image.Type.Sliced;
        strip.raycastTarget = false;
        RectTransform rt = strip.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(0f, 6f);
    }

    private static void CreateDivider(RectTransform parent, Vector2 anchoredPos, float widthDelta)
    {
        Image div = CreateImage("Divider", parent, null, DividerColor);
        div.raycastTarget = false;
        RectTransform rt = div.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = new Vector2(widthDelta, 2f);
    }

    private static RectTransform CreateVerticalButtonStack(string name, Transform parent, Vector2 anchorAndPivot, Vector2 anchoredPos, float width, float spacing)
    {
        GameObject stackGo = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup));
        stackGo.transform.SetParent(parent, false);
        RectTransform rt = stackGo.GetComponent<RectTransform>();
        rt.anchorMin = anchorAndPivot;
        rt.anchorMax = anchorAndPivot;
        rt.pivot = anchorAndPivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = new Vector2(width, 400f);

        VerticalLayoutGroup layout = stackGo.GetComponent<VerticalLayoutGroup>();
        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        return rt;
    }

    private static Button CreateStyledButton(string name, Transform parent, UiAssets assets, string label, float height, bool primary, bool dangerStyle = false)
    {
        Color normalBg = primary ? AccentAmber : (dangerStyle ? new Color(0.32f, 0.11f, 0.13f, 0.95f) : BtnNeutral);
        Color hoverBg = primary ? AccentAmberHover : (dangerStyle ? DangerRed : BtnNeutralHover);
        Color pressBg = primary ? AccentAmberPress : (dangerStyle ? new Color(0.65f, 0.15f, 0.15f, 1f) : BtnNeutralPress);
        Color textColor = primary ? new Color(0.06f, 0.08f, 0.10f, 1f) : TextPrimary;

        Image bg = CreateImage(name, parent, assets.CardSprite, normalBg);
        bg.type = Image.Type.Sliced;

        RectTransform rt = bg.rectTransform;
        rt.sizeDelta = new Vector2(360f, height);

        LayoutElement le = bg.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        le.minHeight = height;

        Button btn = bg.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None; // MenuButtonEffect lo hiệu ứng mượt

        MenuButtonEffect effect = bg.gameObject.AddComponent<MenuButtonEffect>();
        effect.hoverScale = 1.035f;
        effect.bounceScale = 1.06f;
        effect.pressScale = 0.96f;
        effect.animationSpeed = 20f;
        effect.targetGraphic = bg;
        effect.useColorTint = true;
        effect.normalColor = normalBg;
        effect.hoverColor = hoverBg;
        effect.pressColor = pressBg;
        effect.audioSource = assets.UiAudioSource;
        effect.hoverSound = assets.HoverSfx;
        effect.clickSound = assets.ClickSfx;

        CreateText(
            "Label", rt, assets.BoldFont, label,
            20f, textColor, TextAlignmentOptions.Center,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero);

        return btn;
    }

    private static void CreateAudioRow(string name, Transform parent, UiAssets assets, string title, Vector2 pos,
        out Slider slider, out TMP_Text valueText, out Toggle muteToggle)
    {
        RectTransform row = CreateAnchoredCard(name, parent, assets.CardSprite, BgRow,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            pos, new Vector2(540f, 92f));

        CreateText(
            "Title", row, assets.BoldFont, title,
            18f, TextPrimary, TextAlignmentOptions.Left,
            new Vector2(0f, 1f), new Vector2(0.6f, 1f), new Vector2(0f, 1f),
            new Vector2(20f, -12f), new Vector2(0f, 26f));

        valueText = CreateText(
            "ValueText", row, assets.BoldFont, "100%",
            18f, AccentAmber, TextAlignmentOptions.Right,
            new Vector2(0.6f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-20f, -12f), new Vector2(0f, 26f));

        // Slider
        GameObject sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
        sliderGo.transform.SetParent(row, false);
        RectTransform sliderRt = sliderGo.GetComponent<RectTransform>();
        sliderRt.anchorMin = new Vector2(0f, 0f);
        sliderRt.anchorMax = new Vector2(0f, 0f);
        sliderRt.pivot = new Vector2(0f, 0f);
        sliderRt.anchoredPosition = new Vector2(20f, 18f);
        sliderRt.sizeDelta = new Vector2(360f, 28f);

        Image trackBg = CreateImage("Background", sliderRt, assets.PillSprite, new Color(0.03f, 0.05f, 0.07f, 1f));
        trackBg.type = Image.Type.Sliced;
        RectTransform trackRt = trackBg.rectTransform;
        trackRt.anchorMin = new Vector2(0f, 0.25f);
        trackRt.anchorMax = new Vector2(1f, 0.75f);
        trackRt.offsetMin = Vector2.zero;
        trackRt.offsetMax = Vector2.zero;

        GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(sliderRt, false);
        RectTransform fillAreaRt = fillArea.GetComponent<RectTransform>();
        fillAreaRt.anchorMin = new Vector2(0f, 0.25f);
        fillAreaRt.anchorMax = new Vector2(1f, 0.75f);
        fillAreaRt.offsetMin = new Vector2(4f, 0f);
        fillAreaRt.offsetMax = new Vector2(-4f, 0f);

        Image fillImg = CreateImage("Fill", fillAreaRt, assets.PillSprite, AccentAmber);
        fillImg.type = Image.Type.Sliced;
        RectTransform fillRt = fillImg.rectTransform;
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.offsetMin = Vector2.zero;
        fillRt.offsetMax = Vector2.zero;

        GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleArea.transform.SetParent(sliderRt, false);
        RectTransform handleAreaRt = handleArea.GetComponent<RectTransform>();
        handleAreaRt.anchorMin = Vector2.zero;
        handleAreaRt.anchorMax = Vector2.one;
        handleAreaRt.offsetMin = new Vector2(10f, 0f);
        handleAreaRt.offsetMax = new Vector2(-10f, 0f);

        Image handleImg = CreateImage("Handle", handleAreaRt, assets.PillSprite, Color.white);
        handleImg.type = Image.Type.Sliced;
        RectTransform handleRt = handleImg.rectTransform;
        handleRt.sizeDelta = new Vector2(22f, 26f);

        slider = sliderGo.GetComponent<Slider>();
        slider.minValue = 0.0001f;
        slider.maxValue = 1f;
        slider.fillRect = fillRt;
        slider.handleRect = handleRt;
        slider.targetGraphic = handleImg;
        slider.direction = Slider.Direction.LeftToRight;

        // Mute Toggle
        GameObject toggleGo = new GameObject("MuteToggle", typeof(RectTransform), typeof(Toggle));
        toggleGo.transform.SetParent(row, false);
        RectTransform toggleRt = toggleGo.GetComponent<RectTransform>();
        toggleRt.anchorMin = new Vector2(1f, 0f);
        toggleRt.anchorMax = new Vector2(1f, 0f);
        toggleRt.pivot = new Vector2(1f, 0f);
        toggleRt.anchoredPosition = new Vector2(-20f, 16f);
        toggleRt.sizeDelta = new Vector2(124f, 32f);

        Image toggleBg = CreateImage("Box", toggleRt, assets.PillSprite, BtnNeutral);
        toggleBg.type = Image.Type.Sliced;
        RectTransform boxRt = toggleBg.rectTransform;
        boxRt.anchorMin = new Vector2(0f, 0.5f);
        boxRt.anchorMax = new Vector2(0f, 0.5f);
        boxRt.pivot = new Vector2(0f, 0.5f);
        boxRt.anchoredPosition = Vector2.zero;
        boxRt.sizeDelta = new Vector2(28f, 28f);

        Image checkImg = CreateImage("Checkmark", boxRt, assets.PillSprite, DangerRed);
        checkImg.type = Image.Type.Sliced;
        RectTransform checkRt = checkImg.rectTransform;
        checkRt.anchorMin = Vector2.zero;
        checkRt.anchorMax = Vector2.one;
        checkRt.offsetMin = new Vector2(5f, 5f);
        checkRt.offsetMax = new Vector2(-5f, -5f);

        CreateText(
            "MuteLabel", toggleRt, assets.RegularFont, "Tắt tiếng",
            15f, TextMuted, TextAlignmentOptions.Left,
            new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f),
            new Vector2(36f, 0f), new Vector2(-36f, 0f));

        muteToggle = toggleGo.GetComponent<Toggle>();
        muteToggle.targetGraphic = toggleBg;
        muteToggle.graphic = checkImg;
    }

    private static RectTransform CreateBarHost(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 pos, Vector2 sizeDelta)
    {
        GameObject host = new GameObject(name, typeof(RectTransform));
        host.transform.SetParent(parent, false);
        RectTransform rt = host.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = sizeDelta;
        return rt;
    }

    private static void CreateBar(RectTransform host, Sprite pillSprite, Color bgColor, Color fillColor,
        out Image fillImg, out Image bgImg)
    {
        bgImg = CreateFullStretchImage("BarBackground", host, pillSprite, bgColor);
        bgImg.type = Image.Type.Sliced;
        bgImg.raycastTarget = false;

        fillImg = CreateFullStretchImage("BarFill", host, pillSprite, fillColor);
        fillImg.type = Image.Type.Filled;
        fillImg.fillMethod = Image.FillMethod.Horizontal;
        fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
        fillImg.fillAmount = 1f;
        fillImg.raycastTarget = false;
    }

    private static void CreateBarWithTrail(RectTransform host, Sprite pillSprite, Color bgColor, Color trailColor, Color fillColor,
        out Image trailImg, out Image fillImg)
    {
        Image bgImg = CreateFullStretchImage("BarBackground", host, pillSprite, bgColor);
        bgImg.type = Image.Type.Sliced;
        bgImg.raycastTarget = false;

        trailImg = CreateFullStretchImage("BarTrail", host, pillSprite, trailColor);
        trailImg.type = Image.Type.Filled;
        trailImg.fillMethod = Image.FillMethod.Horizontal;
        trailImg.fillOrigin = (int)Image.OriginHorizontal.Left;
        trailImg.fillAmount = 1f;
        trailImg.raycastTarget = false;

        fillImg = CreateFullStretchImage("BarFill", host, pillSprite, fillColor);
        fillImg.type = Image.Type.Filled;
        fillImg.fillMethod = Image.FillMethod.Horizontal;
        fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
        fillImg.fillAmount = 1f;
        fillImg.raycastTarget = false;
    }

    private static Image CreateImage(string name, Transform parent, Sprite sprite, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        return img;
    }

    private static TMP_Text CreateText(string name, Transform parent, TMP_FontAsset font, string text,
        float fontSize, Color color, TextAlignmentOptions alignment,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 sizeDelta)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = sizeDelta;

        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.font = font;
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        return tmp;
    }
}
