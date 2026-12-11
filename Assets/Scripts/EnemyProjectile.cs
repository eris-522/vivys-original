using UnityEngine;

/// <summary>
/// Horizontal energy projectile fired by active enemy targets toward the player.
/// </summary>
public class EnemyProjectile : MonoBehaviour
{
    public float speed = 17f;
    public float damage = 12f;
    public float lifeTime = 4f;

    void Start()
    {
        Destroy(gameObject, lifeTime);
    }

    void Update()
    {
        transform.position += transform.forward * (speed * Time.deltaTime);
    }

    void OnTriggerEnter(Collider other)
    {
        // Ignore other enemies, pickups, ladders, projectiles, and minimap markers
        if (other.GetComponentInParent<Target>() != null) return;
        if (other.GetComponent<EnemyProjectile>() != null) return;
        if (other.GetComponent<AmmoPickup>() != null) return;
        if (other.GetComponent<Ladder>() != null) return;
        if (other.gameObject.layer == 8) return;

        PlayerHealth player = other.GetComponentInParent<PlayerHealth>();
        if (player != null)
        {
            player.TakeDamage(damage, false);
            Destroy(gameObject);
            return;
        }

        if (!other.isTrigger)
        {
            Destroy(gameObject);
        }
    }
}
