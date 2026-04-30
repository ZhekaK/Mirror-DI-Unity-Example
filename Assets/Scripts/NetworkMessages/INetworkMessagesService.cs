using System;
using Mirror;

namespace MirrorDI.NetworkMessages
{
    public interface INetworkMessagesService
    {
        event Action<NetworkConnectionToClient, ushort> ServerClientSubscribed;
        event Action<NetworkConnectionToClient, ushort> ServerClientUnsubscribed;

        IDisposable Subscribe<TMessage>(Action<TMessage> handler, int channelId = Channels.Reliable)
            where TMessage : struct, NetworkMessage;

        IDisposable RegisterServerHandler<TMessage>(Action<NetworkConnectionToClient, TMessage> handler)
            where TMessage : struct, NetworkMessage;

        bool HasSubscription<TMessage>(NetworkConnectionToClient connection)
            where TMessage : struct, NetworkMessage;

        bool SendToClient<TMessage>(NetworkConnectionToClient connection, TMessage message, int channelId = Channels.Reliable)
            where TMessage : struct, NetworkMessage;

        int SendToSubscribed<TMessage>(TMessage message, int channelId = Channels.Reliable)
            where TMessage : struct, NetworkMessage;

        void SendToServer<TMessage>(TMessage message, int channelId = Channels.Reliable)
            where TMessage : struct, NetworkMessage;
    }
}
