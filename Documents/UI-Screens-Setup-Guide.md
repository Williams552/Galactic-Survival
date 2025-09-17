# Hướng Dẫn Setup GameScreenController (Victory/Defeat Unified)

## Tổng quan
**Đã gom chung** Victory/Defeat vào `GameScreenController.cs` thay vì tách riêng:
- ✅ **Ít file hơn**: Dễ quản lý, không phân tán logic
- ✅ **Shared logic**: Buttons, animations, transitions chung  
- ✅ **Consistency**: Cùng style, behavior cho tất cả screens
- ✅ **Centralized**: Một chỗ quản lý tất cả game state UI

## Files Structure
```
Assets/Scripts/UI/
├── HUDManager.cs (Inventory, Health, Warehouse display)
├── WaveUIController.cs (Wave info, countdown - đã làm sạch)
└── Screens/
    └── GameScreenController.cs (Victory + Defeat unified)
```

## Setup Unity Editor

### 1. Tạo cấu trúc UI Canvas
```
Canvas (Main UI)
├── HUD (GameObject - luôn hiển thị)
│   ├── InventoryText (TextMeshPro)
│   ├── WarehouseText (TextMeshPro)
│   ├── HealthBar (Slider/Image)
│   └── WaveInfo (TextMeshPro)
├── Screens (GameObject - container)
│   ├── WinScreen (GameObject - ẩn ban đầu)
│   │   ├── Background (Image - màu đen alpha 0.8)
│   │   └── VictoryPanel (Panel)
│   │       ├── TitleText (TextMeshPro - "CHIẾN THẮNG!")
│   │       ├── SubtitleText (TextMeshPro - "Hoàn thành tất cả wave!")
│   │       ├── ButtonContainer (Horizontal Layout Group)
│   │       │   ├── ReplayButton (Button - "Chơi Lại")
│   │       │   └── MenuButton (Button - "Về Menu")
│   │       └── [Optional] ScoreText, AnimationEffects
│   └── DefeatScreen (GameObject - ẩn ban đầu)
│       ├── Background (Image - màu đỏ đậm alpha 0.7)
│       └── DefeatPanel (Panel)
│           ├── TitleText (TextMeshPro - "THẤT BẠI!")
│           ├── SubtitleText (TextMeshPro - "Căn cứ đã bị phá hủy")
│           └── ButtonContainer (Horizontal Layout Group)
│               ├── RetryButton (Button - "Thử Lại")
│               └── MenuButton (Button - "Về Menu")
```

### 2. Tạo GameObjects quản lý
```
GameManagers (Empty GameObject)
├── GameManager (có component GameManager + PhotonView)
├── GameScreenController (component GameScreenController)
└── WaveUIManager (có component WaveUIController)
```

### 3. Gán References trong Inspector

#### GameScreenController (Unified):
- **Win Screen**: Kéo `Canvas/Screens/WinScreen` vào
- **Win Replay Button**: Kéo `WinScreen/.../ReplayButton` vào  
- **Win Menu Button**: Kéo `WinScreen/.../MenuButton` vào
- **Defeat Screen**: Kéo `Canvas/Screens/DefeatScreen` vào
- **Defeat Retry Button**: Kéo `DefeatScreen/.../RetryButton` vào  
- **Defeat Menu Button**: Kéo `DefeatScreen/.../MenuButton` vào
- **Screen Animator**: (Tùy chọn) Animator cho cả Victory/Defeat

#### WaveUIController (đã đơn giản hóa):
- **Wave Info Text**: Kéo `Canvas/HUD/WaveInfo` vào
- **Countdown Text**: Kéo text hiển thị countdown vào

### 4. Đảm bảo Initial State
- `WinScreen.SetActive(false)` 
- `DefeatScreen.SetActive(false)`
- Chỉ HUD components được active ban đầu

## Luồng hoạt động

### Victory Flow:
1. SpawnPoint phát hiện hoàn thành wave cuối
2. MasterClient gọi `GameManager.TriggerVictory()`
3. GameManager broadcast RPC `RPC_TriggerVictory` 
4. Tất cả clients nhận được → `GameState.Victory`
5. `WinScreenController.HandleGameStateChanged()` → hiển thị WinScreen
6. Sau 3 giây → về menu

### Defeat Flow:
1. PlayerHealth hoặc BaseHealth = 0
2. MasterClient gọi `GameManager.TriggerDefeat()`
3. GameManager broadcast RPC `RPC_TriggerDefeat`
4. Tất cả clients → `GameState.Defeat`
5. `DefeatScreenController.HandleGameStateChanged()` → hiển thị DefeatScreen
6. Sau 3 giây → về menu

## Code cần cập nhật

### Trong PlayerHealth hoặc BaseHealth:
```csharp
void Die()
{
    // Logic chết hiện tại...
    
    // Chỉ MasterClient trigger defeat
    if (PhotonNetwork.IsMasterClient && GameManager.Instance != null)
    {
        GameManager.Instance.TriggerDefeat(3f);
    }
}
```

### Xóa code cũ:
- Trong `SpawnPoint.cs`: Xóa tham chiếu `uiController?.ShowWinScreen();` 
- Trong các script khác: Xóa tham chiếu trực tiếp đến winScreen

## Testing Checklist
- [ ] WinScreen chỉ hiện khi hoàn thành wave cuối
- [ ] DefeatScreen chỉ hiện khi player/base chết  
- [ ] Buttons hoạt động đúng (Replay, Menu, Retry)
- [ ] Multiplayer: tất cả clients thấy cùng screen cùng lúc
- [ ] Late joiners: nhận đúng state khi vào giữa victory/defeat
- [ ] Animations chạy mượt (nếu có)
- [ ] Không conflict với HUD elements

## Mở rộng tương lai
- Thêm `PauseScreenController` 
- Thêm `SettingsScreenController`
- Tích hợp animation system thống nhất
- Âm thanh victory/defeat
- Leaderboard/Score tracking
