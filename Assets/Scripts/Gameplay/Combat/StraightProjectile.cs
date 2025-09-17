using UnityEngine;

public class StraightProjectile : BaseProjectile
{
    protected override void TickMove()
    {
        MoveBy(moveDir * (speed * FrameDelta));
    }
}
