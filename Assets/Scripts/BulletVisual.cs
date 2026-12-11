using UnityEngine;

/// <summary>
/// High-speed visual-only horizontal bullet tracer spawned from the rifle muzzle toward the raycast hit point.
/// </summary>
public class BulletVisual : MonoBehaviour
{
    public float speed = 115f;
    public float maxLifetime = 0.3f;

    private Vector3 destination;
    private float distanceRemaining;
    private bool initialized;

    public void Initialize(Vector3 startPos, Vector3 targetPos)
    {
        transform.position = startPos;
        Vector3 delta = targetPos - startPos;
        distanceRemaining = delta.magnitude;

        if (distanceRemaining > 0.001f)
            transform.rotation = Quaternion.LookRotation(delta / distanceRemaining);

        destination = targetPos;
        initialized = true;
        Destroy(gameObject, maxLifetime);
    }

    void Update()
    {
        if (!initialized) return;

        float step = speed * Time.deltaTime;
        if (step >= distanceRemaining)
        {
            transform.position = destination;
            Destroy(gameObject);
            return;
        }

        transform.position += transform.forward * step;
        distanceRemaining -= step;
    }
}
