using System;
using Unity.Netcode;
using UnityEngine;

[Serializable]
public struct MountableOccupancy :
    INetworkSerializable,
    IEquatable<MountableOccupancy>
{
    public int MountableId;
    public ulong OccupantClientId;

    public MountableOccupancy(int mountableId, ulong occupantClientId)
    {
        MountableId = mountableId;
        OccupantClientId = occupantClientId;
    }

    public void NetworkSerialize<T>(BufferSerializer<T> serializer)
        where T : IReaderWriter
    {
        serializer.SerializeValue(ref MountableId);
        serializer.SerializeValue(ref OccupantClientId);
    }

    public bool Equals(MountableOccupancy other)
    {
        return MountableId == other.MountableId &&
               OccupantClientId == other.OccupantClientId;
    }
}

[RequireComponent(typeof(NetworkObject))]
public class MountableManager : NetworkBehaviour
{
    [Header("Mountables")]
    [SerializeField] private float fallbackDismountDistance = 2f;

    private NetworkList<MountableOccupancy> mountableOccupancy;

    private Mountable[] mountables;

    private void Awake()
    {
        mountableOccupancy = new NetworkList<MountableOccupancy>();

        RegisterSceneMountables();
    }

    // Finds and registers mountables throughout the loaded scene
    private void RegisterSceneMountables()
    {
        mountables = FindObjectsOfType<Mountable>(true);

        foreach (Mountable mountable in mountables)
        {
            if (mountable == null)
                continue;

            if (mountable.Manager != null &&
                mountable.Manager != this)
            {
                Debug.LogWarning(
                    $"Mountable '{mountable.name}' is already assigned to another manager",
                    mountable);

                continue;
            }

            mountable.SetManager(this);

            Debug.Log(
                $"Registered mountable '{mountable.name}' (ID: {mountable.MountableId})",
                mountable);
        }

        Debug.Log(
            $"[{name}] Found {mountables.Length} scene mountables",
            this);
    }

    public override void OnNetworkSpawn()
    {
        if (!IsServer)
            return;

        mountableOccupancy.Clear();

        foreach (Mountable mountable in mountables)
        {
            if (mountable == null || mountable.Manager != this)
                continue;

            if (GetOccupancyIndex(mountable.MountableId) >= 0)
            {
                Debug.LogError(
                    $"Duplicate Mountable ID {mountable.MountableId} on {name}",
                    mountable);

                continue;
            }

            mountableOccupancy.Add(
                new MountableOccupancy(
                    mountable.MountableId,
                    ulong.MaxValue));
        }

        Debug.Log(
            $"[{name}] MountableManager spawned with {mountableOccupancy.Count} registered mountables",
            this);
    }

    private void Update()
    {
        if (!IsServer || !IsSpawned)
            return;

        UpdateMountedPlayers();
    }

    // Attempts to mount a player after validating the request on the server
    public bool TryMountServer(
        PlayerController player,
        PlayerInteractor interactor,
        int mountableId,
        ulong senderClientId)
    {
        if (!IsServer ||
            player == null ||
            interactor == null ||
            player.OwnerClientId != senderClientId ||
            player.IsMounted)
            return false;

        Mountable mountable = GetMountable(mountableId);

        if (mountable == null ||
            !mountable.CanInteract ||
            mountable.MountPoint == null ||
            mountable.InteractionCollider == null)
            return false;

        Vector3 closestPoint =
            mountable.InteractionCollider.ClosestPoint(
                player.transform.position);

        float distance =
            Vector3.Distance(player.transform.position, closestPoint);

        if (distance > interactor.InteractionRange)
            return false;

        int index = GetOccupancyIndex(mountableId);

        if (index < 0)
            return false;

        MountableOccupancy occupancy =
            mountableOccupancy[index];

        if (occupancy.OccupantClientId != ulong.MaxValue)
            return false;

        occupancy.OccupantClientId = senderClientId;
        mountableOccupancy[index] = occupancy;

        player.SetMountedServer(
            mountableId,
            mountable.MountPoint);

        interactor.SetMountedManagerServer(
            new NetworkObjectReference(NetworkObject));

        return true;
    }

    // Attempts to dismount a player after validating the request
    public bool TryDismountServer(
        PlayerController player,
        PlayerInteractor interactor,
        ulong senderClientId)
    {
        if (!IsServer ||
            player == null ||
            interactor == null ||
            player.OwnerClientId != senderClientId ||
            !player.IsMounted)
            return false;

        int mountableId = player.MountedMountableId;
        int index = GetOccupancyIndex(mountableId);

        if (index < 0)
            return false;

        MountableOccupancy occupancy =
            mountableOccupancy[index];

        if (occupancy.OccupantClientId != senderClientId)
            return false;

        Mountable mountable = GetMountable(mountableId);

        Vector3 dismountPosition;
        Quaternion dismountRotation;

        if (mountable != null && mountable.DismountPoint != null)
        {
            dismountPosition = mountable.DismountPoint.position;
            dismountRotation = mountable.DismountPoint.rotation;
        }
        else
        {
            dismountPosition =
                transform.position +
                transform.forward * fallbackDismountDistance;

            Vector3 forward = transform.forward;
            forward.y = 0f;

            dismountRotation = forward.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(forward.normalized)
                : Quaternion.identity;
        }

        occupancy.OccupantClientId = ulong.MaxValue;
        mountableOccupancy[index] = occupancy;

        player.SetDismountedServer(
            dismountPosition,
            dismountRotation);

        interactor.ClearMountedManagerServer();

        return true;
    }

    // Keeps mounted players aligned with their mount points
    private void UpdateMountedPlayers()
    {
        for (int i = 0; i < mountableOccupancy.Count; i++)
        {
            MountableOccupancy occupancy =
                mountableOccupancy[i];

            if (occupancy.OccupantClientId == ulong.MaxValue)
                continue;

            Mountable mountable =
                GetMountable(occupancy.MountableId);

            PlayerController player =
                GetPlayer(occupancy.OccupantClientId);

            if (mountable == null ||
                mountable.MountPoint == null ||
                player == null)
                continue;

            player.UpdateMountedPoseServer(mountable.MountPoint);
        }
    }

    public PlayerController GetOccupant(int mountableId)
    {
        if (!IsServer)
            return null;

        int index = GetOccupancyIndex(mountableId);

        if (index < 0)
            return null;

        ulong clientId =
            mountableOccupancy[index].OccupantClientId;

        return clientId == ulong.MaxValue
            ? null
            : GetPlayer(clientId);
    }

    public bool IsMountableOccupied(int mountableId)
    {
        int index = GetOccupancyIndex(mountableId);

        return index >= 0 &&
               mountableOccupancy[index].OccupantClientId
               != ulong.MaxValue;
    }

    public ulong GetMountableOccupant(int mountableId)
    {
        int index = GetOccupancyIndex(mountableId);

        return index >= 0
            ? mountableOccupancy[index].OccupantClientId
            : ulong.MaxValue;
    }

    private PlayerController GetPlayer(ulong clientId)
    {
        if (NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.ConnectedClients.TryGetValue(
                clientId,
                out NetworkClient client))
            return null;

        if (client.PlayerObject == null)
            return null;

        return client.PlayerObject.GetComponent<PlayerController>();
    }

    private Mountable GetMountable(int mountableId)
    {
        foreach (Mountable mountable in mountables)
        {
            if (mountable != null &&
                mountable.Manager == this &&
                mountable.MountableId == mountableId)
                return mountable;
        }

        return null;
    }

    private int GetOccupancyIndex(int mountableId)
    {
        for (int i = 0; i < mountableOccupancy.Count; i++)
        {
            if (mountableOccupancy[i].MountableId == mountableId)
                return i;
        }

        return -1;
    }

    // Allows Netcode to clean up its NetworkVariables when this component is destroyed
    public override void OnDestroy()
    {
        base.OnDestroy();
    }
}