# MasterClient Authority Implementation for Victory/Defeat

## Overview
Implemented Option A: MasterClient authority for Victory/Defeat decisions with RPC broadcast to ensure synchronized game state across all clients.

## Changes Made

### 1. GameManager.cs Updates
- **Added Photon Support**: Now inherits from `MonoBehaviourPunCallbacks` and requires `PhotonView` component
- **MasterClient Authority**: Only MasterClient can call `TriggerVictory()` and `TriggerDefeat()`
- **RPC Broadcasting**: Uses `RpcTarget.AllBuffered` to ensure late joiners receive game state
- **Fallback Support**: Still works in offline mode for single-player

### 2. SpawnPoint.cs Updates
- **MasterClient Check**: Only MasterClient triggers victory when all waves are completed
- **Added Logging**: Clear debug messages to track who's triggering victory
- **UI Independence**: Local UI (winScreen) can still show on each client independently

## How It Works

### Victory Flow (Multiplayer)
1. **Wave Completion Detection**: `SpawnPoint` detects when all waves are completed
2. **MasterClient Authority**: Only MasterClient calls `GameManager.TriggerVictory()`
3. **RPC Broadcast**: GameManager sends `RPC_TriggerVictory` to all clients via `AllBuffered`
4. **State Synchronization**: All clients receive the RPC and set `GameState.Victory`
5. **UI Updates**: Each client's UI controllers listen to `OnGameStateChanged` event
6. **Scene Transition**: After delay, all clients return to main menu

### Key Benefits
- **Prevents Race Conditions**: Only one authority decides victory
- **Synchronized State**: All clients have the same game state
- **Late Joiner Support**: `AllBuffered` ensures late joiners get the current state
- **Network Resilience**: If MasterClient leaves, Photon automatically assigns new one

## Setup Instructions

### 1. GameManager Setup
```csharp
// Ensure GameManager GameObject has PhotonView component
// PhotonView should be owned by MasterClient
// Assign a unique ViewID in the scene or use PUN's auto-assignment
```

### 2. Usage Examples
```csharp
// Correct: Only MasterClient should call this
if (PhotonNetwork.IsMasterClient)
{
    GameManager.Instance.TriggerVictory(3f);
}

// Incorrect: Don't let all clients call this
GameManager.Instance.TriggerVictory(); // Will show warning if not MasterClient
```

### 3. UI Controller Setup (2 Cách)

#### Cách 1: WinScreenController riêng (Khuyến nghị)
```csharp
public class WinScreenController : MonoBehaviour
{
    public GameObject winScreen;
    
    private void OnEnable()
    {
        GameManager.Instance.OnGameStateChanged += HandleGameStateChanged;
    }
    
    private void OnDisable()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
    }
    
    private void HandleGameStateChanged(GameState newState)
    {
        winScreen.SetActive(newState == GameState.Victory);
    }
}
```

#### Cách 2: Chỉnh WaveUIController hiện có
```csharp
// Trong WaveUIController.cs, thêm listener cho GameManager
private void OnEnable()
{
    GameManager.Instance.OnGameStateChanged += HandleGameStateChanged;
}

private void HandleGameStateChanged(GameState newState)
{
    winScreen.SetActive(newState == GameState.Victory);
}
```

#### Setup Unity Editor:
1. **Tạo Win Screen GameObject** trong Canvas
2. **Add WinScreenController component** vào GameObject quản lý
3. **Gắn winScreen reference** trong Inspector  
4. **Đảm bảo winScreen.SetActive(false)** ban đầu

## Testing
1. **Single Player**: Should work exactly as before
2. **Multiplayer**: 
   - Start 2+ clients in the same room
   - Complete all waves
   - Verify only MasterClient logs "triggering victory"
   - Verify all clients transition to victory state simultaneously
   - Check late joiners receive correct state when they join during victory

## Troubleshooting
- **"Only MasterClient can trigger victory" warning**: Normal for non-MasterClients
- **Victory not triggering**: Check if GameManager has PhotonView component
- **Desync issues**: Verify all clients are using the same wave completion logic
- **Late joiner issues**: Ensure RPCs use `AllBuffered` target
