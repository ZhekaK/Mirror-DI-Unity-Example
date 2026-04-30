using Mirror;
using UnityEngine;
using Zenject;

namespace MirrorDI.NetworkMessages
{
    public sealed class Server : MonoBehaviour
    {
        INetworkMessagesService networkMessages;

        [Inject]
        public void Construct(INetworkMessagesService networkMessages)
        {
            this.networkMessages = networkMessages;
        }

        void Start()
        {
            if (networkMessages == null)
            {
                Debug.LogError("Server was not injected. Add SceneContext and NetworkMessagesInstaller to the scene.");
                return;
            }

            networkMessages.ServerClientSubscribed += OnServerClientSubscribed;
        }

        void OnDestroy()
        {
            if (networkMessages != null)
                networkMessages.ServerClientSubscribed -= OnServerClientSubscribed;
        }

        void OnServerClientSubscribed(NetworkConnectionToClient connection, ushort messageId)
        {
            if (messageId != NetworkMessageId<HelloMessage>.Id)
                return;

            networkMessages.SendToClient(connection, new HelloMessage
            {
                Text = "Hello Client!"
            });
        }
    }
}
