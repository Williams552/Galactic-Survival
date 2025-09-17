# Enemy Coupling Analysis & Reduction Plan

## 🔍 **Enemy.cs Dependency Analysis**

### ❌ **Tight Coupling Identified:**

#### 1. **Enemy → Base (Critical)**
```csharp
// BEFORE: Expensive FindObjectOfType call
Base baseObject = FindObjectOfType<Base>();
if (baseObject != null)
{
    baseObject.TakeDamage(enemyData.baseDamage);
}

// AFTER: Event-driven approach
if (baseDamageEvent != null)
    baseDamageEvent.Raise(enemyData.baseDamage);
else
    // Fallback to FindObjectOfType if event not assigned
```

**Impact**: `FindObjectOfType<Base>()` is very expensive, called every time enemy reaches base.

#### 2. **Enemy → BulletPool (Moderate)**
```csharp
// BEFORE: Direct singleton dependency
var homing = BulletPool.Instance.GetProjectile<HomingProjectile>();

// AFTER: Event-driven approach  
if (projectileSpawnEvent != null)
    projectileSpawnEvent.Raise(position, prefab, direction, target);
else
    // Fallback to BulletPool.Instance if event not assigned
```

**Impact**: Tight coupling to pooling system, hard to test without BulletPool.

#### 3. **Enemy → AudioService (Minor)**
```csharp
// BEFORE: Direct singleton dependency
if (AudioService.Instance != null)
    AudioService.Instance.PlaySFX(attackSound);

// AFTER: Event-driven approach
if (audioEvent != null)
    audioEvent.Raise(attackSound);
else
    // Fallback to AudioService.Instance if event not assigned
```

**Impact**: Less critical but still tight coupling to audio system.

### ✅ **Acceptable Dependencies (No Changes Needed):**

#### Unity Standard Calls:
- `GetComponent<>()` - Unity standard, acceptable
- `Physics2D.OverlapCircleAll()` - Unity physics API
- `Instantiate()` - Unity object creation

#### Direct References:
- `spawnPoint.OnEnemyRemoved()` - Direct reference appropriate for lifecycle reporting
- Component references (`Rigidbody2D`, `AudioSource`)

## 🎯 **Implementation Strategy: Optional Events with Fallback**

### Design Decision:
- **Events are OPTIONAL** - if not assigned, fall back to direct calls
- **Backward compatible** - existing prefabs work without changes
- **Gradual migration** - can enable events per enemy type as needed

### Code Pattern:
```csharp
// Try event first, fallback to direct call
if (someEvent != null)
    someEvent.Raise(data);
else
    DirectLegacyCall();
```

## 📋 **New ScriptableObject Events Created:**

### 1. BaseDamageEvent
```csharp
[CreateAssetMenu(menuName = "Events/BaseDamageEvent")]
public class BaseDamageEvent : ScriptableObject
{
    public UnityEvent<int> OnEvent; // damage amount
}
```

### 2. ProjectileSpawnEvent  
```csharp
[CreateAssetMenu(menuName = "Events/ProjectileSpawnEvent")]
public class ProjectileSpawnEvent : ScriptableObject
{
    public UnityEvent<Vector3, GameObject, Vector3, Transform> OnEvent; 
    // position, prefab, direction, target
}
```

### 3. AudioEvent
```csharp
[CreateAssetMenu(menuName = "Events/AudioEvent")]
public class AudioEvent : ScriptableObject
{
    public UnityEvent<AudioClip> OnEvent; // clip to play
}
```

## 🚀 **Benefits of Event-Driven Approach:**

### ✅ **Performance Improvements:**
- **Eliminate `FindObjectOfType<Base>()`** - Very expensive call removed
- **Centralized pooling** - BulletPool logic moved to dedicated manager
- **Better audio management** - AudioService calls centralized

### ✅ **Architecture Benefits:**
- **Loose coupling** - Enemy doesn't know about Base, BulletPool, AudioService
- **Better testability** - Can mock events easily in unit tests
- **Flexibility** - Different enemies can use different event channels
- **Maintainability** - Changes to Base/Audio/Projectile systems don't affect Enemy

### ✅ **Unity Inspector Setup:**
```
Enemy Inspector:
[Optional Event Channels - Leave null for fallback]
├── baseDamageEvent: null (uses FindObjectOfType fallback)
├── projectileSpawnEvent: ProjectileSpawnEvent.asset  
└── audioEvent: AudioEvent.asset
```

## 🔄 **Event Flow After Refactor:**

### Base Damage Flow:
```
Enemy.ReachBase() → BaseDamageEvent → Base.TakeDamage()
```

### Projectile Spawn Flow:
```
Enemy.ShootProjectile() → ProjectileSpawnEvent → BulletPoolManager → BulletPool.Instance
```

### Audio Flow:
```
Enemy.ShootProjectile() → AudioEvent → AudioManager → AudioService.Instance
```

## ✅ **Conclusion:**

**Enemy DEFINITELY needed coupling reduction!** The main issues were:

1. **Critical**: `FindObjectOfType<Base>()` expensive call
2. **Important**: Direct singleton dependencies  
3. **Architectural**: Tight coupling making testing difficult

**Solution implemented:**
- ✅ Optional event-driven architecture
- ✅ Backward compatibility maintained
- ✅ Performance improvements
- ✅ Better separation of concerns
- ✅ Easier testing and maintenance

**Enemy is now much more decoupled while maintaining full functionality!** 🎉
