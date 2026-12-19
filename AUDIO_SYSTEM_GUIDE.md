# Hệ thống âm thanh Unity và FMOD

Game chạy trong [main.unity](Assets/Scenes/main.unity). Unity quyết định lúc nào phát tiếng dựa trên gameplay. Âm thanh có thể phát bằng Unity `AudioSource` hoặc FMOD Event, tùy loại. Project FMOD chính nằm tại [FMOD/Examples.fspro](FMOD/Examples.fspro).

## File nào xử lý phần nào?

| File | Trách nhiệm |
|---|---|
| [AudioManager.cs](Assets/Scripts/Audio/AudioManager.cs) | Quản lý bus BGM và SFX, âm lượng và mute từng nhóm, lưu vào `PlayerPrefs`. Cung cấp hàm phát FMOD theo nhóm và gửi tín hiệu hạ nhạc nền. |
| [AudioCategory.cs](Assets/Scripts/Audio/AudioCategory.cs) | Định nghĩa các nhóm như `Weapons`, `Casings` và `Movement`. Truyền nhóm vào `AudioManager` để lấy đúng mức âm lượng. |
| [MenuAudioManager.cs](Assets/Scenes/script/MenuAudioManager.cs) và [AudioSettingsTabs.cs](Assets/Scripts/UI/AudioSettingsTabs.cs) | Nối slider và nút mute với `AudioManager`. Hai thanh BGM/SFX chỉnh mức tổng, các dòng bên dưới chỉnh từng nhóm. |
| [GameFlowManager.cs](Assets/Scripts/UI/GameFlowManager.cs) | Điều phối nhạc menu, âm kết quả và hành vi âm thanh khi đổi trạng thái game. |
| [AudioSnapshotController.cs](Assets/Scripts/Audio/AudioSnapshotController.cs) và [AudioReverbZoneTrigger.cs](Assets/Scripts/Audio/AudioReverbZoneTrigger.cs) | Bật snapshot Pause, Slow Motion và reverb theo vùng. Cập nhật tham số máu cho event nhịp tim. |
| [AudioTelemetryHUD.cs](Assets/Scripts/Audio/AudioTelemetryHUD.cs) | Bảng debug âm thanh mở bằng `F2`, hiển thị số kênh, snapshot, bề mặt bước chân và lần nhận sát thương gần nhất. |
| [FirstPersonHeadBob.cs](<Assets/Easy Weapons/Scripts/Sample/FirstPersonHeadBob.cs>) | Tính nhịp bước, dò bề mặt dưới chân và phát tiếng bước, rời mặt đất, tiếp đất. Cũng xử lý chuyển động nhún của camera. |
| [PlayerHealth.cs](Assets/Scripts/HealthSystem/PlayerHealth.cs) | Phát đồng thời giọng đau và âm phản ứng theo số sát thương. Phát tiếng tử trận và gửi lượng máu sang hệ thống nhịp tim. |
| [Weapon.cs](<Assets/Easy Weapons/Scripts/Weapon.cs>) và [WeaponSystem.cs](<Assets/Easy Weapons/Scripts/WeaponSystem.cs>) | `Weapon` phát tiếng bắn, nạp, hết đạn qua Unity. `WeaponSystem` phát tiếng đổi súng qua FMOD. |
| [Projectile.cs](<Assets/Easy Weapons/Scripts/Projectile.cs>) và [BulletImpactAudio.cs](Assets/Scripts/Audio/BulletImpactAudio.cs) | Viên đạn vật lý báo điểm va chạm. `BulletImpactAudio` chọn tiếng theo chất liệu và tạo nguồn Unity 3D ở đúng điểm trúng. Súng Raycast cũng gọi hàm này trực tiếp. |
| [SurfaceInteractionAudio.cs](Assets/Scenes/script/SurfaceInteractionAudio.cs) | Phát tiếng vỏ đạn trong `OnCollisionEnter()`. Tra tag bề mặt, chọn clip và biến thiên nhẹ cao độ. Có thời gian nghỉ để tránh phát dồn khi vỏ đạn nảy. |
| [Explosion.cs](<Assets/Easy Weapons/Scripts/Explosion.cs>) và [ExplosiveBarrel.cs](Assets/Scripts/HealthSystem/ExplosiveBarrel.cs) | Xử lý vụ nổ và chuyển sát thương sang `PlayerHealth`. Âm vụ nổ trong bản đồ thuộc nhóm `Explosions`, còn âm phản ứng của người chơi thuộc nhóm `Player`. |
| [TVController.cs](Assets/Scenes/script/TVController.cs), [TVRemote.cs](Assets/Scenes/script/TVRemote.cs) và [TVBlockPuzzle.cs](Assets/Scripts/UI/TVBlockPuzzle.cs) | Điều khiển âm TV, tiếng bấm remote và âm giải đố. TV dùng FMOD 3D, tiếng tích tắc và âm giải đố dùng Unity. |
| [RollingDoor.cs](Assets/Scenes/script/RollingDoor.cs) và [LightingManager.cs](Assets/LightingManager_Assets/LightingManager.cs) | Phát âm FMOD đi theo cửa cuốn và cập nhật tham số `hours` cho nhạc nền ngày đêm. |
| [MenuButtonEffect.cs](Assets/Scenes/MenuButtonEffect.cs) | Phát tiếng giao diện bằng Unity, kể cả khi âm thanh trong bản đồ đang tạm dừng. |

## Âm lượng được tính thế nào?

- Event FMOD thường lấy `CategoryGain(category)`. Bus FMOD áp dụng âm lượng chung, ví dụ SFX. `GameMusic` có hệ số riêng trên bus BGM.
- Tiếng hiệu ứng qua Unity lấy `UnitySfxGain(category)`, tức mức SFX chung nhân với mức của nhóm. Ví dụ SFX 80% và Vỏ đạn 50% cho hệ số 0,4 trước khi tính âm lượng riêng của clip hoặc nguồn.
- Các nhóm hiện có gồm `MenuMusic`, `GameMusic`, `Weapons`, `WeaponSwitch`, `BulletImpacts`, `Casings`, `Movement`, `Player`, `Explosions`, `Environment`, `Television` và `Interface`.
- Với `PlayFmod(..., host, attach: true)`, nguồn âm đi theo `host` khi vật di chuyển. Cửa cuốn dùng cách này. Remote lấy vị trí ban đầu khi gọi hàm.

## Ba luồng âm thanh điển hình

### Bắn súng

1. `Weapon` đọc nút bắn và kiểm tra nhịp bắn, đạn còn lại.
2. Khi bắn thành công, `Weapon.PlayClip()` lấy mức nhóm `Weapons` và gọi `AudioSource.PlayOneShot()`. Tiếng súng có thể phát dù bắn trượt.
3. Đạn trúng vật thể mới có tiếng va chạm từ `BulletImpactAudio`. Vỏ đạn rơi là một âm riêng, do `SurfaceInteractionAudio` phát khi vỏ chạm bề mặt.
4. Tiếng súng Unity có thể gửi tín hiệu `event:/Mix Control/Duck Short` để bộ nén FMOD hạ nhạc nền tạm thời. Âm kết quả có thể dùng `Duck Result`.

### Bước chân, nhảy và tiếp đất

1. `FirstPersonHeadBob` đọc trạng thái chạm đất từ `FirstPersonCharacter` và đo tốc độ ngang thực tế. Khi đang đi trên mặt đất, nó đếm thời gian đến bước tiếp theo. Giá trị mặc định trong code là 0,30 giây khi đi và 0,22 giây khi chạy nhanh bằng Caps Lock.
2. Khi đến một bước, `DetectSurface()` bắn tia xuống tối đa 2,2 m và đọc tag trên Collider trúng tia. Nó gửi `Surface` sang FMOD theo bảng sau.

| Tag | Giá trị `Surface` |
|---|---:|
| `Ground`, tag khác hoặc tia không trúng | 0 |
| `Grass` | 1 |
| `Wood` | 2 |
| `water` | 3 |

3. Khi rời mặt đất, clip `jumpSound` phát qua Unity nếu đã gán. Khi tiếp đất, game có thể phát cả clip `landSound` của Unity và một lớp tiếng bề mặt FMOD. Rơi nhanh hơn làm tiếng tiếp đất to và trầm hơn.

### Nhận sát thương

`PlayerHealth.TakeDamage()` gọi hai event trong cùng lượt xử lý. **Hurt** là giọng đau, có thể đổi câu theo playlist FMOD. **Damage Reaction** chọn đúng một clip theo tham số `Damage` cho mọi nguồn sát thương đi qua hàm này.

| Sát thương của đòn | Clip trong `Damage Reaction` |
|---|---|
| Dưới 20 | Light |
| Từ 20 đến dưới 50 | Medium |
| Từ 50 trở lên | Heavy |

Trong FMOD Studio, mở **Character → Player → Damage Reaction → Damage** để chỉnh vùng phát. Unity làm tròn sát thương xuống trước khi gửi vào parameter rời rạc, nên 19,99 vẫn thuộc Light và 49,99 vẫn thuộc Medium. Giá trị trên 100 dùng vùng Heavy. Game gọi event bằng GUID ổn định. Nếu đòn đánh gây tử trận, event Death phát riêng.

### Âm thanh trong mini-game TV Block Puzzle

[TVBlockPuzzle.cs](Assets/Scripts/UI/TVBlockPuzzle.cs) tạo một `AudioSource` Unity 2D có tên `TV Puzzle SFX`. Khi mini-game được dựng, script tải ba clip trong [TVPuzzleAudio](Assets/Resources/TVPuzzleAudio).

| Tình huống | Clip | Luồng xử lý |
|---|---|---|
| Bắn pháo thành công | `CannonFire.wav` | `TVBlockPuzzle` phát ngay khi còn đạn và đã hết thời gian chờ giữa hai phát. |
| Viên pháo trúng khối | `BlockHit.wav` | [TVCannonBall.cs](Assets/Scripts/UI/TVCannonBall.cs) báo va chạm đầu tiên. `TVBlockPuzzle.HitBlock()` chỉ phát clip nếu vật trúng là một khối trong tháp. |
| Khối rơi chạm sàn | `BlockLand.wav` | [TVPuzzleGround.cs](Assets/Scripts/UI/TVPuzzleGround.cs) báo vật rơi. `TVBlockPuzzle.LandBlock()` bỏ khối khỏi tháp và phát tiếng chạm sàn tối đa một lần mỗi 0,065 giây. |

Ba clip đều phát bằng `PlayOneShot()` và dùng mức **SFX chung × nhóm Television × hệ số riêng của clip**. `TV Puzzle SFX` nằm ngoài GameObject của bảng chơi để tiếng chạm sàn cuối còn có thể nghe khi bảng thắng hiện lên. Xếp lại tháp hoặc rời mini-game theo luồng thường sẽ dừng tiếng đang phát.

## Snapshot và âm thanh môi trường

| Tình huống | Xử lý |
|---|---|
| Menu chính | `GameFlowManager` tạm dừng âm Unity trong bản đồ và hai bus FMOD của gameplay. Nhạc menu chạy trên một nguồn Unity cho phép phát khi listener đang pause. |
| Tạm dừng bằng `Esc` | Game tạm dừng âm Unity trong bản đồ và yêu cầu FMOD bật `snapshot:/Pause`. |
| Máu thấp | `event:/Character/Health` nhận phần trăm máu qua `Health`. Cấu hình FMOD điều khiển nhịp tim và hiệu ứng Health Low. Khi chết, code gửi 100 để tắt hiệu ứng máu thấp. |
| Slow Motion | `Q` mặc định bật hoặc tắt chế độ chậm và `snapshot:/Slow-Motion` trong lúc chơi. |
| Đi vào vùng vang | `AudioReverbZoneTrigger` báo vùng đang đứng. Controller chọn vùng vào gần nhất và cập nhật snapshot khi ra khỏi vùng. |
| TV gặp vật cản | `TVController` dùng `Linecast` để kiểm tra vật cản và cập nhật `Filter`. `Chanel` và `Volume` điều khiển kênh và âm lượng. Giữ đúng chính tả `Chanel` theo project FMOD. |

## Build bank và kiểm tra trong Unity

1. Mở **FMOD/Examples.fspro trong thư mục game**. Unity đang trỏ tới project này, với đường dẫn nguồn bank `FMOD/Build`.
2. Sau khi sửa và lưu FMOD Project, build bank trong FMOD Studio. `Damage Reaction` thuộc bank **SFX**. Khi thêm hoặc đổi tên event, dùng bộ **SFX.bank** và **Master.strings.bank** từ cùng lượt build.
3. Trong Unity, chạy **FMOD → Refresh Banks**. Kiểm tra bank dành cho bản build được cập nhật trong `Assets/StreamingAssets`. Nếu đang Play Mode, dừng rồi chạy lại để runtime nạp bank mới.
4. Mở `main.unity`, bấm Play rồi vào game từ menu. Thử kiểm tra bằng bảng `F2`.

| Thử nhanh | Kết quả cần nghe hoặc thấy |
|---|---|
| Bắn vào kim loại hoặc gỗ | Tiếng súng ở khẩu đang cầm, tiếng chạm tại vị trí trúng. Nếu súng nhả vỏ, tiếng vỏ đến lúc va chạm. |
| Đi, chạy rồi nhảy xuống bề mặt khác | Nhịp chạy nhanh hơn. Tiếng tiếp đất dùng bề mặt mới và thay đổi theo tốc độ rơi. |
| Nhận sát thương từ đạn, rơi hoặc nổ | Nghe Hurt cùng một clip Damage Reaction. Mốc 20 chuyển sang Medium, mốc 50 chuyển sang Heavy. |
| Giảm riêng nhóm Vỏ đạn | Tiếng vỏ giảm. Tiếng bắn vẫn dùng mức nhóm Vũ khí. |
| Bấm `Esc`, hoặc bật TV bằng `X` rồi đi sau tường | Pause áp snapshot. TV bị cản âm khi tường nằm trong lớp vật cản được cấu hình. |

Nếu Console báo `EventNotFoundException`, kiểm tra Unity đang liên kết đúng bản project trong repo, sau đó đối chiếu bank đã build và bank đang nạp. Riêng phản ứng sát thương, code cảnh báo một lần nếu thiếu event và vẫn tiếp tục xử lý máu.
