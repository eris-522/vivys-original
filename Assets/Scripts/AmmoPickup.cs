using UnityEngine;

/// <summary>
/// Collectible map ammo crate that replenishes the player's reserve ammo pool and respawns after a cooldown.
/// </summary>
public class AmmoPickup : MonoBehaviour
{
    [Header("Pickup Settings")]
    public int ammoAmount = 19;
    public float respawnTime = 12f;
    public float bobAmplitude = 0.08f;
    public float bobSpeed = 2.4f;
    public float rotateSpeed = 65f;

    [Header("References")]
    public Transform visualRoot;
    public GameObject minimapBlip;
    public Collider triggerCollider;

    private Vector3 visualStartLocalPos;
    private bool isAvailable = true;
    private float respawnTimer;

    void Awake()
    {
        if (visualRoot != null)
            visualStartLocalPos = visualRoot.localPosition;

        if (triggerCollider == null)
            triggerCollider = GetComponent<Collider>();
    }

    void Update()
    {
        if (!isAvailable)
        {
            respawnTimer -= Time.deltaTime;
            if (respawnTimer <= 0f)
                SetAvailable(true);
            return;
        }

        if (visualRoot != null)
        {
            visualRoot.Rotate(Vector3.up, rotateSpeed * Time.deltaTime, Space.Self);
            float offset = Mathf.Sin(Time.time * bobSpeed) * bobAmplitude;
            visualRoot.localPosition = visualStartLocalPos + new Vector3(0f, offset, 0f);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (!isAvailable) return;
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying) return;

        WeaponController weapon = other.GetComponentInChildren<WeaponController>();
        if (weapon == null)
            weapon = other.GetComponentInParent<WeaponController>();

        if (weapon == null && other.CompareTag("Player"))
            weapon = FindAnyObjectByType<WeaponController>();

        if (weapon != null && weapon.AddReserveAmmo(ammoAmount))
        {
            AudioManager.Instance?.PlayAmmoPickup();
            string msg = weapon.IsWeaponUnlocked(WeaponController.WeaponType.Revolver)
                ? $"+{ammoAmount} RIFLE / +6 REVOLVER"
                : $"+{ammoAmount} RESERVE AMMO";
            UIManager.Instance?.ShowPickupToast(msg);
            respawnTimer = respawnTime;
            SetAvailable(false);
        }
    }

    private void SetAvailable(bool available)
    {
        isAvailable = available;
        if (visualRoot != null) visualRoot.gameObject.SetActive(available);
        if (minimapBlip != null) minimapBlip.SetActive(available);
        if (triggerCollider != null) triggerCollider.enabled = available;
    }

    public void ResetPickup()
    {
        respawnTimer = 0f;
        SetAvailable(true);
    }
}
