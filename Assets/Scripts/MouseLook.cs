using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Controls first-person camera rotation (yaw & clamped pitch) plus spring-damped weapon recoil.
/// </summary>
public class MouseLook : MonoBehaviour
{
    [Header("Look Settings")]
    public float mouseSensitivity = 0.16f;
    public Transform playerBody;
    public Transform cameraTransform;
    public float minPitch = -85f;
    public float maxPitch = 85f;

    [Header("Camera Recoil & Slide Roll")]
    public float recoilReturnSpeed = 10f;
    public float recoilSnappiness = 18f;
    public float rollLerpSpeed = 10f;

    private float xRotation;
    private Vector2 currentRecoil;
    private Vector2 targetRecoil;
    private float targetRoll;
    private float currentRoll;

    void OnEnable()
    {
        GameSettings.OnSettingsChanged += ApplySensitivity;
    }

    void OnDisable()
    {
        GameSettings.OnSettingsChanged -= ApplySensitivity;
    }

    void Start()
    {
        if (playerBody == null)
            playerBody = transform;

        ApplySensitivity();
    }

    private void ApplySensitivity()
    {
        mouseSensitivity = GameSettings.MouseSensitivity;
    }

    void Update()
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying) return;
        if (Cursor.lockState != CursorLockMode.Locked) return;
        if (Mouse.current == null || cameraTransform == null || playerBody == null) return;

        Vector2 mouseDelta = Mouse.current.delta.ReadValue() * mouseSensitivity;

        // Smoothly recover camera recoil and stance roll
        targetRecoil = Vector2.Lerp(targetRecoil, Vector2.zero, recoilReturnSpeed * Time.deltaTime);
        currentRecoil = Vector2.Lerp(currentRecoil, targetRecoil, recoilSnappiness * Time.deltaTime);
        currentRoll = Mathf.Lerp(currentRoll, targetRoll, rollLerpSpeed * Time.deltaTime);

        xRotation -= mouseDelta.y;
        xRotation = Mathf.Clamp(xRotation, minPitch, maxPitch);

        float pitched = Mathf.Clamp(xRotation - currentRecoil.x, minPitch, maxPitch);
        cameraTransform.localRotation = Quaternion.Euler(pitched, currentRecoil.y, currentRoll);
        playerBody.Rotate(Vector3.up * mouseDelta.x);
    }

    /// <summary>
    /// Sets target Z-axis camera roll (used for slide tilt feedback).
    /// </summary>
    public void SetCameraRoll(float rollDegrees)
    {
        targetRoll = rollDegrees;
    }

    /// <summary>
    /// Adds upward pitch kick and slight horizontal yaw kick from firing.
    /// </summary>
    public void AddRecoil(float pitchKick, float yawKick)
    {
        targetRecoil += new Vector2(pitchKick, yawKick);
        targetRecoil.x = Mathf.Clamp(targetRecoil.x, 0f, 14f);
        targetRecoil.y = Mathf.Clamp(targetRecoil.y, -4f, 4f);
    }

    /// <summary>
    /// Resets look orientation and recoil state at the start of a round.
    /// </summary>
    public void ResetLook(float yawDegrees, float pitchDegrees = 0f)
    {
        xRotation = Mathf.Clamp(pitchDegrees, minPitch, maxPitch);
        targetRecoil = Vector2.zero;
        currentRecoil = Vector2.zero;
        targetRoll = 0f;
        currentRoll = 0f;

        if (playerBody != null)
            playerBody.rotation = Quaternion.Euler(0f, yawDegrees, 0f);

        if (cameraTransform != null)
            cameraTransform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
    }
}
