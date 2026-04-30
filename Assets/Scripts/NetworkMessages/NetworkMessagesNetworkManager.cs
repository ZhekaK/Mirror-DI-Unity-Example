using Mirror;
using UnityEngine;
using Zenject;

namespace MirrorDI.NetworkMessages
{
    public sealed class NetworkMessagesNetworkManager : NetworkManager
    {
        INetworkMessagesLifecycle lifecycle;

        [Inject]
        public void Construct([InjectOptional] INetworkMessagesLifecycle lifecycle)
        {
            this.lifecycle = lifecycle;
        }

        public override void Reset()
        {
            base.Reset();
            autoCreatePlayer = false;
        }

        public override void Awake()
        {
            if (playerPrefab == null)
                autoCreatePlayer = false;

            base.Awake();
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            lifecycle?.StartServer();
        }

        public override void OnStopServer()
        {
            lifecycle?.StopServer();
            base.OnStopServer();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            lifecycle?.StartClient();
        }

        public override void OnStopClient()
        {
            lifecycle?.StopClient();
            base.OnStopClient();
        }

        public override void OnClientConnect()
        {
            base.OnClientConnect();
            lifecycle?.HandleClientConnected();
        }

        public override void OnClientDisconnect()
        {
            lifecycle?.HandleClientDisconnected();
            base.OnClientDisconnect();
        }

        public override void OnServerDisconnect(NetworkConnectionToClient connection)
        {
            lifecycle?.HandleServerDisconnected(connection);
            base.OnServerDisconnect(connection);
        }

        public override void Start()
        {
            base.Start();

            if (lifecycle == null)
                Debug.LogError("NetworkMessagesNetworkManager was not injected. Add SceneContext and NetworkMessagesInstaller to the scene.");
        }
    }
}
