using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Handles first-person WASD movement, jumping, ladder climbing, and height-based fall damage.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement Settings")]
    public float moveSpeed = 6.5f;
    public float sprintSpeed = 8.5f;
    public float gravity = -19.62f;
    public float jumpHeight = 1.5f;
    public float climbSpeed = 4.6f;

    [Header("Fall Damage Settings")]
    public float safeFallDistance = 2.6f;
    public float fallDamagePerMeter = 22f;
    public float minFallDamage = 10f;

    [Header("References")]
    public PlayerHealth playerHealth;
    public Animator characterAnimator;

    private CharacterController controller;
    private Vector3 velocity;
    private bool isGrounded;
    private bool wasGrounded = true;
    private float fallPeakY;

    private bool isOnLadder;
    private Transform activeLadder;
    private float ladderDismountCooldown;

    public bool IsMoving { get; private set; }
    public bool IsGrounded => isGrounded;
    public bool IsSprinting { get; private set; }
    public bool IsOnLadder => isOnLadder;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        if (playerHealth == null)
            playerHealth = GetComponent<PlayerHealth>();
    }

    void Start()
    {
        fallPeakY = transform.position.y;
    }

    void Update()
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying)
        {
            IsMoving = false;
            IsSprinting = false;
            UIManager.Instance?.SetMovingSpread(false);
            if (characterAnimator != null) characterAnimator.SetBool("IsMoving", false);
            return;
        }

        if (Keyboard.current == null) return;

        if (ladderDismountCooldown > 0f)
            ladderDismountCooldown -= Time.deltaTime;

        HandleMovement();
    }

    private void HandleMovement()
    {
        isGrounded = controller.isGrounded;

        float inputX = 0f;
        float inputZ = 0f;
        if (Keyboard.current.aKey.isPressed) inputX -= 1f;
        if (Keyboard.current.dKey.isPressed) inputX += 1f;
        if (Keyboard.current.wKey.isPressed) inputZ += 1f;
        if (Keyboard.current.sKey.isPressed) inputZ -= 1f;

        if (isOnLadder && ladderDismountCooldown <= 0f)
        {
            HandleLadderMovement(inputX, inputZ);
            return;
        }

        // Fall damage tracking while airborne
        if (!isGrounded)
        {
            if (wasGrounded)
            {
                fallPeakY = transform.position.y;
            }
            else if (transform.position.y > fallPeakY)
            {
                fallPeakY = transform.position.y;
            }
        }
        else
        {
            if (!wasGrounded)
            {
                float fallDistance = fallPeakY - transform.position.y;
                if (fallDistance > safeFallDistance && playerHealth != null)
                {
                    float damage = Mathf.Max(minFallDamage, (fallDistance - safeFallDistance) * fallDamagePerMeter);
                    playerHealth.TakeDamage(damage, true);
                }
            }

            fallPeakY = transform.position.y;
            if (velocity.y < 0f)
                velocity.y = -2f;
        }

        wasGrounded = isGrounded;

        Vector3 moveInput = (transform.right * inputX + transform.forward * inputZ);
        if (moveInput.sqrMagnitude > 1f)
            moveInput.Normalize();

        bool isSprinting = Keyboard.current.leftShiftKey.isPressed && inputZ > 0f;
        float activeSpeed = isSprinting ? sprintSpeed : moveSpeed;
        Vector3 horizontalVelocity = moveInput * activeSpeed;

        IsMoving = isGrounded && moveInput.sqrMagnitude > 0.01f;
        IsSprinting = IsMoving && isSprinting;
        UIManager.Instance?.SetMovingSpread(IsMoving);
        if (characterAnimator != null) characterAnimator.SetBool("IsMoving", IsMoving);

        if (Keyboard.current.spaceKey.wasPressedThisFrame && isGrounded)
        {
            velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        velocity.y += gravity * Time.deltaTime;

        // Combine horizontal and vertical motion into a single Move() call for reliable grounding
        Vector3 combinedMove = horizontalVelocity + Vector3.up * velocity.y;
        controller.Move(combinedMove * Time.deltaTime);
    }

    private void HandleLadderMovement(float inputX, float inputZ)
    {
        wasGrounded = true;
        fallPeakY = transform.position.y;
        velocity = Vector3.zero;
        IsMoving = Mathf.Abs(inputZ) > 0.01f;
        IsSprinting = false;
        UIManager.Instance?.SetMovingSpread(false);
        if (characterAnimator != null) characterAnimator.SetBool("IsMoving", IsMoving);

        if (Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            isOnLadder = false;
            activeLadder = null;
            ladderDismountCooldown = 0.35f;
            velocity.y = Mathf.Sqrt(jumpHeight * -1.4f * gravity);
            controller.Move((-transform.forward * 2.2f + Vector3.up * velocity.y) * Time.deltaTime);
            return;
        }

        Vector3 climbMove = Vector3.up * (inputZ * climbSpeed)
                          + transform.right * (inputX * moveSpeed * 0.45f)
                          + transform.forward * (inputZ > 0f ? 1.15f : 0f);

        controller.Move(climbMove * Time.deltaTime);
    }

    public void SetOnLadder(bool entering, Transform ladderTransform)
    {
        if (entering)
        {
            if (ladderDismountCooldown > 0f) return;
            isOnLadder = true;
            activeLadder = ladderTransform;
            velocity = Vector3.zero;
            fallPeakY = transform.position.y;
        }
        else if (activeLadder == ladderTransform || ladderTransform == null)
        {
            isOnLadder = false;
            activeLadder = null;
            fallPeakY = transform.position.y;
        }
    }

    /// <summary>
    /// Teleports the player cleanly back to spawn and clears movement/fall state.
    /// </summary>
    public void ResetToSpawn(Vector3 position, Quaternion rotation)
    {
        if (controller != null) controller.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        if (controller != null) controller.enabled = true;

        velocity = Vector3.zero;
        isOnLadder = false;
        activeLadder = null;
        ladderDismountCooldown = 0f;
        wasGrounded = true;
        fallPeakY = position.y;
        IsMoving = false;
        IsSprinting = false;
        if (characterAnimator != null)
        {
            characterAnimator.SetBool("IsMoving", false);
            characterAnimator.Play("Idle", 0, 0f);
        }
    }
}
