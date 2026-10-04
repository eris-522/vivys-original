using UnityEngine;

public class MinimapFollow : MonoBehaviour
{
    // Feature: Minimap camera tracking
    public Transform playerTransform;
    public float cameraHeight = 25f;

    void LateUpdate()
    {
        if (playerTransform == null) return;

        // Follow player horizontal position while maintaining constant height
        Vector3 newPosition = playerTransform.position;
        newPosition.y = cameraHeight;
        transform.position = newPosition;

        // Keeps top of minimap aligned with player forward facing direction
        transform.rotation = Quaternion.Euler(90f, playerTransform.eulerAngles.y, 0f);
    }
}