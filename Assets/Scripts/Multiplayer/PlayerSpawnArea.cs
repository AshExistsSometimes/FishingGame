using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class PlayerSpawnArea : MonoBehaviour
{
    [Header("Spawn Area")]
    [SerializeField] private float spawnRadius = 5f;
    [SerializeField] private int spawnAttempts = 30;

    [Header("Player Dimensions")]
    [SerializeField] private float playerHeight = 2f;
    [SerializeField] private float playerRadius = 0.4f;
    [SerializeField] private Vector3 playerCenter = new Vector3(0f, 1f, 0f);

    [Header("Ground Detection")]
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private float raycastHeight = 5f;
    [SerializeField] private float groundOffset = 0.05f;

    [Header("Collision Detection")]
    [SerializeField] private LayerMask blockingMask;

    [Header("Spawn Timing")]
    [SerializeField] private float spawnWaitTimeout = 10f;

    [Header("Gizmos")]
    [SerializeField] private float gizmoSampleSpacing = 0.5f;
    [SerializeField] private float gizmoMarkerRadius = 0.12f;

    [Header("Networking")]
    [SerializeField] private NetworkManager networkManager;

    private readonly HashSet<ulong> pendingSpawns = new();

    private void Awake()
    {
        if (networkManager == null)
            networkManager = NetworkManager.Singleton;
    }

    private void Start()
    {
        if (networkManager == null)
        {
            Debug.LogError("PlayerSpawnArea: No NetworkManager found", this);
            return;
        }

        networkManager.OnClientConnectedCallback += OnClientConnected;

        if (!networkManager.IsServer)
            return;

        // Handle players who connected before this component started
        foreach (ulong clientId in networkManager.ConnectedClientsIds)
            SchedulePlayerSpawn(clientId);
    }

    // Handles newly connected clients on the server
    private void OnClientConnected(ulong clientId)
    {
        if (!networkManager.IsServer)
            return;

        SchedulePlayerSpawn(clientId);
    }

    // Waits for the player's NetworkObject to finish spawning
    private void SchedulePlayerSpawn(ulong clientId)
    {
        if (!pendingSpawns.Add(clientId))
            return;

        StartCoroutine(SpawnPlayerWhenReady(clientId));
    }

    private IEnumerator SpawnPlayerWhenReady(ulong clientId)
    {
        float elapsed = 0f;
        NetworkObject playerObject = null;

        while (elapsed < spawnWaitTimeout)
        {
            if (!networkManager.ConnectedClients.TryGetValue(
                clientId, out NetworkClient client))
            {
                break;
            }

            playerObject = client.PlayerObject;

            if (playerObject != null && playerObject.IsSpawned)
                break;

            elapsed += Time.deltaTime;
            yield return null;
        }

        if (playerObject == null || !playerObject.IsSpawned)
        {
            Debug.LogWarning(
                $"PlayerSpawnArea: Timed out waiting for player {clientId} to spawn",
                this);

            pendingSpawns.Remove(clientId);
            yield break;
        }

        // Allow the NetworkTransform to initialise before teleporting
        yield return null;

        if (!playerObject.IsSpawned)
        {
            pendingSpawns.Remove(clientId);
            yield break;
        }

        PlayerController player =
            playerObject.GetComponent<PlayerController>();

        if (player == null)
        {
            Debug.LogError(
                $"PlayerSpawnArea: Player {clientId} has no PlayerController",
                playerObject);

            pendingSpawns.Remove(clientId);
            yield break;
        }

        if (TryFindSpawnPosition(out Vector3 position))
        {
            Quaternion rotation = GetSpawnRotation();

            player.TeleportToSpawnServer(position, rotation);

            Debug.Log(
                $"PlayerSpawnArea: Sending player {clientId} to spawn position {position}",
                player);
        }
        else
        {
            Debug.LogWarning(
                $"PlayerSpawnArea: Could not find a valid spawn position for player {clientId}",
                this);
        }

        pendingSpawns.Remove(clientId);
    }

    // Searches the spawn area for an unoccupied position
    private bool TryFindSpawnPosition(out Vector3 spawnPosition)
    {
        for (int i = 0; i < spawnAttempts; i++)
        {
            Vector2 offset = Random.insideUnitCircle * spawnRadius;

            Vector3 candidate = transform.TransformPoint(
                new Vector3(offset.x, 0f, offset.y));

            if (!TryGetValidSurface(candidate, out spawnPosition))
                continue;

            return true;
        }

        spawnPosition = Vector3.zero;
        return false;
    }

    // Finds ground and checks whether the player can safely occupy the position
    private bool TryGetValidSurface(
        Vector3 candidate,
        out Vector3 spawnPosition)
    {
        Vector3 rayOrigin =
            candidate + Vector3.up * raycastHeight;

        if (!Physics.Raycast(
            rayOrigin,
            Vector3.down,
            out RaycastHit hit,
            raycastHeight * 2f,
            groundMask,
            QueryTriggerInteraction.Ignore))
        {
            spawnPosition = Vector3.zero;
            return false;
        }

        Vector3 position =
            hit.point + Vector3.up * groundOffset;

        if (IsPositionBlocked(position))
        {
            spawnPosition = Vector3.zero;
            return false;
        }

        spawnPosition = position;
        return true;
    }

    // Checks whether the player's capsule would overlap an obstacle or another player
    private bool IsPositionBlocked(Vector3 position)
    {
        Vector3 capsuleCenter = position + playerCenter;

        Vector3 bottom =
            capsuleCenter + Vector3.up * playerRadius;

        Vector3 top =
            capsuleCenter +
            Vector3.up * (playerHeight - playerRadius);

        return Physics.CheckCapsule(
            bottom,
            top,
            playerRadius,
            blockingMask,
            QueryTriggerInteraction.Ignore);
    }

    // Uses the spawn area's horizontal facing direction
    private Quaternion GetSpawnRotation()
    {
        Vector3 forward = transform.forward;
        forward.y = 0f;

        if (forward.sqrMagnitude <= 0.001f)
            return Quaternion.identity;

        return Quaternion.LookRotation(forward.normalized);
    }

    // Draws the spawn radius and previews available spawn positions
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, spawnRadius);

        if (gizmoSampleSpacing <= 0f)
            return;

        int sampleCount = Mathf.CeilToInt(
            spawnRadius * 2f / gizmoSampleSpacing);

        for (int x = 0; x <= sampleCount; x++)
        {
            for (int z = 0; z <= sampleCount; z++)
            {
                float localX =
                    -spawnRadius + x * gizmoSampleSpacing;

                float localZ =
                    -spawnRadius + z * gizmoSampleSpacing;

                if (localX * localX + localZ * localZ >
                    spawnRadius * spawnRadius)
                    continue;

                Vector3 candidate = transform.TransformPoint(
                    new Vector3(localX, 0f, localZ));

                Vector3 rayOrigin =
                    candidate + Vector3.up * raycastHeight;

                if (!Physics.Raycast(
                    rayOrigin,
                    Vector3.down,
                    out RaycastHit hit,
                    raycastHeight * 2f,
                    groundMask,
                    QueryTriggerInteraction.Ignore))
                    continue;

                Vector3 position =
                    hit.point + Vector3.up * groundOffset;

                Gizmos.color = IsPositionBlocked(position)
                    ? Color.red
                    : Color.green;

                Gizmos.DrawSphere(
                    position,
                    gizmoMarkerRadius);
            }
        }
    }

    private void OnDestroy()
    {
        if (networkManager != null)
            networkManager.OnClientConnectedCallback -= OnClientConnected;
    }
}