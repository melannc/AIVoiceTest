using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The camera (or an empty pivot holding the camera) that tilts up/down. Should be a child of this object.")]
    [SerializeField] private Transform cameraPivot;

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 4f;
    [SerializeField] private float sprintSpeed = 7f;
    [SerializeField] private float jumpHeight = 1.2f;
    [SerializeField] private float gravity = -20f;

    [Header("Look")]
    [SerializeField] private float mouseSensitivity = 0.1f;
    [Tooltip("How many degrees per second the right stick turns at full deflection.")]
    [SerializeField] private float gamepadLookSensitivity = 180f;
    [SerializeField] private float maxPitch = 85f;
    [Tooltip("How quickly the camera catches up to the mouse. Lower = heavier and floatier. 0 = no smoothing.")]
    [SerializeField] private float lookSmoothing = 12f;

    [Header("Flashlight (press F)")]
    [Tooltip("Leave empty and a spot light is created for you, attached to the camera.")]
    [SerializeField] private Light flashlight;
    [SerializeField] private bool flashlightStartsOn = false;
    [SerializeField] private float flashlightIntensity = 30f;
    [SerializeField] private float flashlightRange = 18f;
    [SerializeField] private float flashlightSpotAngle = 60f;
    [SerializeField] private float flashlightInnerAngle = 25f;
    [SerializeField] private Color flashlightColor = new Color(1f, 0.95f, 0.8f);
    [SerializeField] private bool flashlightShadows = true;
    [Tooltip("Where the light sits relative to the camera.")]
    [SerializeField] private Vector3 flashlightOffset = new Vector3(0.15f, -0.1f, 0.2f);
    [Tooltip("How closely the beam follows the camera. Lower = the beam trails behind when you turn. 0 = rigid.")]
    [SerializeField] private float flashlightFollowSpeed = 12f;
    [Tooltip("Optional click sound for turning it on/off.")]
    [SerializeField] private AudioClip flashlightClick;

    private CharacterController controller;
    private float verticalVelocity;

    // The mouse moves the TARGET angles instantly; the CURRENT angles chase them smoothly
    private float targetYaw, currentYaw;
    private float targetPitch, currentPitch;

    private Quaternion flashlightRotation;

    private InputAction moveAction;
    private InputAction lookAction;
    private InputAction gamepadLookAction;
    private InputAction jumpAction;
    private InputAction sprintAction;
    private InputAction flashlightAction;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();

        if (cameraPivot == null && Camera.main != null)
            cameraPivot = Camera.main.transform;

        targetYaw = currentYaw = transform.eulerAngles.y;
        targetPitch = currentPitch = 0f;

        // Actions defined in code so no Input Actions asset is needed
        moveAction = new InputAction("Move", InputActionType.Value);
        moveAction.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w")
            .With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a")
            .With("Right", "<Keyboard>/d");
        moveAction.AddBinding("<Gamepad>/leftStick");

        lookAction = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
        gamepadLookAction = new InputAction("Gamepad Look", InputActionType.Value, "<Gamepad>/rightStick");
        jumpAction = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
        jumpAction.AddBinding("<Gamepad>/buttonSouth"); // A on Xbox, Cross on PlayStation
        sprintAction = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
        sprintAction.AddBinding("<Gamepad>/leftStickPress");
        flashlightAction = new InputAction("Flashlight", InputActionType.Button, "<Keyboard>/f");
        flashlightAction.AddBinding("<Gamepad>/buttonWest"); // X on Xbox, Square on PlayStation

        SetUpFlashlight();
    }

    private void OnEnable()
    {
        moveAction.Enable();
        lookAction.Enable();
        gamepadLookAction.Enable();
        jumpAction.Enable();
        sprintAction.Enable();
        flashlightAction.Enable();
        LockCursor(true);
    }

    private void OnDisable()
    {
        moveAction.Disable();
        lookAction.Disable();
        gamepadLookAction.Disable();
        jumpAction.Disable();
        sprintAction.Disable();
        flashlightAction.Disable();
        LockCursor(false);
    }

    private void OnDestroy()
    {
        moveAction.Dispose();
        lookAction.Dispose();
        gamepadLookAction.Dispose();
        jumpAction.Dispose();
        sprintAction.Dispose();
        flashlightAction.Dispose();
    }

    private void Update()
    {
        HandleCursor();
        HandleLook();
        HandleMovement();

        if (flashlightAction.WasPressedThisFrame())
            ToggleFlashlight();
    }

    private void LateUpdate()
    {
        // The beam chases the camera's rotation a little slower than the camera itself,
        // so it sways slightly when you turn. Runs after the camera has moved this frame.
        if (flashlight == null || cameraPivot == null || flashlightFollowSpeed <= 0f) return;

        float t = 1f - Mathf.Exp(-flashlightFollowSpeed * Time.deltaTime);
        flashlightRotation = Quaternion.Slerp(flashlightRotation, cameraPivot.rotation, t);
        flashlight.transform.rotation = flashlightRotation;
    }

    private void HandleCursor()
    {
        // Esc frees the mouse, left click grabs it again
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            LockCursor(false);
        else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            LockCursor(true);
    }

    private void HandleLook()
    {
        // Mouse delta is already per-frame, so it does not use Time.deltaTime.
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 look = lookAction.ReadValue<Vector2>() * mouseSensitivity;
            targetYaw += look.x;
            targetPitch = Mathf.Clamp(targetPitch - look.y, -maxPitch, maxPitch);
        }

        // Stick input is a direction/value, so scale it by time for consistent turning speed.
        Vector2 gamepadLook = gamepadLookAction.ReadValue<Vector2>();
        targetYaw += gamepadLook.x * gamepadLookSensitivity * Time.deltaTime;
        targetPitch = Mathf.Clamp(
            targetPitch - gamepadLook.y * gamepadLookSensitivity * Time.deltaTime,
            -maxPitch,
            maxPitch);

        if (lookSmoothing > 0f)
        {
            // Frame-rate independent smoothing: the same feel at 30 or 144 fps
            float t = 1f - Mathf.Exp(-lookSmoothing * Time.deltaTime);
            currentYaw = Mathf.Lerp(currentYaw, targetYaw, t);
            currentPitch = Mathf.Lerp(currentPitch, targetPitch, t);
        }
        else
        {
            currentYaw = targetYaw;
            currentPitch = targetPitch;
        }

        // Yaw rotates the whole body, pitch tilts only the camera
        transform.rotation = Quaternion.Euler(0f, currentYaw, 0f);
        if (cameraPivot != null)
            cameraPivot.localRotation = Quaternion.Euler(currentPitch, 0f, 0f);
    }

    private void HandleMovement()
    {
        bool grounded = controller.isGrounded;

        // Small downward push keeps the controller snapped to the ground
        if (grounded && verticalVelocity < 0f)
            verticalVelocity = -2f;

        Vector2 input = moveAction.ReadValue<Vector2>();
        Vector3 move = transform.right * input.x + transform.forward * input.y;
        if (move.sqrMagnitude > 1f) move.Normalize(); // no faster diagonals

        float speed = sprintAction.IsPressed() ? sprintSpeed : walkSpeed;

        if (grounded && jumpAction.WasPressedThisFrame())
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);

        verticalVelocity += gravity * Time.deltaTime;

        Vector3 velocity = move * speed;
        velocity.y = verticalVelocity;
        controller.Move(velocity * Time.deltaTime);
    }

    private void SetUpFlashlight()
    {
        if (cameraPivot == null) return;

        if (flashlight == null)
        {
            // No light assigned, so build a spot light on the camera
            GameObject lightObject = new GameObject("Flashlight");
            lightObject.transform.SetParent(cameraPivot, false);
            lightObject.transform.localPosition = flashlightOffset;
            lightObject.transform.localRotation = Quaternion.identity;

            flashlight = lightObject.AddComponent<Light>();
            flashlight.type = LightType.Spot;
            flashlight.intensity = flashlightIntensity;
            flashlight.range = flashlightRange;
            flashlight.spotAngle = flashlightSpotAngle;
            flashlight.innerSpotAngle = flashlightInnerAngle;
            flashlight.color = flashlightColor;
            flashlight.shadows = flashlightShadows ? LightShadows.Soft : LightShadows.None;
        }

        flashlight.enabled = flashlightStartsOn;
        flashlightRotation = cameraPivot.rotation;
    }

    private void ToggleFlashlight()
    {
        if (flashlight == null) return;

        flashlight.enabled = !flashlight.enabled;

        if (flashlightClick != null)
            AudioSource.PlayClipAtPoint(flashlightClick, transform.position);
    }

    private void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
