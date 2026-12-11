using UnityEngine;

/// <summary>
/// Hitbox collider marker distinguishing 1-shot head hits from 2-shot body hits on a Target.
/// </summary>
public class TargetHitbox : MonoBehaviour
{
    public Target ownerTarget;
    public bool isHead;

    public void RegisterHit(Vector3 hitPoint, Vector3 hitNormal)
    {
        if (ownerTarget != null)
        {
            ownerTarget.TakeHit(isHead, hitPoint, hitNormal);
        }
    }
}
