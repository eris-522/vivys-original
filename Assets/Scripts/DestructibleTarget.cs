using UnityEngine;

public class DestructibleTarget : MonoBehaviour
{
    // Feature: Durability metrics
    [Header("Health Settings")]
    public float maxHealth = 30f;
    private float currentHealth;

    // Feature: Battlefield spawn boundary controls
    [Header("Arena Spawn Area")]
    public float minX = -10f;
    public float maxX = 10f;
    public float minZ = -18f;
    public float maxZ = 18f;

    // Feature: Ground alignment and height elevation parameters
    [Header("Ground Detection")]
    public LayerMask groundLayer;
    public float raycastStartHeight = 20f;
    public float heightOffset = 1.0f; // Functionality: Lifts the model upward from floor impact point

    void Start()
    {
        currentHealth = maxHealth;
        RelocateTarget();
    }

    // Functionality: Deducts health and relocates upon destruction
    public void TakeDamage(float amount)
    {
        currentHealth -= amount;

        if (currentHealth <= 0f)
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.RegisterTargetHit();
            }

            RelocateTarget();
        }
    }

    // Functionality: Selects random coordinates and elevates target above ground mesh
    void RelocateTarget()
    {
        currentHealth = maxHealth;

        for (int attempts = 0; attempts < 15; attempts++)
        {
            float randX = Random.Range(minX, maxX);
            float randZ = Random.Range(minZ, maxZ);
            Vector3 rayStart = new Vector3(randX, raycastStartHeight, randZ);

            // Cast ray downwards to detect the floor surface
            if (Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, 50f, groundLayer))
            {
                // Feature: Position target on the floor plus vertical height offset
                transform.position = hit.point + new Vector3(0f, heightOffset, 0f);
                return;
            }
        }
    }
}