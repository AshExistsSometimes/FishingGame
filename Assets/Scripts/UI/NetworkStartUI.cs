
using Unity.Netcode;
using UnityEngine;


// Temporary interface for starting multiplayer sessions
// REPLACE ME LATER WITH A PROPER MULTIPLAYER MENU
public class NetworkStartUI : MonoBehaviour
{
    private void OnGUI()
    {
        NetworkManager networkManager = NetworkManager.Singleton;

        if (networkManager == null)
            return;

        GUILayout.BeginArea(new Rect(10f, 10f, 200f, 180f));

        if (!networkManager.IsListening)
        {
            if (GUILayout.Button("Start Host"))
                networkManager.StartHost();

            if (GUILayout.Button("Start Client"))
                networkManager.StartClient();

            if (GUILayout.Button("Start Server"))
                networkManager.StartServer();
        }
        else
        {
            GUILayout.Label(networkManager.IsHost
                ? "Connected: Host"
                : networkManager.IsServer
                    ? "Connected: Server"
                    : "Connected: Client");

            if (GUILayout.Button("Disconnect"))
                networkManager.Shutdown();
        }

        GUILayout.EndArea();
    }
}
