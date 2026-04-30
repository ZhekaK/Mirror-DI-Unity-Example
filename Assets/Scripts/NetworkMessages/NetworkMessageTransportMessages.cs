using Mirror;

namespace MirrorDI.NetworkMessages
{
    public struct NetworkMessageSubscriptionMessage : NetworkMessage
    {
        public ushort MessageId;
        public bool IsSubscribed;
    }

    public struct NetworkMessageEnvelope : NetworkMessage
    {
        public ushort MessageId;
        public byte[] Payload;
    }
}
