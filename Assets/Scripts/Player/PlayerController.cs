using Unity.Netcode;
using UnityEngine;
using Unity.Netcode.Components;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : NetworkBehaviour
{
    [Header("Movement")]
    [SerializeField] private float walkSpeed = 5f;
    [SerializeField] private float sprintSpeed = 8f;
    [SerializeField] private float jumpHeight = 1.5f;
    [SerializeField] private float gravity = -20f;

    private float platformYawOffset;
    private MovingPlatform currentPlatform;

    private float mountedMountPointYaw;

    [Header("Ground Detection")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float groundCheckRadius = 0.2f;
    [SerializeField] private LayerMask groundMask;

    [Header("Camera")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private AudioListener audioListener;
    [SerializeField] private float mouseSensitivity = 2f;
    [SerializeField] private float maximumLookAngle = 85f;

    [Header("Player Visibility")]
    [SerializeField] private Transform playerModelRoot;
    [SerializeField] private string ownerHiddenLayer = "LocalPlayer";

    [Header("Debug")]
    [SerializeField] private bool isGrounded;

    private CharacterController characterController;

    private float verticalVelocity;
    private float cameraPitch;

    private bool cursorLocked;

    // Input written by the owning client and read by the server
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

    // Server-synchronised platform and mount rotation offset
    private readonly NetworkVariable<float> platformYawOffsetSync = new(
        0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    // Input supplied by the owning player while mounted
    private readonly NetworkVariable<Vector2> mountInput = new(
        Vector2.zero,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Owner);

    // Mount state is controlled by the server
    private readonly NetworkVariable<bool> isMounted = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<int> mountedMountableId = new(
        -1,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private int lastProcessedJumpRequestId;

    public bool IsMounted => isMounted.Value;

    public int MountedMountableId => mountedMountableId.Value;

    public Vector2 MountInput => mountInput.Value;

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

        Canvas playerCanvas = GetComponentInChildren<Canvas>(true);

        if (playerCanvas != null)
            playerCanvas.enabled = IsOwner;

        if (IsOwner)
        {
            lookYaw.Value = transform.eulerAngles.y;

            HideOwnerPlayerModel();
            LockCursor();
        }

        if (IsServer)
        {
            lastProcessedJumpRequestId = jumpRequestId.Value;
            platformYawOffsetSync.Value = platformYawOffset;
        }
    }

    // Hides the owning player's visible model from their camera
    private void HideOwnerPlayerModel()
    {
        if (playerCamera == null || playerModelRoot == null)
            return;

        int layer = LayerMask.NameToLayer(ownerHiddenLayer);

        if (layer < 0)
        {
            Debug.LogWarning(
                $"Layer '{ownerHiddenLayer}' does not exist",
                this);
            return;
        }

        SetLayerRecursively(playerModelRoot, layer);

        playerCamera.cullingMask &= ~(1 << layer);
    }

    // Applies a layer to the complete visual model hierarchy
    private void SetLayerRecursively(Transform target, int layer)
    {
        target.gameObject.layer = layer;

        foreach (Transform child in target)
            SetLayerRecursively(child, layer);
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

    // Applies local camera rotation after network transform updates
    private void LateUpdate()
    {
        if (!IsSpawned || !IsOwner || playerCamera == null)
            return;

        float targetWorldYaw =
            lookYaw.Value + platformYawOffsetSync.Value;

        float localYaw = Mathf.DeltaAngle(
            transform.eulerAngles.y,
            targetWorldYaw);

        playerCamera.transform.localRotation = Quaternion.Euler(
            cameraPitch,
            localYaw,
            0f);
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
            mountInput.Value = Vector2.zero;
            return;
        }

        HandleCameraLook();

        if (IsMounted)
        {
            HandleMountedInput();
            return;
        }

        mountInput.Value = Vector2.zero;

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

        sprintInput.Value =
            Input.GetKey(KeyCode.LeftShift);

        if (Input.GetKeyDown(KeyCode.Space))
            jumpRequestId.Value++;
    }

    // Reads input while occupying a mountable
    private void HandleMountedInput()
    {
        Vector2 input = Vector2.zero;

        if (Input.GetKey(KeyCode.W))
            input.y += 1f;

        if (Input.GetKey(KeyCode.S))
            input.y -= 1f;

        if (Input.GetKey(KeyCode.D))
            input.x += 1f;

        if (Input.GetKey(KeyCode.A))
            input.x -= 1f;

        mountInput.Value =
            Vector2.ClampMagnitude(input, 1f);

        moveInput.Value = Vector2.zero;
        sprintInput.Value = false;
    }

    // Handles local camera look and synchronises horizontal facing direction
    private void HandleCameraLook()
    {
        float mouseX =
            Input.GetAxis("Mouse X") * mouseSensitivity;

        float mouseY =
            Input.GetAxis("Mouse Y") * mouseSensitivity;

        lookYaw.Value += mouseX;

        cameraPitch -= mouseY;

        cameraPitch = Mathf.Clamp(
            cameraPitch,
            -maximumLookAngle,
            maximumLookAngle);
    }

    // Updates the synchronised platform rotation offset
    private void SetPlatformYawOffset(float value)
    {
        platformYawOffset = value;

        if (IsServer)
            platformYawOffsetSync.Value = value;
    }

    // Simulates player movement on the server
    private void HandleMovement()
    {
        if (IsMounted)
        {
            transform.rotation = Quaternion.Euler(
                0f,
                lookYaw.Value + platformYawOffset,
                0f);

            return;
        }

        float deltaTime = Time.deltaTime;

        ApplyMovingPlatformMovement();

        transform.rotation = Quaternion.Euler(
            0f,
            lookYaw.Value + platformYawOffset,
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

        Vector3 movementDirection = transform.rotation * new Vector3(
            moveInput.Value.x,
            0f,
            moveInput.Value.y);

        Vector3 movement = movementDirection * currentSpeed;

        movement.y = verticalVelocity;

        characterController.Move(
            movement * deltaTime);
    }

    // Applies the latest movement and horizontal rotation of the platform beneath the player
    private void ApplyMovingPlatformMovement()
    {
        if (groundCheck == null)
        {
            currentPlatform = null;
            return;
        }

        Vector3 origin =
            groundCheck.position + Vector3.up * 0.15f;

        if (!Physics.SphereCast(
            origin,
            groundCheckRadius,
            Vector3.down,
            out RaycastHit hit,
            0.4f,
            groundMask,
            QueryTriggerInteraction.Ignore))
        {
            currentPlatform = null;
            return;
        }

        MovingPlatform platform =
            hit.collider.GetComponentInParent<MovingPlatform>();

        if (platform == null)
        {
            currentPlatform = null;
            return;
        }

        if (currentPlatform != platform)
        {
            currentPlatform = platform;
            return;
        }

        Vector3 targetPosition =
            platform.GetPositionAfterDelta(transform.position);

        Vector3 platformMovement =
            targetPosition - transform.position;

        characterController.Move(platformMovement);

        Quaternion platformRotationDelta =
            platform.GetRotationAfterDelta(Quaternion.identity);

        Vector3 platformForward =
            platformRotationDelta * Vector3.forward;

        platformForward.y = 0f;

        if (platformForward.sqrMagnitude > 0.001f)
        {
            float platformYawDelta =
                Quaternion.LookRotation(platformForward.normalized).eulerAngles.y;

            SetPlatformYawOffset(
                platformYawOffset +
                Mathf.DeltaAngle(0f, platformYawDelta));
        }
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

    // Gets the horizontal facing direction of a mount point
    private float GetHorizontalYaw(Transform target)
    {
        Vector3 forward = target.forward;
        forward.y = 0f;

        if (forward.sqrMagnitude <= 0.001f)
            return target.eulerAngles.y;

        return Quaternion.LookRotation(forward.normalized).eulerAngles.y;
    }

    // Called by the server when the player successfully mounts something
    public void SetMountedServer(
        int mountableId,
        Transform mountPoint)
    {
        if (!IsServer || mountPoint == null)
            return;

        verticalVelocity = 0f;

        mountedMountableId.Value = mountableId;
        isMounted.Value = true;

        mountedMountPointYaw = GetHorizontalYaw(mountPoint);

        SetPlatformYawOffset(
            Mathf.DeltaAngle(
                lookYaw.Value,
                mountedMountPointYaw));

        currentPlatform = null;

        moveInput.Value = Vector2.zero;
        sprintInput.Value = false;
        mountInput.Value = Vector2.zero;

        characterController.enabled = false;

        transform.SetPositionAndRotation(
            mountPoint.position,
            Quaternion.Euler(0f, mountedMountPointYaw, 0f));
    }

    // Updates the player's position while preserving their look direction relative to the mount
    public void UpdateMountedPoseServer(Transform mountPoint)
    {
        if (!IsServer ||
            !IsMounted ||
            mountPoint == null)
            return;

        float currentMountYaw = GetHorizontalYaw(mountPoint);

        float mountYawDelta = Mathf.DeltaAngle(
            mountedMountPointYaw,
            currentMountYaw);

        SetPlatformYawOffset(
            platformYawOffset + mountYawDelta);

        mountedMountPointYaw = currentMountYaw;

        transform.position = mountPoint.position;

        transform.rotation = Quaternion.Euler(
            0f,
            lookYaw.Value + platformYawOffset,
            0f);
    }

    // Called by the server when the player dismounts
    public void SetDismountedServer(
        Vector3 position,
        Quaternion rotation)
    {
        if (!IsServer)
            return;

        transform.SetPositionAndRotation(
            position,
            rotation);

        SetPlatformYawOffset(
            Mathf.DeltaAngle(
                lookYaw.Value,
                rotation.eulerAngles.y));

        characterController.enabled = true;

        mountedMountableId.Value = -1;
        isMounted.Value = false;

        mountInput.Value = Vector2.zero;
        moveInput.Value = Vector2.zero;
        sprintInput.Value = false;

        verticalVelocity = -2f;
        currentPlatform = null;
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

    // Requests that the owning client teleport to a server-selected spawn position
    public void TeleportToSpawnServer(Vector3 position, Quaternion rotation)
    {
        Debug.Log(
            $"Spawn teleport attempt. Owner: {OwnerClientId}, IsServer: {IsServer}, IsSpawned: {IsSpawned}, Position: {position}",
            this);

        if (!IsServer || !IsSpawned)
        {
            Debug.LogWarning(
                $"Spawn teleport rejected. IsServer: {IsServer}, IsSpawned: {IsSpawned}",
                this);
            return;
        }

        verticalVelocity = 0f;
        currentPlatform = null;
        SetPlatformYawOffset(0f);

        ClientRpcParams clientRpcParams = new ClientRpcParams
        {
            Send = new ClientRpcSendParams
            {
                TargetClientIds = new[] { OwnerClientId }
            }
        };

        Debug.Log(
            $"Spawn teleport sent to owner {OwnerClientId}: {position}",
            this);

        TeleportToSpawnClientRpc(position, rotation, clientRpcParams);
    }

    // Performs the teleport on the owning client so its owner-authoritative NetworkTransform replicates it
    [ClientRpc]
    private void TeleportToSpawnClientRpc(
        Vector3 position,
        Quaternion rotation,
        ClientRpcParams clientRpcParams = default)
    {
        if (!IsOwner)
            return;

        Debug.Log(
        $"Spawn teleport received by owner {OwnerClientId}: {position}",
        this);

        NetworkTransform networkTransform =
            GetComponent<NetworkTransform>();

        if (networkTransform == null)
        {
            Debug.LogError(
                "PlayerController: No NetworkTransform found for spawn teleport",
                this);
            return;
        }

        verticalVelocity = 0f;
        currentPlatform = null;
        platformYawOffset = 0f;

        lookYaw.Value = rotation.eulerAngles.y;

        networkTransform.Teleport(
            position,
            rotation,
            transform.localScale);

        Debug.Log(
        $"Spawn teleport applied. Actual position: {transform.position}",
        this);
    }
}