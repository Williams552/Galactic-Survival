using UnityEngine;

public class HomingProjectile : BaseProjectile
{
    [SerializeField] private float rotateSpeed = 360f; // deg/sec

    protected override void TickMove()
    {
        Vector3 dir;
        if (target != null)
        {
            dir = (target.position - transform.position).normalized;
            // Smooth rotate towards target
            float angleCurrent = Mathf.Atan2(moveDir.y, moveDir.x) * Mathf.Rad2Deg;
            float angleTarget = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            float angle = Mathf.MoveTowardsAngle(angleCurrent, angleTarget, rotateSpeed * Time.deltaTime);
            float rad = angle * Mathf.Deg2Rad;
            moveDir = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
        }
        MoveBy(moveDir * (speed * FrameDelta));
    }
}
