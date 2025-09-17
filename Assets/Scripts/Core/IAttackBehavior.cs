using UnityEngine;

// Interface to abstract attack behaviour for turrets/enemies
public interface IAttackBehavior
{
    // Attempt to attack a target (could be GameObject, Transform, IDamageable etc.)
    void Attack(GameObject target);

    // Whether attacker is ready to attack
    bool CanAttack { get; }
}
