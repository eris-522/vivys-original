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

    [Header("Crouch & Slide Settings")]
    public float crouchSpeed = 3.6f;
    public float standingHeight = 1.8f;
    public float crouchHeight = 1.10f;
    public float slideHeight = 1.02f;
    public float standingCameraY = 1.62f;
    public float crouchCameraY = 1.02f;
    public float slideCameraY = 0.90f;
    public float crouchTransitionSpeed = 12f;
    public float slideStartSpeed = 11.8f;
    public float slideEndSpeed = 4.2f;
    public float slideDuration = 0.68f;
    public float slideCooldown = 0.45f;
    public float slideCameraRoll = -5.5f;
    public float baseFov = 62f;
    public float slideFov = 69f;

    [Header("Fall Damage Settings")]
    public float safeFallDistance = 2.6f;
    public float fallDamagePerMeter = 22f;
    public float minFallDamage = 10f;

    [Header("References")]
    public PlayerHealth playerHealth;
    public Animator characterAnimator;
    public Transform cameraTransform;
    public Camera fpsCamera;
    public MouseLook mouseLook;
    public WeaponController weaponController;
    public LayerMask ceilingCheckMask = ~0;

    private CharacterController controller;
    private Vector3 velocity;
    private bool isGrounded;
    private bool wasGrounded = true;
    private float fallPeakY;

    private bool isOnLadder;
    private Transform activeLadder;
    private float ladderDismountCooldown;

    private bool crouchToggled;
    private bool wasSprinting;
    private float slideTimer;
    private float slideCooldownTimer;
    private Vector3 slideDirection;
    private float slideJumpMomentumTimer;

    public bool IsMoving { get; private set; }
    public bool IsGrounded => isGrounded;
    public bool IsSprinting { get; private set; }
    public bool IsOnLadder => isOnLadder;
    public bool IsCrouching { get; private set; }
    public bool IsSliding { get; private set; }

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
            if (IsSliding) EndSlide(false);
            mouseLook?.SetCameraRoll(0f);
            UIManager.Instance?.SetMovingSpread(false);
            UIManager.Instance?.SetCrouchingSpread(false);
            UIManager.Instance?.SetStance(false, false);
            if (characterAnimator != null) characterAnimator.SetBool("IsMoving", false);
            return;
        }

        if (Keyboard.current == null) return;

        if (ladderDismountCooldown > 0f)
            ladderDismountCooldown -= Time.deltaTime;
        if (slideCooldownTimer > 0f)
            slideCooldownTimer -= Time.deltaTime;
        if (slideJumpMomentumTimer > 0f)
            slideJumpMomentumTimer -= Time.deltaTime;

        HandleMovement();
        UpdateCrouchAndSlideVisuals();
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

        bool crouchPressedThisFrame = Keyboard.current.cKey.wasPressedThisFrame || Keyboard.current.leftCtrlKey.wasPressedThisFrame;
        if (Keyboard.current.cKey.wasPressedThisFrame && !IsSliding)
        {
            if (!(wasSprinting && isGrounded && moveInput.sqrMagnitude > 0.05f && slideCooldownTimer <= 0f))
                crouchToggled = !crouchToggled;
        }

        // Start a Slide when crouching from a grounded sprint
        if (!IsSliding && isGrounded && crouchPressedThisFrame && wasSprinting && moveInput.sqrMagnitude > 0.05f && slideCooldownTimer <= 0f)
        {
            StartSlide(moveInput.normalized);
        }

        float weaponMult = weaponController != null ? weaponController.GetMoveSpeedMultiplier() : 1f;
        Vector3 horizontalVelocity;

        if (IsSliding)
        {
            slideTimer -= Time.deltaTime;
            float progress = 1f - Mathf.Clamp01(slideTimer / Mathf.Max(0.05f, slideDuration));
            float curSlideSpeed = Mathf.Lerp(slideStartSpeed, slideEndSpeed, progress) * weaponMult;

            // Allow up to 25% directional steering during slide
            Vector3 steeredDir = (slideDirection + moveInput * 0.25f);
            steeredDir.y = 0f;
            if (steeredDir.sqrMagnitude > 0.001f) steeredDir.Normalize();
            else steeredDir = slideDirection;

            horizontalVelocity = steeredDir * curSlideSpeed;
            IsCrouching = true;
            IsSprinting = false;
            IsMoving = true;

            if (Keyboard.current.spaceKey.wasPressedThisFrame && isGrounded)
            {
                // Slide-jump cancel preserves brief forward burst
                EndSlide(false);
                crouchToggled = false;
                slideJumpMomentumTimer = 0.28f;
                velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
                horizontalVelocity = steeredDir * (sprintSpeed * 1.15f * weaponMult);
            }
            else if (slideTimer <= 0f || !isGrounded)
            {
                bool keepCrouch = Keyboard.current.leftCtrlKey.isPressed || crouchToggled || !CanStandUp();
                EndSlide(keepCrouch);
            }
        }
        else
        {
            bool sprintKeyHeld = Keyboard.current.leftShiftKey.isPressed && inputZ > 0f && moveInput.sqrMagnitude > 0.01f;
            if (sprintKeyHeld && crouchToggled && CanStandUp())
                crouchToggled = false;

            bool wantCrouch = Keyboard.current.leftCtrlKey.isPressed || crouchToggled;
            if (!wantCrouch && IsCrouching && !CanStandUp())
                wantCrouch = true;

            IsCrouching = wantCrouch;
            bool isSprinting = sprintKeyHeld && !IsCrouching;
            float activeSpeed = IsCrouching
                ? crouchSpeed
                : (slideJumpMomentumTimer > 0f ? sprintSpeed * 1.12f : (isSprinting ? sprintSpeed : moveSpeed));
            activeSpeed *= weaponMult;

            horizontalVelocity = moveInput * activeSpeed;

            IsMoving = isGrounded && moveInput.sqrMagnitude > 0.01f;
            IsSprinting = IsMoving && isSprinting;

            if (Keyboard.current.spaceKey.wasPressedThisFrame && isGrounded)
            {
                if (IsCrouching && CanStandUp())
                {
                    crouchToggled = false;
                    IsCrouching = false;
                }
                velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }
        }

        wasSprinting = IsSprinting || (isGrounded && Keyboard.current.leftShiftKey.isPressed && inputZ > 0f);

        UIManager.Instance?.SetMovingSpread(IsMoving);
        UIManager.Instance?.SetCrouchingSpread(IsCrouching && !IsSliding);
        UIManager.Instance?.SetStance(IsCrouching, IsSliding);
        if (characterAnimator != null) characterAnimator.SetBool("IsMoving", IsMoving);

        velocity.y += gravity * Time.deltaTime;

        // Combine horizontal and vertical motion into a single Move() call for reliable grounding
        Vector3 combinedMove = horizontalVelocity + Vector3.up * velocity.y;
        controller.Move(combinedMove * Time.deltaTime);
    }

    private void StartSlide(Vector3 dir)
    {
        IsSliding = true;
        IsCrouching = true;
        crouchToggled = false;
        slideTimer = slideDuration;
        slideDirection = dir;
        slideDirection.y = 0f;
        if (slideDirection.sqrMagnitude > 0.001f) slideDirection.Normalize();
        else slideDirection = transform.forward;

        mouseLook?.SetCameraRoll(slideCameraRoll);
        AudioManager.Instance?.PlaySlide();
    }

    private void EndSlide(bool stayCrouched)
    {
        if (!IsSliding) return;
        IsSliding = false;
        IsCrouching = stayCrouched || !CanStandUp();
        slideCooldownTimer = slideCooldown;
        mouseLook?.SetCameraRoll(0f);
    }

    private bool CanStandUp()
    {
        if (controller == null) return true;
        float radius = controller.radius * 0.85f;
        Vector3 currentTop = transform.position + Vector3.up * (controller.height - radius + 0.05f);
        float extraNeeded = standingHeight - controller.height;
        if (extraNeeded <= 0.02f) return true;
        return !Physics.SphereCast(currentTop, radius, Vector3.up, out _, extraNeeded, ceilingCheckMask, QueryTriggerInteraction.Ignore);
    }

    private void UpdateCrouchAndSlideVisuals()
    {
        float targetHeight = IsSliding ? slideHeight : (IsCrouching ? crouchHeight : standingHeight);
        if (controller != null && Mathf.Abs(controller.height - targetHeight) > 0.001f)
        {
            controller.height = Mathf.Lerp(controller.height, targetHeight, crouchTransitionSpeed * Time.deltaTime);
            controller.center = new Vector3(0f, controller.height * 0.5f, 0f);
        }

        if (cameraTransform != null)
        {
            float targetCamY = IsSliding ? slideCameraY : (IsCrouching ? crouchCameraY : standingCameraY);
            Vector3 lp = cameraTransform.localPosition;
            lp.y = Mathf.Lerp(lp.y, targetCamY, crouchTransitionSpeed * Time.deltaTime);
            cameraTransform.localPosition = lp;
        }

        if (fpsCamera != null)
        {
            float targetFov = IsSliding ? slideFov : baseFov;
            fpsCamera.fieldOfView = Mathf.Lerp(fpsCamera.fieldOfView, targetFov, 10f * Time.deltaTime);
        }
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
            EndSlide(false);
            crouchToggled = false;
            IsCrouching = false;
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
        crouchToggled = false;
        wasSprinting = false;
        IsCrouching = false;
        IsSliding = false;
        slideTimer = 0f;
        slideCooldownTimer = 0f;
        slideJumpMomentumTimer = 0f;
        wasGrounded = true;
        fallPeakY = position.y;
        IsMoving = false;
        IsSprinting = false;

        if (controller != null)
        {
            controller.height = standingHeight;
            controller.center = new Vector3(0f, standingHeight * 0.5f, 0f);
        }

        if (cameraTransform != null)
        {
            Vector3 lp = cameraTransform.localPosition;
            lp.y = standingCameraY;
            cameraTransform.localPosition = lp;
        }

        if (fpsCamera != null)
            fpsCamera.fieldOfView = baseFov;

        mouseLook?.SetCameraRoll(0f);
        UIManager.Instance?.SetCrouchingSpread(false);
        UIManager.Instance?.SetStance(false, false);

        if (characterAnimator != null)
        {
            characterAnimator.SetBool("IsMoving", false);
            characterAnimator.Play("Idle", 0, 0f);
        }
    }
}
