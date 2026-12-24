
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// Limits the number of connected players using NGO connection approval
[RequireComponent(typeof(NetworkManager))]
public class NetworkPlayerLimit : MonoBehaviour
{
    [Header("Player Limit")]
    [SerializeField]
    [Range(1, 8)]
    private int maximumPlayers = 4;

    private NetworkManager networkManager;

    private readonly HashSet<ulong> pendingConnections = new();

    private void Awake()
    {
        networkManager = GetComponent<NetworkManager>();

        // Connection approval must be enabled before starting the host or server.
        networkManager.NetworkConfig.ConnectionApproval = true;

        networkManager.ConnectionApprovalCallback =
            ApprovalCheck;

        networkManager.OnClientConnectedCallback +=
            OnClientConnected;

        networkManager.OnClientDisconnectCallback +=
            OnClientDisconnected;
    }

    private void ApprovalCheck(
        NetworkManager.ConnectionApprovalRequest request,
        NetworkManager.ConnectionApprovalResponse response)
    {
        int connectedPlayers =
            networkManager.ConnectedClientsIds.Count;

        int totalPlayers =
            connectedPlayers + pendingConnections.Count;

        if (totalPlayers >= maximumPlayers)
        {
            response.Approved = false;
            response.CreatePlayerObject = false;
            response.Pending = false;
            response.Reason = "The server is full.";

            return;
        }

        pendingConnections.Add(request.ClientNetworkId);

        response.Approved = true;
        response.CreatePlayerObject = true;
        response.Pending = false;
    }

    private void OnClientConnected(ulong clientId)
    {
        pendingConnections.Remove(clientId);
    }

    private void OnClientDisconnected(ulong clientId)
    {
        pendingConnections.Remove(clientId);
    }

    private void OnDestroy()
    {
        if (networkManager == null)
            return;

        networkManager.OnClientConnectedCallback -=
            OnClientConnected;

        networkManager.OnClientDisconnectCallback -=
            OnClientDisconnected;
    }
}
