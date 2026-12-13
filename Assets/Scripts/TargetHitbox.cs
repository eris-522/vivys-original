using UnityEngine;

/// <summary>
/// Hitbox collider marker distinguishing headshots, bodyshots, and active shield impacts on a Target.
/// </summary>
public class TargetHitbox : MonoBehaviour
{
    public Target ownerTarget;
    public bool isHead;
    public bool isShield;

    public void RegisterHit(Vector3 hitPoint, Vector3 hitNormal, float damageOverride = -1f, bool breakShieldInstant = false)
    {
        if (ownerTarget != null)
        {
            ownerTarget.TakeHit(isHead && !isShield, hitPoint, hitNormal, damageOverride, breakShieldInstant);
        }
    }
}
