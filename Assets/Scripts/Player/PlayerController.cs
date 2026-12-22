
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Handles player input, movement and camera control.
/// Movement is simulated by the server.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : NetworkBehaviour
{
    [Header("Movement")]
    [SerializeField]
    private float walkSpeed = 5f;

    [SerializeField]
    private float sprintSpeed = 8f;

    [SerializeField]
    private float jumpHeight = 1.5f;

    [SerializeField]
    private float gravity = -20f;

    [Header("Ground Detection")]
    [SerializeField]
    private Transform groundCheck;

    [SerializeField]
    private float groundCheckRadius = 0.2f;

    [SerializeField]
    private LayerMask groundMask;

    [Header("Camera")]
    [SerializeField]
    private Camera playerCamera;

    [SerializeField]
    private AudioListener audioListener;

    [SerializeField]
    private float mouseSensitivity = 2f;

    [SerializeField]
    private float maximumLookAngle = 85f;

    [Header("Debug")]
    [SerializeField]
    private bool isGrounded;

    private CharacterController characterController;

    private float verticalVelocity;
    private float cameraPitch;

    private bool cursorLocked;

    // Input written by the owning client and read by the server.
    private readonly NetworkVariable<Vector2> moveInput = new(
        Vector2.zero,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Owner);

    private readonly NetworkVariable<bool> sprintInput = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Owner);

    private readonly NetworkVariable<int> jumpRequestId = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Owner);

    private readonly NetworkVariable<float> lookYaw = new(
        0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Owner);

    private int lastProcessedJumpRequestId;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
    }

    // Configures the player when its NetworkObject spawns
    public override void OnNetworkSpawn()
    {
        characterController.enabled = IsServer;

        if (playerCamera != null)
            playerCamera.enabled = IsOwner;

        if (audioListener != null)
            audioListener.enabled = IsOwner;

        if (IsOwner)
        {
            lookYaw.Value = transform.eulerAngles.y;

            LockCursor();
        }

        if (IsServer)
            lastProcessedJumpRequestId = jumpRequestId.Value;
    }

    // Handles local input and server movement
    private void Update()
    {
        if (!IsSpawned)
            return;

        if (IsOwner)
            HandleInput();

        if (IsServer)
            HandleMovement();
    }

    // Reads input from the owning client
    private void HandleInput()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            UnlockCursor();
            return;
        }

        if (!cursorLocked && Input.GetMouseButtonDown(0))
        {
            LockCursor();
            return;
        }

        if (!cursorLocked)
        {
            moveInput.Value = Vector2.zero;
            sprintInput.Value = false;
            return;
        }

        Vector2 input = Vector2.zero;

        if (Input.GetKey(KeyCode.W))
            input.y += 1f;

        if (Input.GetKey(KeyCode.S))
            input.y -= 1f;

        if (Input.GetKey(KeyCode.D))
            input.x += 1f;

        if (Input.GetKey(KeyCode.A))
            input.x -= 1f;

        moveInput.Value = Vector2.ClampMagnitude(input, 1f);

        sprintInput.Value = Input.GetKey(KeyCode.LeftShift);

        if (Input.GetKeyDown(KeyCode.Space))
            jumpRequestId.Value++;

        HandleCameraLook();
    }

    // Handles local camera rotation
    private void HandleCameraLook()
    {
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

        lookYaw.Value += mouseX;

        cameraPitch -= mouseY;
        cameraPitch = Mathf.Clamp(
            cameraPitch,
            -maximumLookAngle,
            maximumLookAngle);

        if (playerCamera != null)
        {
            playerCamera.transform.localRotation =
                Quaternion.Euler(cameraPitch, 0f, 0f);
        }
    }

    // Simulates player movement on the server
    private void HandleMovement()
    {
        float deltaTime = Time.deltaTime;

        transform.rotation = Quaternion.Euler(
            0f,
            lookYaw.Value,
            0f);

        isGrounded = CheckGrounded();

        if (isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;

        if (jumpRequestId.Value != lastProcessedJumpRequestId)
        {
            lastProcessedJumpRequestId = jumpRequestId.Value;

            if (isGrounded)
            {
                verticalVelocity = Mathf.Sqrt(
                    jumpHeight * -2f * gravity);
            }
        }

        verticalVelocity += gravity * deltaTime;

        float currentSpeed = sprintInput.Value
            ? sprintSpeed
            : walkSpeed;

        Vector3 movementDirection = Quaternion.Euler(
            0f,
            lookYaw.Value,
            0f) * new Vector3(
                moveInput.Value.x,
                0f,
                moveInput.Value.y);

        Vector3 movement = movementDirection * currentSpeed;

        movement.y = verticalVelocity;

        characterController.Move(movement * deltaTime);
    }

    // Checks whether the player is standing on the ground
    private bool CheckGrounded()
    {
        if (groundCheck != null)
        {
            return Physics.CheckSphere(
                groundCheck.position,
                groundCheckRadius,
                groundMask,
                QueryTriggerInteraction.Ignore);
        }

        return characterController.isGrounded;
    }

    // Locks the cursor for camera control
    private void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        cursorLocked = true;
    }

    // Releases the cursor
    private void UnlockCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        cursorLocked = false;
    }

    // Restores the cursor when the player despawns
    public override void OnNetworkDespawn()
    {
        if (IsOwner)
            UnlockCursor();
    }

    // Draws the ground detection sphere
    private void OnDrawGizmosSelected()
    {
        if (groundCheck == null)
            return;

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(
            groundCheck.position,
            groundCheckRadius);
    }
}
