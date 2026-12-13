using UnityEngine;

/// <summary>
/// Plays randomized pitch and volume desert footstep sounds at timed intervals while
/// the player is grounded and moving horizontally, and stops cleanly when jumping, idle,
/// climbing ladders, or paused.
/// </summary>
public class PlayerFootstepAudio : MonoBehaviour
{
    [Header("Audio Clips & Source")]
    [Tooltip("Collection of boot/sand footstep variations cycled without immediate repeats.")]
    public AudioClip[] footstepClips;

    [Tooltip("Dedicated AudioSource for player footsteps (auto-created if left unassigned).")]
    public AudioSource footstepSource;

    [Header("Movement References")]
    public PlayerController playerController;
    public CharacterController characterController;

    [Header("Step Cadence & Variation")]
    [Tooltip("Seconds between steps while walking at normal speed.")]
    public float walkStepInterval = 0.46f;

    [Tooltip("Seconds between steps while sprinting.")]
    public float sprintStepInterval = 0.33f;

    [Tooltip("Seconds between steps while crouching.")]
    public float crouchStepInterval = 0.62f;

    [Tooltip("Volume scale applied when crouching so footsteps stay quieter.")]
    public float crouchVolumeMultiplier = 0.55f;

    [Tooltip("Minimum horizontal movement speed required before footstep timers advance.")]
    public float minHorizontalSpeed = 0.6f;

    [Tooltip("Randomized base volume range (automatically scaled by GameSettings.SfxVolume).")]
    public Vector2 volumeRange = new Vector2(0.32f, 0.44f);

    [Tooltip("Randomized pitch range to prevent repetitive footstep fatigue.")]
    public Vector2 pitchRange = new Vector2(0.90f, 1.10f);

    private float stepTimer;
    private int lastClipIndex = -1;
    private Vector3 previousPosition;

    /// <summary>
    /// Resolves missing references and ensures a 2D spatial AudioSource is ready for playback.
    /// </summary>
    void Awake()
    {
        if (playerController == null)
            playerController = GetComponent<PlayerController>();

        if (characterController == null)
            characterController = GetComponent<CharacterController>();

        if (footstepSource == null)
        {
            footstepSource = gameObject.AddComponent<AudioSource>();
            footstepSource.playOnAwake = false;
            footstepSource.spatialBlend = 0f;
        }

        previousPosition = transform.position;
        ResetStepTimer();
    }

    /// <summary>
    /// Advances the footstep cadence timer only when grounded horizontal locomotion is active;
    /// immediately resets the timer on jump, idle, ladder climb, or pause states.
    /// </summary>
    void Update()
    {
        Vector3 currentPos = transform.position;
        Vector3 delta = currentPos - previousPosition;
        delta.y = 0f;
        float horizontalSpeed = Time.deltaTime > 0.0001f ? (delta.magnitude / Time.deltaTime) : 0f;
        previousPosition = currentPos;

        if (!ShouldPlayFootsteps(horizontalSpeed))
        {
            ResetStepTimer();
            return;
        }

        stepTimer -= Time.deltaTime;
        if (stepTimer <= 0f)
        {
            PlayRandomFootstep();
            bool sprinting = playerController != null && playerController.IsSprinting;
            bool crouching = playerController != null && playerController.IsCrouching;
            stepTimer = crouching ? crouchStepInterval : (sprinting ? sprintStepInterval : walkStepInterval);
        }
    }

    /// <summary>
    /// Validates that gameplay is unpaused, the player is grounded (not airborne or climbing),
    /// and horizontal movement exceeds the configured speed threshold.
    /// </summary>
    private bool ShouldPlayFootsteps(float horizontalSpeed)
    {
        if (Time.timeScale <= 0f) return false;
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying) return false;
        if (footstepClips == null || footstepClips.Length == 0 || footstepSource == null) return false;

        bool grounded = playerController != null
            ? playerController.IsGrounded
            : (characterController != null && characterController.isGrounded);

        if (!grounded) return false;
        if (playerController != null && playerController.IsOnLadder) return false;
        if (playerController != null && playerController.IsSliding) return false;
        if (playerController != null && !playerController.IsMoving) return false;

        return horizontalSpeed >= minHorizontalSpeed;
    }

    /// <summary>
    /// Selects a footstep clip without repeating the previous index and plays it with randomized pitch/volume.
    /// </summary>
    private void PlayRandomFootstep()
    {
        if (footstepClips == null || footstepClips.Length == 0 || footstepSource == null) return;

        int chosenIndex = 0;
        if (footstepClips.Length > 1)
        {
            chosenIndex = Random.Range(0, footstepClips.Length);
            if (chosenIndex == lastClipIndex)
                chosenIndex = (chosenIndex + 1) % footstepClips.Length;
        }

        lastClipIndex = chosenIndex;
        AudioClip clip = footstepClips[chosenIndex];
        if (clip == null) return;

        float crouchMult = (playerController != null && playerController.IsCrouching) ? crouchVolumeMultiplier : 1f;
        float baseVolume = Random.Range(volumeRange.x, volumeRange.y) * crouchMult * GameSettings.SfxVolume;
        footstepSource.pitch = Random.Range(pitchRange.x, pitchRange.y);
        footstepSource.PlayOneShot(clip, baseVolume);
    }

    /// <summary>
    /// Primes the step timer with a short initial delay so the first footstep triggers promptly upon moving.
    /// </summary>
    public void ResetStepTimer()
    {
        stepTimer = 0.08f;
    }
}
