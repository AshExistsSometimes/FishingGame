
using System;
using TMPro;
using Unity.Netcode;
using UnityEngine;

public class PlayerInteractor : NetworkBehaviour
{
    [Header("Interaction")]
    [SerializeField] private Camera playerCamera;

    [Min(0f)]
    [SerializeField] private float interactionRange = 3f;

    public float InteractionRange => interactionRange;

    [SerializeField] private LayerMask interactionMask = ~0;
    [SerializeField] private KeyCode interactionKey = KeyCode.E;

    [Header("Interaction Popup")]
    [SerializeField] private GameObject interactPopup;
    [SerializeField] private TMP_Text interactText;

    private readonly NetworkVariable<NetworkObjectReference> mountedManagerReference =
        new NetworkVariable<NetworkObjectReference>(
            default,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

    private IInteractable currentInteractable;
    private PlayerController playerController;

    private void Awake()
    {
        if (playerCamera == null)
            playerCamera = GetComponentInChildren<Camera>(true);

        playerController = GetComponent<PlayerController>();

        if (interactPopup != null)
            interactPopup.SetActive(false);
    }

    private void Update()
    {
        if (!IsOwner || !IsSpawned)
            return;

        if (playerCamera == null)
        {
            SetCurrentInteractable(null);
            HideInteractionPopup();
            return;
        }

        if (playerController != null && playerController.IsMounted)
        {
            SetCurrentInteractable(null);
            ShowDismountPopup();

            if (Input.GetKeyDown(interactionKey))
                RequestDismount();

            return;
        }

        CheckForInteractable();

        if (currentInteractable != null &&
            currentInteractable.CanInteract &&
            Input.GetKeyDown(interactionKey))
        {
            currentInteractable.OnInteractRPC(gameObject, playerCamera);
        }
    }

    // Finds the assigned interaction collider among all camera raycast hits
    private void CheckForInteractable()
    {
        Ray ray = playerCamera.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0f));

        RaycastHit[] hits = Physics.RaycastAll(
            ray,
            interactionRange,
            interactionMask,
            QueryTriggerInteraction.Collide);

        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        IInteractable foundInteractable = null;

        foreach (RaycastHit hit in hits)
        {
            MonoBehaviour[] behaviours =
                hit.collider.GetComponentsInParent<MonoBehaviour>(true);

            foreach (MonoBehaviour behaviour in behaviours)
            {
                if (!(behaviour is IInteractable interactable))
                    continue;

                if (!(behaviour is Interactable interactableBase))
                    continue;

                if (!interactableBase.IsInteractionCollider(hit.collider))
                    continue;

                if (!interactable.CanInteract)
                    continue;

                foundInteractable = interactable;
                break;
            }

            if (foundInteractable != null)
                break;
        }

        SetCurrentInteractable(foundInteractable);
    }

    // Handles changing the currently hovered interactable
    private void SetCurrentInteractable(IInteractable newInteractable)
    {
        if (currentInteractable == newInteractable)
            return;

        if (currentInteractable != null)
            currentInteractable.OnHoverStop();

        currentInteractable = newInteractable;

        if (currentInteractable != null)
        {
            currentInteractable.OnHoverStart();
            ShowInteractionPopup(currentInteractable.InteractionType);
        }
        else
        {
            HideInteractionPopup();
        }
    }

    // Displays the interaction prompt
    private void ShowInteractionPopup(InteractionType interactionType)
    {
        if (interactPopup == null || interactText == null)
            return;

        string interactionName = GetInteractionTypeName(interactionType);

        interactText.text =
            $"Press <color=yellow>[{interactionKey}]</color> to {interactionName}";

        interactPopup.SetActive(true);
    }

    private void ShowDismountPopup()
    {
        if (interactPopup == null || interactText == null)
            return;

        interactText.text =
            $"Press <color=yellow>[{interactionKey}]</color> to Dismount";

        interactPopup.SetActive(true);
    }

    private string GetInteractionTypeName(InteractionType interactionType)
    {
        switch (interactionType)
        {
            case InteractionType.PickUp:
                return "Pick Up";

            case InteractionType.Use:
                return "Use";

            case InteractionType.Open:
                return "Open";

            case InteractionType.Close:
                return "Close";

            case InteractionType.Talk:
                return "Talk";

            case InteractionType.Shop:
                return "Shop";

            case InteractionType.Drive:
                return "Sail";

            default:
                return interactionType.ToString();
        }
    }

    private void HideInteractionPopup()
    {
        if (interactPopup != null)
            interactPopup.SetActive(false);
    }

    // Requests mounting through the server
    public void RequestMount(Mountable mountable)
    {
        if (!IsOwner || mountable == null)
        {
            Debug.LogWarning("Mount request failed: invalid owner or mountable", this);
            return;
        }

        if (mountable.Manager == null)
        {
            Debug.LogWarning(
                $"Mount request failed: '{mountable.name}' has no MountableManager",
                mountable);

            return;
        }

        if (!mountable.Manager.NetworkObject.IsSpawned)
        {
            Debug.LogWarning(
                $"Mount request failed: MountableManager on '{mountable.Manager.name}' is not spawned",
                mountable.Manager);

            return;
        }

        RequestMountServerRpc(
            new NetworkObjectReference(mountable.Manager.NetworkObject),
            mountable.MountableId);
    }

    private void RequestDismount()
    {
        if (!mountedManagerReference.Value.TryGet(
            out NetworkObject managerNetworkObject))
        {
            Debug.LogWarning("Dismount request failed: no mounted manager reference", this);
            return;
        }

        RequestDismountServerRpc(
            new NetworkObjectReference(managerNetworkObject));
    }

    [ServerRpc]
    private void RequestMountServerRpc(
        NetworkObjectReference managerReference,
        int mountableId,
        ServerRpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId)
            return;

        if (!managerReference.TryGet(
            out NetworkObject managerNetworkObject))
        {
            Debug.LogWarning("Mount request failed: manager NetworkObject reference could not be resolved");
            return;
        }

        MountableManager manager =
            managerNetworkObject.GetComponent<MountableManager>();

        if (manager == null)
        {
            Debug.LogWarning("Mount request failed: NetworkObject has no MountableManager");
            return;
        }

        if (playerController == null)
            playerController = GetComponent<PlayerController>();

        if (playerController == null)
            return;

        bool mounted = manager.TryMountServer(
            playerController,
            this,
            mountableId,
            rpcParams.Receive.SenderClientId);

        if (!mounted)
        {
            Debug.LogWarning(
                $"Mount request rejected by server for mountable ID {mountableId}",
                this);
        }
    }

    [ServerRpc]
    private void RequestDismountServerRpc(
        NetworkObjectReference managerReference,
        ServerRpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId)
            return;

        if (!managerReference.TryGet(
            out NetworkObject managerNetworkObject))
            return;

        MountableManager manager =
            managerNetworkObject.GetComponent<MountableManager>();

        if (manager == null)
            return;

        if (playerController == null)
            playerController = GetComponent<PlayerController>();

        if (playerController == null)
            return;

        manager.TryDismountServer(
            playerController,
            this,
            rpcParams.Receive.SenderClientId);
    }

    // Stores the manager reference so the owning player can request dismounting
    public void SetMountedManagerServer(
        NetworkObjectReference managerReference)
    {
        if (!IsServer)
            return;

        mountedManagerReference.Value = managerReference;
    }

    public void ClearMountedManagerServer()
    {
        if (!IsServer)
            return;

        mountedManagerReference.Value = default;
    }

    private void OnDisable()
    {
        SetCurrentInteractable(null);
        HideInteractionPopup();
    }
}
