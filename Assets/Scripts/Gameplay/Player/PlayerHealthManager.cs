using UnityEngine;
using Photon.Pun;
using System;

// Level 2 refactor: Health only manages HP state & events. Respawn handled externally.

public class PlayerHealthManager : MonoBehaviourPun, IDamageable
{
    [Header("Health Settings")] public int maxHP = 100; // Maximum HP of the player
    [SerializeField] private int currentHP;

    [Header("(Optional) ScriptableObject Event Bridge")] public HealthChangedEvent healthChangedEvent;

    // C# events to decouple systems
    public event Action<int, int> OnHealthChanged; // (current, max)
    public event Action<PlayerHealthManager> OnDied; // passes self

    private bool isDead = false;

    private void Awake()
    {
        currentHP = maxHP;
        RaiseHealthChanged();
    }

    // Method to handle damage taken by the player
    public void TakeDamage(int damage)
    {
        // Only owner should process damage to avoid double application
        if (!photonView.IsMine) return;
        if (isDead) return;
        if (damage <= 0) return;

        currentHP = Mathf.Clamp(currentHP - damage, 0, maxHP);
        RaiseHealthChanged();

        if (currentHP == 0)
        {
            isDead = true;
            OnDied?.Invoke(this);
        }
    }

    // Network-safe damage entry point so other peers (e.g., MasterClient projectiles) can request
    // this player's owner to apply damage.
    [PunRPC]
    public void RPC_TakeDamage(int damage, PhotonMessageInfo info)
    {
        // Only the owning client should mutate its health
        if (!photonView.IsMine) return;
        TakeDamage(damage);
    }

    // Old coroutine-based death handling removed. External manager handles respawn.

    // Method to heal the player, if needed
    public void Heal(int amount)
    {
        if (!photonView.IsMine) return;
        if (amount <= 0) return;
        if (isDead) return; // Can't heal a dead player until respawn
        int newHP = Mathf.Clamp(currentHP + amount, 0, maxHP);
        if (newHP == currentHP) return;
        currentHP = newHP;
        RaiseHealthChanged();
    }

    // Method to get the player's current HP, if needed elsewhere in the game
    public int GetCurrentHP() => currentHP;

    // Called by respawn system once a new instance is spawned
    public void ResetFullHealth()
    {
        currentHP = maxHP;
        isDead = false;
        RaiseHealthChanged();
    }

    private void RaiseHealthChanged()
    {
        OnHealthChanged?.Invoke(currentHP, maxHP);
        if (healthChangedEvent != null)
        {
            healthChangedEvent.Raise(currentHP, maxHP);
        }
    }
}