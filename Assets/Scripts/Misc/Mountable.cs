
using UnityEngine;

public class Mountable : Interactable
{
    [Header("Mountable")]
    [SerializeField] private int mountableId;
    [SerializeField] private Transform mountPoint;
    [SerializeField] private Transform dismountPoint;

    private MountableManager manager;

    public int MountableId => mountableId;
    public Transform MountPoint => mountPoint;
    public Transform DismountPoint => dismountPoint;

    public MountableManager Manager => manager;

    public bool IsOccupied =>
        manager != null &&
        manager.IsMountableOccupied(mountableId);

    public ulong OccupantClientId =>
        manager != null
            ? manager.GetMountableOccupant(mountableId)
            : ulong.MaxValue;

    public override bool CanInteract =>
        base.CanInteract &&
        manager != null &&
        manager.NetworkObject != null &&
        mountPoint != null &&
        !IsOccupied;

    protected override void Awake()
    {
        base.Awake();

        manager = GetComponentInParent<MountableManager>();
    }

    public void SetManager(MountableManager newManager)
    {
        manager = newManager;
    }

    public override void OnInteractRPC(
        GameObject interactor,
        Camera interactionCamera)
    {
        if (!CanInteract || interactor == null)
            return;

        PlayerInteractor playerInteractor =
            interactor.GetComponent<PlayerInteractor>();

        if (playerInteractor != null)
            playerInteractor.RequestMount(this);
    }
}
