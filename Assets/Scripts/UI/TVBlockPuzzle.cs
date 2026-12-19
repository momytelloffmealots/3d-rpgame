using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

// Standalone adaptation of the demo's cannon, impulse and ground-clear rules.
public sealed class TVBlockPuzzle : MonoBehaviour
{
    private RectTransform panel, viewport;
    private TMP_FontAsset font;
    private TMP_Text clock, status;
    private Scene arena;
    private PhysicsScene physics;
    private GameObject world, level;
    private Camera view;
    private Transform cannon;
    private RenderTexture texture;
    private Material material;
    private readonly List<Rigidbody> blocks = new();
    private FMODUnity.FMODRuntimeManagerOnGUIHelper overlay;
    private const int StartingAmmo = 12;
    private const int TowerRows = 5;
    private const int TotalBlocks = TowerRows * (TowerRows + 1) / 2;
    private int ammo;
    private float cooldown;
    private AudioSource soundEffects;
    private AudioClip fireClip, hitClip, landingClip;
    private float nextLandingSound;
    private Vector3 aim;
    private static readonly Vector3 Origin = new(10000, 10000, 10000);

    public static TVBlockPuzzle Create(Transform parent, TMP_FontAsset font)
    {
        var root = new GameObject("TV Cannon Puzzle", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)root.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        root.GetComponent<Image>().color = new Color32(7, 15, 22, 255);
        var puzzle = root.AddComponent<TVBlockPuzzle>();
        puzzle.font = font;
        puzzle.Build();
        return puzzle;
    }

    private void Build()
    {
        panel = Rect("Console", transform, Vector2.zero, new Vector2(1100, 760));
        Label("Title", new Vector2(-210, 330), new Vector2(620, 60), 38, "PHÁO GỠ BOM", TextAlignmentOptions.Left);
        clock = Label("Clock", new Vector2(430, 330), new Vector2(180, 60), 38, "", TextAlignmentOptions.Right);
        Label("Help", new Vector2(0, 275), new Vector2(1060, 50), 23, "Di chuột để ngắm • Chuột trái bắn • Làm tất cả khối rơi xuống đất", TextAlignmentOptions.Center);
        viewport = Rect("Arena", panel, new Vector2(0, -10), new Vector2(1060, 500));
        texture = new RenderTexture(1272, 600, 24);
        viewport.gameObject.AddComponent<RawImage>().texture = texture;
        status = Label("Status", new Vector2(0, -300), new Vector2(1060, 50), 26, "", TextAlignmentOptions.Center);
        Label("Keys", new Vector2(0, -350), new Vector2(1060, 40), 22, "[R] Xếp lại khối     •     [Esc] Rời TV     •     Đồng hồ vẫn chạy", TextAlignmentOptions.Center);

        // Keep the final landing audible after the victory panel replaces the board.
        // Nguồn âm chung của mini-game nằm cạnh bảng chơi để tiếng khối cuối có thể phát tiếp khi bảng thắng hiện ra.
        var audioObject = new GameObject("TV Puzzle SFX", typeof(AudioSource));
        audioObject.transform.SetParent(transform.parent, false);
        soundEffects = audioObject.GetComponent<AudioSource>();
        soundEffects.playOnAwake = false;
        soundEffects.spatialBlend = 0f;
        // Nạp ba clip bắn pháo, trúng khối và chạm sàn. Clip chỉ phát khi gameplay gọi PlaySound.
        fireClip = Resources.Load<AudioClip>("TVPuzzleAudio/CannonFire");
        hitClip = Resources.Load<AudioClip>("TVPuzzleAudio/BlockHit");
        landingClip = Resources.Load<AudioClip>("TVPuzzleAudio/BlockLand");

        arena = SceneManager.CreateScene("TV Cannon Arena", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        physics = arena.GetPhysicsScene();
        world = new GameObject("TV Arena");
        SceneManager.MoveGameObjectToScene(world, arena);
        world.transform.position = Origin;
        material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        var cameraObject = new GameObject("Arena Camera", typeof(Camera));
        cameraObject.transform.SetParent(world.transform, false);
        view = cameraObject.GetComponent<Camera>();
        view.targetTexture = texture;
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = new Color32(22, 36, 49, 255);
        view.farClipPlane = 70;
        view.fieldOfView = 38;
        view.transform.localPosition = new Vector3(0, 7, -17);
        view.transform.LookAt(Origin + new Vector3(0, 2.8f, 3));
        ResetBoard();
    }

    private GameObject Shape(string name, PrimitiveType type, Vector3 position, Vector3 scale, Color color)
    {
        var obj = GameObject.CreatePrimitive(type);
        obj.name = name;
        obj.transform.SetParent(level.transform, false);
        obj.transform.localPosition = position;
        obj.transform.localScale = scale;
        var renderer = obj.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_BaseColor", color);
        renderer.SetPropertyBlock(tint);
        return obj;
    }

    private void ResetBoard()
    {
        if (level != null) { level.SetActive(false); Destroy(level); }
        blocks.Clear();
        // Xếp lại tháp thì dừng tiếng còn phát từ lượt trước.
        soundEffects.Stop();
        nextLandingSound = 0f;

        level = new GameObject("One simple level");
        level.transform.SetParent(world.transform, false);
        var ground = Shape("Ground", PrimitiveType.Cube, new Vector3(0, -0.3f, 3), new Vector3(50, 0.6f, 50), new Color32(44, 62, 70, 255));
        // Nối va chạm trên sàn với LandBlock. Đây là đường dẫn đến tiếng BlockLand.
        ground.AddComponent<TVPuzzleGround>().OnBodyLanded = LandBlock;
        Shape("Platform", PrimitiveType.Cube, new Vector3(0, 1.4f, 4), new Vector3(5.6f, 0.4f, 1.4f), new Color32(118, 132, 144, 255));
        for (int row = 0; row < TowerRows; row++)
        for (int col = 0; col < TowerRows - row; col++)
        {
            var obj = Shape("Block", PrimitiveType.Cube, new Vector3((col - (TowerRows - 1 - row)*0.5f)*1.1f, 2.1f + row*1.02f, 4),
                Vector3.one, row % 2 == 0 ? new Color32(57, 205, 173, 255) : new Color32(255, 185, 78, 255));
            var body = obj.AddComponent<Rigidbody>();
            body.mass = 1;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            blocks.Add(body);
        }
        cannon = Shape("Cannon", PrimitiveType.Cylinder, new Vector3(0, 1, -7), new Vector3(0.5f, 1, 0.5f), new Color32(255, 185, 78, 255)).transform;
        cannon.GetComponent<Collider>().enabled = false;
        Shape("Cannon base", PrimitiveType.Sphere, new Vector3(0, 0.55f, -7), Vector3.one, Color.gray);
        ammo = StartingAmmo;
        cooldown = 0;
    }

    private void Update()
    {
        var flow = GameFlowManager.Instance;
        if (flow == null || GameFlowManager.CurrentState != GameState.TVPuzzle) return;
        var bounds = ((RectTransform)transform).rect;
        panel.localScale = Vector3.one * Mathf.Min(bounds.width / 1140, bounds.height / 800);
        int seconds = Mathf.CeilToInt(flow.SecondsLeft);
        clock.text = $"{seconds/60:00}:{seconds%60:00}";
        cooldown -= Time.deltaTime;
        if (Input.GetKeyDown(KeyCode.R)) ResetBoard();
        Vector2 point;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, Input.mousePosition, null, out point))
        {
            var uv = new Vector2(point.x / viewport.rect.width + 0.5f, point.y / viewport.rect.height + 0.5f);
            var ray = view.ViewportPointToRay(uv);
            float distance;
            if (new Plane(Vector3.back, Origin + Vector3.forward * 4).Raycast(ray, out distance))
            {
                aim = ray.GetPoint(distance);
                cannon.up = (aim - cannon.position).normalized;
                // Nhấp chuột trái trong khung chơi gọi Fire. Hàm này kiểm tra đạn và thời gian chờ trước khi phát tiếng.
                if (viewport.rect.Contains(point) && Input.GetMouseButtonDown(0)) Fire();
            }
        }
        for (int i = blocks.Count - 1; i >= 0; i--)
        {
            var body = blocks[i];
            // Clear blocks that fly past the edge of the arena and fall below the floor.
            if (body.position.y >= Origin.y - 1f) continue;
            Destroy(body.gameObject);
            blocks.RemoveAt(i);
        }
        status.text = $"Đạn {ammo}/{StartingAmmo}     •     Khối còn {blocks.Count}/{TotalBlocks}";
        if (ammo == 0) status.text += "     •     [R] Thử lại";
        if (blocks.Count == 0) flow.CompleteTVPuzzle();
    }

    private void Fire()
    {
        if (ammo <= 0 || cooldown > 0) return;
        ammo--;
        cooldown = 0.6f;
        // Bắn thành công thì gọi phát CannonFire, kể cả khi viên pháo sau đó bắn trượt.
        PlaySound(fireClip, 0.78f);
        var direction = (aim - cannon.position).normalized;
        var ball = Shape("Cannonball", PrimitiveType.Sphere, cannon.localPosition + direction*1.3f, Vector3.one*0.45f, Color.white);
        var body = ball.AddComponent<Rigidbody>();
        body.mass = 3;
        body.useGravity = false;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.linearVelocity = direction * 24;
        // Nối va chạm đầu tiên của viên pháo với HitBlock để kiểm tra có cần phát BlockHit không.
        ball.AddComponent<TVCannonBall>().OnHit = HitBlock;

        Destroy(ball, 5);
    }

    private void HitBlock(Rigidbody body)
    {
        // Chỉ phát BlockHit nếu viên pháo va vào một khối còn được theo dõi trong tháp.
        if (body != null && blocks.Contains(body))
            PlaySound(hitClip, 0.82f);
    }

    private void LandBlock(Rigidbody body)
    {
        if (!blocks.Remove(body)) return;
        Destroy(body.gameObject);

        // Group simultaneous landings so a falling tower doesn't clip the audio.
        if (Time.time < nextLandingSound) return;
        // Khối hợp lệ vừa chạm sàn thì phát BlockLand. Nhiều khối rơi cùng lúc chia sẻ khoảng nghỉ 0,065 giây.
        PlaySound(landingClip, 0.7f);
        nextLandingSound = Time.time + 0.065f;
    }

    private void PlaySound(AudioClip clip, float volume)
    {
        if (clip == null) return;
        // Âm giải đố dùng chung thanh âm lượng với TV nên chỉnh Television sẽ ảnh hưởng cả hai.
        // Đây là lệnh Unity phát clip. Hệ số gồm mức của hành động, mức SFX chung và mức Television.
        soundEffects.PlayOneShot(clip, volume * AudioManager.UnitySfxGain(AudioCategory.Television));
    }

    private void FixedUpdate()
    {
        if (arena.IsValid() && GameFlowManager.CurrentState == GameState.TVPuzzle)
            physics.Simulate(Time.fixedDeltaTime);
    }

    private void OnEnable()
    {
        if (view != null) view.enabled = true;
        foreach (var item in Resources.FindObjectsOfTypeAll<FMODUnity.FMODRuntimeManagerOnGUIHelper>())
        {
            if (!item.isActiveAndEnabled || !item.gameObject.scene.IsValid()) continue;
            overlay = item;
            overlay.enabled = false;
            break;
        }
    }
    private void OnDisable()
    {
        // Rời bảng chơi thì dừng tiếng còn phát. Khi thắng, cho tiếng chạm sàn cuối phát hết.
        if (soundEffects != null && !GameFlowManager.IsVictory) soundEffects.Stop();
        if (view != null) view.enabled = false;
        if (overlay != null) overlay.enabled = true;
        overlay = null;
    }

    private void OnDestroy()
    {
        if (soundEffects != null) Destroy(soundEffects.gameObject);
        if (arena.IsValid() && arena.isLoaded) SceneManager.UnloadSceneAsync(arena);
        if (texture != null) { texture.Release(); Destroy(texture); }
        if (material != null) Destroy(material);
    }
    private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static RectTransform Box(string name, Transform parent, Vector2 position, Vector2 size, Color color)
    {
        var rect = Rect(name, parent, position, size);
        rect.gameObject.AddComponent<Image>().color = color;
        return rect;
    }

    private TMP_Text Label(string name, Vector2 position, Vector2 size, int fontSize, string value, TextAlignmentOptions alignment)
    {
        var label = Rect(name, panel, position, size).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.fontSize = fontSize;
        label.alignment = alignment;
        label.text = value;
        label.raycastTarget = false;
        return label;
    }
}
