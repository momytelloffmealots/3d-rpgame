# Tài Liệu Kỹ Thuật Âm Thanh — Dự Án 3D-RPGAME

Tài liệu này mô tả toàn bộ **kiến trúc và 12 kỹ thuật âm thanh** đang được triển khai trong dự án **3D-RPGAME** (Unity 6 + FMOD Studio), giúp thành viên mới, giảng viên hoặc hội đồng đọc hiểu nhanh cách âm thanh vận hành từ mã nguồn Unity tới FMOD Mixer.

---

## 1. Tổng quan & Công nghệ sử dụng

- **Engine:** Unity 6 (`6000.3.11f1`) — Universal Render Pipeline (URP), 1 scene duy nhất [`Assets/Scenes/main.unity`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/Scenes/main.unity).
- **Audio Middleware:** FMOD Studio Unity Integration (7 banks đang được `StudioBankLoader` nạp tại `Assets/StreamingAssets/`: `Master`, `Master.strings`, `SFX`, `bgm`, `tv`, `rolling door`, `remote click`).
- **Tỷ trọng mã nguồn âm thanh:** Toàn dự án có **38 script C#** (7,530 dòng, không tính 72 file plugin FMOD), trong đó **19 script** (5,903 dòng — ~78.4%) xử lý hoặc tích hợp trực tiếp âm thanh.
- **Đặc điểm nổi bật:** Kết hợp **FMOD 3D Events + Dynamic Parameters + Snapshots** với **Unity 3D AudioSource** và **Procedural Audio (`AudioClip.Create`)** tạo hiệu ứng âm thanh tổng hợp trực tiếp bằng toán học (0 KB dung lượng lưu trữ).

---

## 2. Kiến trúc hệ thống Âm thanh

```mermaid
flowchart LR
    subgraph Input ["Gameplay, UI & Môi trường"]
        MENU["MenuAudioManager & MenuButtonEffect\n(Slider / Mute / Hover & Click)"]
        FLOW["GameFlowManager\n(Nhạc Menu + Win/Lose SFX)"]
        HP["PlayerHealth & PlayerFallDamage\n(Máu, Rơi cao, Nổ 3 cấp độ)"]
        MOVE["FirstPersonCharacter & HeadBob\n(Bước chân bề mặt + Chạy CapsLock)"]
        TV["TVController & TVRemote\n(TV 3D, Occlusion, Timer gấp)"]
        ENV["RollingDoor & LightingManager\n(Cửa cuốn 3D, Nhạc Ngày/Đêm)"]
        ZONE["AudioReverbZoneTrigger\n(Hangar & Container Reverb)"]
        WPN["Weapon & SurfaceInteractionAudio\n(Súng, vỏ đạn & vết đạn 3D)"]
    end

    subgraph Core ["Tầng Điều phối Lõi (Assets/Scripts/Audio/)"]
        AM["AudioManager\n• bus:/BGM & bus:/SFX\n• PlayerPrefs\n• Tắt AudioListener trùng"]
        SNAP["AudioSnapshotController\n• snapshot:/Pause & Slow-Motion\n• snapshot:/Reverb/...\n• event:/Character/Health"]
        HUD["AudioTelemetryHUD [F2]\n• Giám sát Voices, Snapshots,\n  Occlusion, Surface & Tốc độ rơi"]
    end

    subgraph Output ["Đầu ra Âm thanh"]
        FMOD["FMOD Studio 2.03\n(*.bank trong StreamingAssets)"]
        UNITY["Unity AudioSource + Procedural DSP\n(AudioClip.Create & AudioReverbZone)"]
    end

    MENU --> AM
    FLOW --> AM
    FLOW --> SNAP
    HP --> AM
    HP --> SNAP
    ZONE --> SNAP

    AM --> FMOD
    SNAP --> FMOD
    MOVE --> FMOD
    TV --> FMOD
    ENV --> FMOD

    FLOW --> UNITY
    HP --> UNITY
    TV --> UNITY
    WPN --> UNITY
    ZONE --> UNITY

    Core -.-> HUD
```

---

## 3. Chi tiết 12 Kỹ thuật Âm thanh trong dự án

### Kỹ thuật 1: FMOD Bus Mixing & Đồng bộ cài đặt (`PlayerPrefs`)
- **Mục đích:** Gom toàn bộ âm lượng vào 2 kênh tổng (`BGM` và `SFX`), đồng bộ cài đặt qua menu và tránh xung đột `AudioListener`.
- **Cơ chế:**
  - `AudioManager` (`[DefaultExecutionOrder(-100)]`) ánh xạ trực tiếp tới `bus:/BGM` và `bus:/SFX` của FMOD, lưu/nạp âm lượng & trạng thái Mute vào `PlayerPrefs` (`Setting_BGM_Volume`, `Setting_SFX_Volume`, v.v.).
  - Khi ở Main Menu, `SetInMainMenu(true)` tạm dừng & tắt tiếng toàn bộ bus trong map để nhường không gian cho nhạc nền Main Menu; khi nhân vật tử trận, tắt bus BGM.
  - Hàm `FixDuplicateAudioListeners()` tự giữ lại `AudioListener` trên `Camera.main` và tắt các listener thừa.
- **File:** [`AudioManager.cs`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/Scripts/Audio/AudioManager.cs), [`MenuAudioManager.cs`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/Scenes/script/MenuAudioManager.cs)

---

### Kỹ thuật 2: Dynamic Mixing — Pause & Low-Health Heartbeat
- **Mục đích:** Tự động làm dịu không gian khi tạm dừng và tạo cảm giác nguy kịch khi người chơi còn dưới 25% máu.
- **Cơ chế:**
  - **Pause:** Khi bấm `Esc`, `AudioSnapshotController.SetPaused(true)` kích hoạt `snapshot:/Pause` để hạ volume các bus game mượt mà mà không phải tự tay dừng từng nguồn âm.
  - **Low-Health Heartbeat:** Duy trì Persistent Event `event:/Character/Health` với tham số `"Health"` (`0..100`). Khi máu xuống dưới `25%`, FMOD tự phát tiếng tim đập lặp kết hợp `snapshot:/Health Low` (lọc Low-pass trên Music và giảm Ambience/Weapons). Đồng thời code C# khuếch đại `heartbeatVolume = 3.5` và tăng pitch dần lên tới `1.25x` theo mức độ nguy kịch để tiếng tim đập rõ và dồn dập hơn. Khi chết (`isDead == true`), trả `"Health"` về `100` để ngắt nhịp tim.
- **File:** [`AudioSnapshotController.cs`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/Scripts/Audio/AudioSnapshotController.cs), [`PlayerHealth.cs`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/Scripts/HealthSystem/PlayerHealth.cs)
- **Cách test:** Bấm `Esc` (Pause); bấm `[H]` vài lần để tụt máu dưới 25% nghe tim đập, bấm `[J]` hồi máu hoặc `[K]` chết để tắt tim đập.

---

### Kỹ thuật 3: Slow-Motion Dynamic Mixing (`[Q]`)
- **Mục đích:** Đồng bộ hóa hiệu ứng làm chậm thời gian giữa hình ảnh/vật lý và âm thanh.
- **Cơ chế:**
  - Khi bấm `[Q]`, `AudioSnapshotController.ToggleSlowMotion()` chỉnh `Time.timeScale = 0.35f` (và `Time.fixedDeltaTime = 0.02f * Time.timeScale` để vật lý mượt), đồng thời kích hoạt FMOD `snapshot:/Slow-Motion` (hạ pitch `-24 semitones` trên bus `SFX`).
  - `GameFlowManager` tự động tắt Slow-Motion và trả `Time.fixedDeltaTime = 0.02f` khi mở Pause, Chết, Thắng hoặc Về Menu.
- **File:** [`AudioSnapshotController.cs`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/Scripts/Audio/AudioSnapshotController.cs), [`GameFlowManager.cs`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/Scripts/UI/GameFlowManager.cs)

---

### Kỹ thuật 4: Reverb Zones theo không gian (Hangar & Container)
- **Mục đích:** Mô phỏng độ vang âm thanh thay đổi tự nhiên khi người chơi di chuyển giữa ngoài trời và trong nhà xưởng / container kín.
- **Cơ chế:**
  - `AudioReverbZoneTrigger` gắn trên `BoxCollider (isTrigger = true)` đặt thủ công tại `--- AUDIO_ZONES ---/ReverbZone_Hangar` (`CaveReverb` → `snapshot:/Reverb/Cave Reverb`) và `ReverbZone_Container` (`SewerReverb` → `snapshot:/Reverb/Sewer Reverb`), đồng thời bật/tắt kèm `AudioReverbZone` của Unity để tiếng súng/tiếp đất `AudioSource` cũng có độ vang.
  - `AudioSnapshotController` quản lý danh sách vùng đang đứng theo kiểu **stack (`activeReverbZones`)**: nếu đi qua 2 vùng giao nhau rồi thoát vùng mới, hệ thống tự trả về vùng trước đó trước khi về trạng thái `Ngoài trời (Dry)`.
- **File:** [`AudioReverbZoneTrigger.cs`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/Scripts/Audio/AudioReverbZoneTrigger.cs), [`AudioSnapshotController.cs`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/Scripts/Audio/AudioSnapshotController.cs)

---

### Kỹ thuật 5: Âm thanh 3D & Cản âm vật lý (Audio Occlusion) trên TV
- **Mục đích:** Nguồn âm thanh định hướng theo khoảng cách/góc quay đầu và bị đục tiếng khi có tường che khuất.
- **Cơ chế:**
  - `TVController` gắn FMOD 3D Event `event:/television` lên GameObject TV qua `RuntimeManager.AttachInstanceToGameObject`.
  - Hỗ trợ bật/tắt, đổi kênh (`"Chanel"` `0..2`, qua kênh nhiễu `noiseIndex = 4` trong `0.25s`) và chỉnh âm lượng (`"Volume"`) thông qua `TVRemote`.
  - Mỗi khung hình khi TV bật, hàm `CheckOcclusion()` bắn tia `Physics.Linecast(TV, Player, obstacleLayer)`. Nếu bị tường chắn, kéo mục tiêu `"Filter"` lên `1` (ngược lại `0`) và làm mượt bằng `Mathf.Lerp` để bộ lọc Low-pass của FMOD đóng/mở tự nhiên, không bị giật cục.
- **File:** [`TVController.cs`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/Scenes/script/TVController.cs), [`TVRemote.cs`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/Scenes/script/TVRemote.cs)
- **Cách test:** Hướng tâm vào TV, bấm `[X]` bật TV, `[F]` đổi kênh, `[.]`/`[,]` chỉnh âm lượng, sau đó đi ra sau bức tường để nghe tiếng bị lọc đục.

---

### Kỹ thuật 6: Nhạc nền động theo Chu kỳ Ngày/Đêm
- **Mục đích:** Nhạc nền và âm sắc không gian biến chuyển liên tục theo thời gian trong ngày (sáng – trưa – chiều – tối).
- **Cơ chế:** `LightingManager` khởi tạo `event:/daynight` khi vào Play Mode và truyền liên tục biến `TimeOfDay` (`0..24`) vào Parameter `"hours"` của FMOD để tự động chuyển lớp nhạc nền theo khung giờ.
- **File:** [`LightingManager.cs`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/LightingManager_Assets/LightingManager.cs)

---

### Kỹ thuật 7: Bước chân 3D đa bề mặt & Chạy nhanh (`[CapsLock]`)
- **Mục đích:** Tiếng bước chân thay đổi cả **chất liệu mặt đất** lẫn **nhịp điệu & lực bước** giữa đi bộ và chạy nhanh.
- **Cơ chế:**
  - `FirstPersonCharacter` dùng phím `[CapsLock]` để bật/tắt chạy nhanh (`sprintSpeedMultiplier = 1.65f`).
  - `FirstPersonHeadBob` bắn tia `Physics.Raycast` hướng xuống dưới chân, đọc `Tag` bề mặt (`Ground` → `0`, `Grass` → `1`, `Wood` → `2`, `water` → `3`) và truyền vào Parameter `"Surface"` của `event:/Character/Player Footsteps` tại vị trí 3D nhân vật.
  - Khi đi bộ dùng nhịp `TimeInterval = 0.30s` (`walkVolume = 0.85`, pitch `0.95..1.03`); khi bật `[CapsLock]` dùng nhịp dồn dập `sprintStepInterval = 0.22s` (`sprintVolume = 1.25`, pitch `1.06..1.16`) mà vẫn giữ đúng chất liệu bề mặt đang đứng.
- **File:** [`FirstPersonCharacter.cs`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/Easy%20Weapons/Scripts/Sample/FirstPersonCharacter.cs), [`FirstPersonHeadBob.cs`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/Easy%20Weapons/Scripts/Sample/FirstPersonHeadBob.cs)

---

### Kỹ thuật 8: Tiếp đất & Sát thương rơi theo Vận tốc
- **Mục đích:** Nhảy nhẹ xuống đất chỉ kêu khẽ, nhưng rơi từ trên cao xuống sẽ tạo tiếng va chạm mạnh, trầm nặng và tiếng đau rõ rệt hơn.
- **Cơ chế:**
  - Khi ở trên không, `FirstPersonHeadBob` ghi nhận vận tốc rơi lớn nhất `peakFallSpeed`. Lúc vừa chạm đất, chuẩn hóa vào `[0..1]` (`minImpactSpeed = 2 m/s` → `maxImpactSpeed = 16 m/s`) để co giãn âm lượng (`0.35 → 1.45`) và hạ pitch (`1.12 → 0.72`) cho cả `landSound` lẫn FMOD Surface impact (`0.7 → 1.55`, pitch `1.06 → 0.78`).
  - Nếu rơi vượt ngưỡng an toàn (`> 3.5m`), `PlayerFallDamage` tính `fallIntensity` (`0..1`) truyền vào `PlayerHealth.TakeDamage(..., DamageSource.Fall, fallIntensity)` để tiếng đau (`event:/Character/Player/Hurt`) cũng to và trầm tương ứng.
- **File:** [`FirstPersonHeadBob.cs`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/Easy%20Weapons/Scripts/Sample/FirstPersonHeadBob.cs), [`PlayerFallDamage.cs`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/Scripts/HealthSystem/PlayerFallDamage.cs), [`PlayerHealth.cs`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/Scripts/HealthSystem/PlayerHealth.cs)

---

### Kỹ thuật 9: Sát thương Vụ nổ phân tầng 3 mức & Hiệu ứng Ù tai (Tinnitus)
- **Mục đích:** Khi người chơi bị nổ (thùng bom, tên lửa, lựu đạn...) gây mất máu, âm thanh phản ứng cơ thể phải phân biệt rõ mức độ thương tích.
- **Cơ chế:**
  - `Explosion.cs` và `ExplosiveBarrel.cs` gửi `DamageSource.Explosion` kèm lượng máu mất trực tiếp tới `PlayerHealth.TakeDamage`.
  - `PlayerHealth.PlayExplosionDamageSound(damage)` phân thành **3 cấp độ**:
    1. **Light (`< 20 HP` — Xây xát):** Chấn nhẹ + xẹt mảnh ngắn (`0.35s`).
    2. **Medium (`20 – 49 HP` — Chấn động):** Cú dội trầm vào ngực + luồng khí ép + ù nhẹ thoáng qua (`0.95s`).
    3. **Heavy (`≥ 50 HP` — Ù tai / Tinnitus):** Cú đập sub-bass mạnh + tiếng ù tai tần số cao (`~3500 Hz`) ngân và tắt dần trong `2.6s`.
- **File:** [`Explosion.cs`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/Easy%20Weapons/Scripts/Explosion.cs), [`ExplosiveBarrel.cs`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/Scripts/HealthSystem/ExplosiveBarrel.cs), [`PlayerHealth.cs`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/Scripts/HealthSystem/PlayerHealth.cs)

---

### Kỹ thuật 10: Procedural Audio (Tổng hợp âm thanh bằng toán học — 0 KB file âm)
- **Mục đích:** Tự tạo sóng âm bằng `AudioClip.Create` + `SetData` ngay khi khởi động, không tốn dung lượng file `.wav`/`.mp3` mà vẫn dễ chỉnh thông số.
- **Các âm thanh Procedural đang dùng:**
  - **Timer đếm ngược TV (`TVController.CreateTickClip`).** C# tạo mỗi tiếng tích bằng sóng sin `1450 Hz` trong `40 ms`, sau đó để các mẫu còn lại bằng `0` để tạo khoảng lặng. Clip mono dài `0,2 giây` chứa hai tiếng tích bắt đầu cách nhau `0,1 giây`. Game phát clip qua `AudioSource` 3D trên TV. Khoảng cách giữa các lần phát giảm từ `4,0 giây` lúc đầu xuống `0,14 giây` sát hết giờ. Trong 20 giây cuối, hệ số cao độ tăng từ `1,0` đến `1,32` và hệ số âm lượng tăng từ `1,0` đến `1,35`.
  - **Âm thanh Win / Lose (`GameFlowManager`):** Fanfare chiến thắng (`C5–E5–G5–C6`, `1.25s`) khi giải xong TV Puzzle (`GameState.Victory`) và Stinger thua (`G3–Eb3–C3–G2`, `1.35s`) khi hết giờ / tử trận (`Dead` / `TVExpired`). Có sẵn ô Inspector để ghi đè bằng file âm ngoài nếu muốn.
  - **3 lớp sát thương Vụ nổ (`PlayerHealth`):** Tổng hợp bằng sóng sin trượt tần + nhiễu trắng + sóng ù tai tinnitus (cũng hỗ trợ ghi đè bằng clip riêng trên Inspector).
- **File:** [`TVController.cs`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/Scenes/script/TVController.cs), [`GameFlowManager.cs`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/Scripts/UI/GameFlowManager.cs), [`PlayerHealth.cs`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/Scripts/HealthSystem/PlayerHealth.cs)

---

### Kỹ thuật 11: Âm thanh Bám vật thể 3D, Va chạm Vật lý & UI/Minigame
- **Âm thanh bám vật thể (`RollingDoor.cs`):** Dùng `RuntimeManager.PlayOneShotAttached` để nguồn âm 3D bám theo cánh cửa cuốn khi trượt lên/xuống.
- **Va chạm vật lý & Random Pitch (`SurfaceInteractionAudio.cs`):** Gắn trên vỏ đạn và vết đạn của 8 vũ khí (`Weapon.cs`). Khi va chạm (`OnCollisionEnter`), tra `Tag` bề mặt (fallback `"Any"`/`"Untagged"`), random clip + random pitch (`0.95..1.05`) + `collisionCooldown = 0.05s` chống vỡ tiếng khi vỏ đạn nảy nhiều lần.
- **UI bất chấp Pause (`MenuButtonEffect.cs`):** Bật `ignoreListenerPause = true` để SFX Hover/Click vẫn kêu mượt khi `Time.timeScale == 0` (Main Menu / Pause).
- **Minigame chống chồng tiếng (`TVBlockPuzzle.cs`):** Gắn giới hạn `nextLandingSound` (`65ms`) để tháp khối đổ đồng loạt không gây clipping.
- **Âm thanh môi trường công nghiệp 3D:** Đặt trực tiếp trên các quạt thông gió (`Fan_v1_1`) và nhà xưởng (`Hangar_v2_6`, `Hangar_v5_5`, `Hangar_v6_1`, `Hangar_v7`) trong `Map_v2`.

---

### Kỹ thuật 12: Audio Telemetry HUD thời gian thực (`[F2]`)
- **Mục đích:** Bảng chứng minh kỹ thuật trực tiếp ngay trên màn hình khi thuyết trình, không cần mở Profiler rời.
- **Cơ chế:** Bấm `[F2]` bật/tắt bảng `AudioTelemetryHUD` (cập nhật mỗi `0.5s`, không gây rác bộ nhớ). Hiển thị:
  1. **Nguồn âm & Voice Virtualization:** Số `AudioSource` đang phát/tổng, số `StudioEventEmitter`, số kênh FMOD **Real vs Virtual** (`RuntimeManager.CoreSystem.getChannelsPlaying`), số vùng Reverb đã đặt.
  2. **Dynamic Mixing & Snapshots:** Trạng thái `Pause`, `Health Low`, `Slow-Motion [Q]`, `Reverb Zone` hiện tại.
  3. **Nhân vật & Va chạm:** `Đi bộ` / `Chạy nhanh [CapsLock]`, `Surface` đang đứng, vận tốc & `%` tiếp đất gần nhất, mức sát thương nổ gần nhất.
  4. **Tham số FMOD động:** Trạng thái TV, `% Occlusion Filter`, giờ Ngày/Đêm (`hours`), `% Máu`.
- **File:** [`AudioTelemetryHUD.cs`](file:///c:/Users/phu/game%20project/3d%20rpgame/Assets/Scripts/Audio/AudioTelemetryHUD.cs)

---

## 4. Bảng phím tắt & Kịch bản Demo nhanh (5 bước)

| Phím | Chức năng âm thanh kiểm chứng |
|---|---|
| **`[F2]`** | Bật / Tắt bảng **Audio Telemetry HUD** |
| **`[WASD]` + `[CapsLock]`** | Đi bộ / Bật **Chạy nhanh**, đi qua đất – cỏ (`Grass`) – gỗ (`Wood`) – nước (`water`) |
| **`[Space]`** | Nhảy thường vs nhảy từ bục cao để nghe tiếp đất & sát thương rơi theo vận tốc |
| **`[X]` / `[F]` / `[.]` / `[,]`** | Nhìn TV/Cửa cuốn để Bật/Tắt, đổi kênh TV, chỉnh âm lượng; đi ra sau tường test **Occlusion** |
| **`[Q]`** | Bật / Tắt **Slow-Motion** (`0.35x` + `snapshot:/Slow-Motion`) |
| **`[H]` / `[J]` / `[K]` / `[R]`** | Hạ máu < 25% nghe **Tim đập + Health Low** / Hồi máu / Tự sát (nghe Win/Lose & Death) / Hồi sinh |
| **`[E]` / Bắn thùng đỏ (`1–8`)** | Kích nổ thùng bom ở khoảng cách xa/gần để test **3 mức âm thanh sát thương nổ** |
| **`[Esc]`** | Mở Pause Menu test **`snapshot:/Pause`** & kéo Slider `BGM`/`SFX` |

### Gợi ý trình tự demo trong ~2 phút:
1. Vào game → mở **`[F2]`** cho hội đồng thấy bảng thông số thực (nguồn 3D, Voice Virtualization, Reverb, Occlusion).
2. Đi bộ qua **đất – cỏ – nhà gỗ – vũng nước**, bật **`[CapsLock]`** chạy nhanh để nghe bước chân đổi nhịp và chất liệu.
3. Bước vào **Hangar** (`ReverbZone_Hangar`) bật TV (`[X]`), đổi kênh (`[F]`), đi ra sau tường nghe **Occlusion Filter**, bấm **`[Q]`** thử **Slow-Motion** và bấm súng thử tiếng vang trong nhà xưởng.
4. Nhảy từ cao xuống / đứng gần **thùng bom đỏ** bấm **`[E]`** để nghe tiếng tiếp đất theo vận tốc, **3 mức phản ứng vụ nổ (tới mức Ù tai)** và **Tim đập khi máu < 25%**.
5. Chờ 20s cuối nghe **Timer tăng tốc dồn dập**, hoặc lại gần TV bấm **`[Enter]`** giải puzzle để nghe **Victory Fanfare** (hoặc hết giờ / chết để nghe **Lose Stinger**).

---

## 5. Cấu trúc thư mục liên quan

```text
Assets/
├── Scenes/
│   ├── main.unity                     # Scene duy nhất của dự án
│   ├── MenuButtonEffect.cs            # SFX Hover/Click bất chấp Pause
│   └── script/
│       ├── TVController.cs            # TV 3D, Occlusion Filter, Timer procedural
│       ├── TVRemote.cs                # Bấm nút 3D điều khiển TV & Cửa cuốn
│       ├── RollingDoor.cs             # Âm thanh bám vật thể 3D
│       ├── MenuAudioManager.cs        # UI Slider/Mute đồng bộ AudioManager
│       └── SurfaceInteractionAudio.cs # Va chạm vật lý 3D cho vỏ đạn/vết đạn
├── Scripts/
│   ├── Audio/
│   │   ├── AudioManager.cs            # Quản lý bus:/BGM & bus:/SFX + PlayerPrefs
│   │   ├── AudioSnapshotController.cs # Pause, Health Low, Slow-Motion, Reverb stack
│   │   ├── AudioReverbZoneTrigger.cs  # Trigger Reverb Zone thủ công + Gizmo
│   │   └── AudioTelemetryHUD.cs       # HUD thông số âm thanh [F2]
│   ├── HealthSystem/
│   │   ├── PlayerHealth.cs            # Hurt/Die FMOD + 3 mức Explosion Damage Audio
│   │   ├── PlayerFallDamage.cs        # Tính cường độ rơi 0..1
│   │   └── ExplosiveBarrel.cs         # Kích nổ truyền DamageSource.Explosion
│   └── UI/
│       ├── GameFlowManager.cs         # Nhạc Main Menu, Pause/Slow-Mo, Win/Lose SFX
│       └── TVBlockPuzzle.cs           # SFX minigame chống chồng tiếng
├── LightingManager_Assets/
│   └── LightingManager.cs             # Nhạc ngày/đêm động theo Parameter "hours"
├── Easy Weapons/Scripts/
│   ├── Weapon.cs & Explosion.cs       # SFX súng/nổ + truyền DamageSource.Explosion
│   └── Sample/
│       ├── FirstPersonCharacter.cs    # Chế độ chạy nhanh [CapsLock]
│       └── FirstPersonHeadBob.cs      # Bước chân Surface FMOD + tiếp đất theo vận tốc
└── StreamingAssets/                   # 7 FMOD banks đã build (*.bank)
```

---

## 6. Ghi chú tùy biến nhanh trên Unity Inspector
- **Thay nhạc / SFX Win-Lose:** Chọn `--- SYSTEMS ---/GameFlowManager` → gán clip vào `Victory Clip` / `Lose Clip` (để trống = dùng âm tổng hợp sẵn).
- **Chỉnh độ to tiếng tim đập:** Chọn `--- SYSTEMS ---/AudioSystem` → chỉnh `Heartbeat Volume` (`0.5..5`) và `Heartbeat Max Pitch`.
- **Thay âm thanh dính nổ:** Chọn `Regular_Character` → chỉnh ngưỡng máu mất (`Medium/Heavy Explosion Damage Threshold`) hoặc gán clip vào `Explosion Hit Light/Medium/Heavy Clip`.
- **Đặt thêm vùng vang (Reverb Zone):** Nhân đôi `--- AUDIO_ZONES ---/ReverbZone_Hangar` hoặc `ReverbZone_Container`, kéo tới vị trí mong muốn, chỉnh `BoxCollider.size` và chọn `Preset` (`CaveReverb` / `SewerReverb`).
- **Liên kết lại FMOD Studio Project (nếu cần sửa/build lại bank):** Menu **FMOD → Edit Settings** → trỏ `Studio Project Path` tới `C:\Users\phu\Documents\SFX_Resources\Examples.fspro` → **Build (`F7`)** trong FMOD Studio → **FMOD → Refresh Banks** trong Unity.
