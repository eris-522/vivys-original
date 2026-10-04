using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

public class Gun : MonoBehaviour
{
    [Header("Firing Settings")]
    public float bulletSpeed = 70f;
    public float fireRate = 0.15f;
    public float maxRange = 500f;

    // Feature: Ammo and reloading parameters
    [Header("Ammo System")]
    public int maxAmmo = 30;
    private int currentAmmo;
    public float reloadTime = 1.5f;
    private bool isReloading = false;
    private float reloadTimer = 0f;

    [Header("References")]
    public GameObject bulletPrefab;
    public Transform firePoint;
    public Camera fpsCamera;
    public TextMeshProUGUI ammoText;

    private float nextTimeToFire = 0f;

    void Start()
    {
        currentAmmo = maxAmmo;
        UpdateAmmoUI();
    }

    void Update()
    {
        // Handle ongoing reload timer
        if (isReloading)
        {
            reloadTimer -= Time.deltaTime;
            if (reloadTimer <= 0f)
            {
                currentAmmo = maxAmmo;
                isReloading = false;
                UpdateAmmoUI();
            }
            return;
        }

        if (Keyboard.current == null || Mouse.current == null) return;

        // Manual reload trigger via 'R' key
        if (Keyboard.current.rKey.wasPressedThisFrame && currentAmmo < maxAmmo)
        {
            StartReload();
            return;
        }

        // Fire detection
        if (Mouse.current.leftButton.isPressed && Time.time >= nextTimeToFire)
        {
            if (currentAmmo > 0)
            {
                nextTimeToFire = Time.time + fireRate;
                ShootBullet();
            }
            else
            {
                // Auto-trigger reload if player clicks with empty clip
                StartReload();
            }
        }
    }

    // Functionality: Initiates non-animated reload cooldown
    void StartReload()
    {
        if (isReloading || currentAmmo == maxAmmo) return;

        isReloading = true;
        reloadTimer = reloadTime;

        if (ammoText != null)
            ammoText.text = "Reloading...";
    }

    // Functionality: Spawns bullet and expends ammo
    void ShootBullet()
    {
        if (bulletPrefab == null || firePoint == null || fpsCamera == null) return;

        currentAmmo--;
        UpdateAmmoUI();

        Ray ray = fpsCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
        RaycastHit hit;
        Vector3 targetPoint = Physics.Raycast(ray, out hit, maxRange) ? hit.point : ray.GetPoint(maxRange);

        Vector3 shootDirection = (targetPoint - firePoint.position).normalized;
        GameObject bullet = Instantiate(bulletPrefab, firePoint.position, Quaternion.LookRotation(shootDirection));

        Rigidbody rb = bullet.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = shootDirection * bulletSpeed;
        }
    }

    // Functionality: Updates on-screen bullet counter
    void UpdateAmmoUI()
    {
        if (ammoText != null)
            ammoText.text = $"{currentAmmo} / {maxAmmo}";
    }
}