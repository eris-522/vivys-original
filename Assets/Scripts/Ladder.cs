using UnityEngine;

/// <summary>
/// Trigger zone attached to ladders (Stairs_01) allowing the player to climb up to rooftops and walkways.
/// </summary>
public class Ladder : MonoBehaviour
{
    void OnTriggerEnter(Collider other)
    {
        PlayerController player = other.GetComponentInParent<PlayerController>();
        if (player != null)
        {
            player.SetOnLadder(true, transform);
        }
    }

    void OnTriggerExit(Collider other)
    {
        PlayerController player = other.GetComponentInParent<PlayerController>();
        if (player != null)
        {
            player.SetOnLadder(false, transform);
        }
    }
}
