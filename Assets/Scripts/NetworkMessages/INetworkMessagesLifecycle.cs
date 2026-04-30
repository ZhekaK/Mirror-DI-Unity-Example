using Mirror;

namespace MirrorDI.NetworkMessages
{
    public interface INetworkMessagesLifecycle
    {
        void StartServer();
        void StopServer();
        void StartClient();
        void StopClient();
        void HandleClientConnected();
        void HandleClientDisconnected();
        void HandleServerDisconnected(NetworkConnectionToClient connection);
    }
}
