# Wave Management Logic - Improved Enemy Tracking

## ✅ **Logic mới được implement:**

### 🎯 **Điều kiện wave tiếp theo:**
- **Không còn tự động** sau khi spawn xong enemies
- **Chỉ chuyển wave** khi **TẤT CẢ** enemies trong wave hiện tại đã:
  - ✅ **Chết** (bị player/turret tiêu diệt)
  - ✅ **Đến base** (gây damage cho base rồi biến mất)

### 🕐 **Countdown logic:**
- **Vừa vào phòng**: Countdown 3 giây cho wave đầu tiên
- **Hoàn thành wave**: Countdown `waveSet.waveInterval` giây cho wave tiếp theo
- **Đang spawn/combat**: Ẩn countdown
- **Hết tất cả wave**: Ẩn countdown, kích hoạt victory

## 🔄 **Luồng hoạt động chi tiết:**

### 1. **Khởi tạo game:**
```
SpawnPoint.Start() → nextWaveTime = Time.time + 3f → isWaitingForNextWave = true
→ Countdown "Next Wave In: 3.0s" → StartNextWave()
```

### 2. **Trong wave:**
```
StartNextWave() → SpawnEnemies() → enemyScript.spawnPoint = this
→ HideCountdown() → Spawn từng enemy với interval
→ remainingEnemies = wave.enemyCount, spawnedEnemies tăng dần
```

### 3. **Enemy bị tiêu diệt/đến base:**
```
Enemy.Die() / Enemy.ReachBase() → spawnPoint.OnEnemyRemoved()
→ remainingEnemies-- → UpdateWaveInfo() → CheckWaveCompletion()
```

### 4. **Wave completion:**
```
remainingEnemies <= 0 && !isSpawning → currentWaveIndex++
→ nextWaveTime = Time.time + waveInterval → isWaitingForNextWave = true
→ Countdown hiện "Next Wave In: X.Xs"
```

### 5. **Victory condition:**
```
currentWaveIndex >= waveSet.waves.Length → WinGame()
→ GameManager.TriggerVictory() → GameScreenController shows win screen
```

## 📊 **State tracking:**

| Variable | Purpose | When Updated |
|----------|---------|-------------|
| `remainingEnemies` | Enemies chưa chết/đến base | OnEnemyRemoved(), StartNextWave() |
| `spawnedEnemies` | Enemies đã spawn trong wave | SpawnEnemies() loop |
| `isSpawning` | Đang trong quá trình spawn | SpawnEnemies() start/end |
| `isWaitingForNextWave` | Đang countdown cho wave tiếp theo | CheckWaveCompletion(), Update() |
| `nextWaveTime` | Thời gian bắt đầu wave tiếp theo | Start(), CheckWaveCompletion() |

## 🎮 **UI Experience:**

### **Player thấy:**
1. **Vào game**: "Next Wave In: 3.0s"
2. **Wave bắt đầu**: Countdown biến mất, "Wave 1 - Enemies: 5"
3. **Kill enemies**: "Wave 1 - Enemies: 4", "Wave 1 - Enemies: 3"...
4. **Last enemy killed**: "Wave 1 - Enemies: 0"
5. **Wave completed**: "Next Wave In: 10.0s" (countdown cho wave 2)
6. **Repeat**: Cho đến wave cuối
7. **All waves done**: Victory screen

### **Debug logs:**
```
"SpawnPoint: Countdown to first wave started!"
"Wave 1: Đã spawn 5 enemies. Đợi tất cả chết hoặc đến base..."
"Enemy removed. Remaining: 4"
"Enemy removed. Remaining: 3"
...
"Enemy removed. Remaining: 0"
"Wave 1 hoàn thành! Wave tiếp theo trong 10 giây."
"Tất cả wave đã hoàn thành!"
"SpawnPoint: MasterClient triggering victory!"
```

## 🔧 **Technical Implementation:**

### **Enemy.cs changes:**
```csharp
public SpawnPoint spawnPoint; // Reference để báo cáo

private void Die()
{
    if (spawnPoint != null) spawnPoint.OnEnemyRemoved();
    Destroy(gameObject);
}

private void ReachBase() 
{
    Base.TakeDamage(damage);
    if (spawnPoint != null) spawnPoint.OnEnemyRemoved();
    Destroy(gameObject);
}
```

### **SpawnPoint.cs key methods:**
```csharp
public void OnEnemyRemoved() // Called by Enemy
void CheckWaveCompletion()   // Check if wave done
void Update()                // Handle countdown & wave timing
```

## ✅ **Benefits achieved:**

- **🎯 Accurate tracking**: Chỉ chuyển wave khi thực sự xong
- **🎮 Better UX**: Player biết rõ khi nào có wave tiếp theo  
- **⚖️ Fair gameplay**: Không thể "rush" qua wave bằng cách chờ
- **🔄 Event-driven**: Clean separation giữa Enemy logic và Wave logic
- **🌐 Multiplayer safe**: Vẫn hoạt động với MasterClient authority

## 🚀 **Ready to test:**
1. **Spawn wave** → enemies appear
2. **Kill some** → remaining count decreases
3. **Kill all** → countdown starts for next wave
4. **Wait** → next wave begins
5. **Complete all waves** → victory screen

Perfect wave management system! 🎉
