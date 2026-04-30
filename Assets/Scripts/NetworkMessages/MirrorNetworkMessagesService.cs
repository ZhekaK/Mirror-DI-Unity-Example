using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;
using Zenject;

namespace MirrorDI.NetworkMessages
{
    public sealed class MirrorNetworkMessagesService : INetworkMessagesService, INetworkMessagesLifecycle, IInitializable, IDisposable
    {
        readonly Dictionary<ushort, IClientHandlerBucket> clientHandlers = new Dictionary<ushort, IClientHandlerBucket>();
        readonly Dictionary<ushort, IServerHandlerBucket> serverHandlers = new Dictionary<ushort, IServerHandlerBucket>();
        readonly Dictionary<int, HashSet<ushort>> serverSubscriptionsByConnection = new Dictionary<int, HashSet<ushort>>();

        public event Action<NetworkConnectionToClient, ushort> ServerClientSubscribed;
        public event Action<NetworkConnectionToClient, ushort> ServerClientUnsubscribed;

        public void Initialize()
        {
            RegisterMirrorHandlers();
        }

        public void Dispose()
        {
            NetworkClient.UnregisterHandler<NetworkMessageEnvelope>();
            NetworkServer.UnregisterHandler<NetworkMessageEnvelope>();
            NetworkServer.UnregisterHandler<NetworkMessageSubscriptionMessage>();

            clientHandlers.Clear();
            serverHandlers.Clear();
            serverSubscriptionsByConnection.Clear();

            ServerClientSubscribed = null;
            ServerClientUnsubscribed = null;
        }

        public void StartServer()
        {
            RegisterMirrorHandlers();
            serverSubscriptionsByConnection.Clear();
        }

        public void StopServer()
        {
            serverSubscriptionsByConnection.Clear();
        }

        public void StartClient()
        {
            RegisterMirrorHandlers();
        }

        public void StopClient()
        {
        }

        public void HandleClientConnected()
        {
            SendAllClientSubscriptions();
        }

        public void HandleClientDisconnected()
        {
        }

        public void HandleServerDisconnected(NetworkConnectionToClient connection)
        {
            if (connection == null)
                return;

            serverSubscriptionsByConnection.Remove(connection.connectionId);
        }

        public IDisposable Subscribe<TMessage>(Action<TMessage> handler, int channelId = Channels.Reliable)
            where TMessage : struct, NetworkMessage
        {
            if (handler == null)
                throw new ArgumentNullException(nameof(handler));

            ushort messageId = NetworkMessageId<TMessage>.Id;
            bool shouldSendSubscription = !clientHandlers.ContainsKey(messageId);

            ClientHandlerBucket<TMessage> bucket = GetOrCreateClientBucket<TMessage>(messageId);
            bucket.Add(handler);

            if (shouldSendSubscription)
                SendClientSubscription(messageId, true, channelId);

            return new ClientSubscription<TMessage>(this, handler, channelId);
        }

        public IDisposable RegisterServerHandler<TMessage>(Action<NetworkConnectionToClient, TMessage> handler)
            where TMessage : struct, NetworkMessage
        {
            if (handler == null)
                throw new ArgumentNullException(nameof(handler));

            ushort messageId = NetworkMessageId<TMessage>.Id;
            ServerHandlerBucket<TMessage> bucket = GetOrCreateServerBucket<TMessage>(messageId);
            bucket.Add(handler);

            return new ServerHandlerSubscription<TMessage>(this, handler);
        }

        public bool HasSubscription<TMessage>(NetworkConnectionToClient connection)
            where TMessage : struct, NetworkMessage
        {
            return connection != null && HasSubscription(connection, NetworkMessageId<TMessage>.Id);
        }

        public bool SendToClient<TMessage>(NetworkConnectionToClient connection, TMessage message, int channelId = Channels.Reliable)
            where TMessage : struct, NetworkMessage
        {
            if (connection == null)
            {
                Debug.LogWarning($"Can not send {typeof(TMessage).Name}: connection is null.");
                return false;
            }

            ushort messageId = NetworkMessageId<TMessage>.Id;
            if (!HasSubscription(connection, messageId))
                return false;

            SendEnvelopeToClient(connection, messageId, Serialize(message), channelId);
            return true;
        }

        public int SendToSubscribed<TMessage>(TMessage message, int channelId = Channels.Reliable)
            where TMessage : struct, NetworkMessage
        {
            if (!NetworkServer.active)
            {
                Debug.LogWarning($"Can not send {typeof(TMessage).Name}: NetworkServer is not active.");
                return 0;
            }

            ushort messageId = NetworkMessageId<TMessage>.Id;
            byte[] payload = Serialize(message);
            int sentCount = 0;

            foreach (NetworkConnectionToClient connection in NetworkServer.connections.Values)
            {
                if (!HasSubscription(connection, messageId))
                    continue;

                SendEnvelopeToClient(connection, messageId, payload, channelId);
                sentCount++;
            }

            return sentCount;
        }

        public void SendToServer<TMessage>(TMessage message, int channelId = Channels.Reliable)
            where TMessage : struct, NetworkMessage
        {
            if (!NetworkClient.isConnected)
            {
                Debug.LogWarning($"Can not send {typeof(TMessage).Name}: NetworkClient is not connected.");
                return;
            }

            NetworkClient.Send(new NetworkMessageEnvelope
            {
                MessageId = NetworkMessageId<TMessage>.Id,
                Payload = Serialize(message)
            }, channelId);
        }

        void RegisterMirrorHandlers()
        {
            NetworkClient.ReplaceHandler<NetworkMessageEnvelope>(OnClientEnvelope);
            NetworkServer.ReplaceHandler<NetworkMessageEnvelope>(OnServerEnvelope);
            NetworkServer.ReplaceHandler<NetworkMessageSubscriptionMessage>(OnServerSubscriptionMessage);
        }

        void OnClientEnvelope(NetworkMessageEnvelope envelope)
        {
            if (!clientHandlers.TryGetValue(envelope.MessageId, out IClientHandlerBucket bucket))
            {
                Debug.LogWarning($"Client received message id {envelope.MessageId}, but no local subscription exists. Message dropped.");
                return;
            }

            bucket.Invoke(envelope.Payload);
        }

        void OnServerEnvelope(NetworkConnectionToClient connection, NetworkMessageEnvelope envelope)
        {
            if (!serverHandlers.TryGetValue(envelope.MessageId, out IServerHandlerBucket bucket))
            {
                Debug.LogWarning($"Server received message id {envelope.MessageId} from connection {connection.connectionId}, but no server handler exists. Message dropped.");
                return;
            }

            bucket.Invoke(connection, envelope.Payload);
        }

        void OnServerSubscriptionMessage(NetworkConnectionToClient connection, NetworkMessageSubscriptionMessage message)
        {
            if (connection == null)
                return;

            HashSet<ushort> subscriptions = GetOrCreateServerSubscriptions(connection.connectionId);
            bool changed = message.IsSubscribed
                ? subscriptions.Add(message.MessageId)
                : subscriptions.Remove(message.MessageId);

            if (!changed)
                return;

            if (message.IsSubscribed)
                ServerClientSubscribed?.Invoke(connection, message.MessageId);
            else
                ServerClientUnsubscribed?.Invoke(connection, message.MessageId);
        }

        bool HasSubscription(NetworkConnectionToClient connection, ushort messageId)
        {
            return connection != null
                && serverSubscriptionsByConnection.TryGetValue(connection.connectionId, out HashSet<ushort> subscriptions)
                && subscriptions.Contains(messageId);
        }

        void SendEnvelopeToClient(NetworkConnectionToClient connection, ushort messageId, byte[] payload, int channelId)
        {
            connection.Send(new NetworkMessageEnvelope
            {
                MessageId = messageId,
                Payload = payload
            }, channelId);
        }

        void SendClientSubscription(ushort messageId, bool isSubscribed, int channelId)
        {
            if (!NetworkClient.isConnected)
                return;

            NetworkClient.Send(new NetworkMessageSubscriptionMessage
            {
                MessageId = messageId,
                IsSubscribed = isSubscribed
            }, channelId);
        }

        void SendAllClientSubscriptions()
        {
            foreach (ushort messageId in clientHandlers.Keys)
                SendClientSubscription(messageId, true, Channels.Reliable);
        }

        HashSet<ushort> GetOrCreateServerSubscriptions(int connectionId)
        {
            if (!serverSubscriptionsByConnection.TryGetValue(connectionId, out HashSet<ushort> subscriptions))
            {
                subscriptions = new HashSet<ushort>();
                serverSubscriptionsByConnection.Add(connectionId, subscriptions);
            }

            return subscriptions;
        }

        ClientHandlerBucket<TMessage> GetOrCreateClientBucket<TMessage>(ushort messageId)
            where TMessage : struct, NetworkMessage
        {
            if (clientHandlers.TryGetValue(messageId, out IClientHandlerBucket existing))
                return (ClientHandlerBucket<TMessage>)existing;

            ClientHandlerBucket<TMessage> bucket = new ClientHandlerBucket<TMessage>();
            clientHandlers.Add(messageId, bucket);
            return bucket;
        }

        ServerHandlerBucket<TMessage> GetOrCreateServerBucket<TMessage>(ushort messageId)
            where TMessage : struct, NetworkMessage
        {
            if (serverHandlers.TryGetValue(messageId, out IServerHandlerBucket existing))
                return (ServerHandlerBucket<TMessage>)existing;

            ServerHandlerBucket<TMessage> bucket = new ServerHandlerBucket<TMessage>();
            serverHandlers.Add(messageId, bucket);
            return bucket;
        }

        void RemoveClientHandler<TMessage>(Action<TMessage> handler, int channelId)
            where TMessage : struct, NetworkMessage
        {
            ushort messageId = NetworkMessageId<TMessage>.Id;
            if (!clientHandlers.TryGetValue(messageId, out IClientHandlerBucket existing))
                return;

            ClientHandlerBucket<TMessage> bucket = (ClientHandlerBucket<TMessage>)existing;
            bucket.Remove(handler);

            if (bucket.Count > 0)
                return;

            clientHandlers.Remove(messageId);
            SendClientSubscription(messageId, false, channelId);
        }

        void RemoveServerHandler<TMessage>(Action<NetworkConnectionToClient, TMessage> handler)
            where TMessage : struct, NetworkMessage
        {
            ushort messageId = NetworkMessageId<TMessage>.Id;
            if (!serverHandlers.TryGetValue(messageId, out IServerHandlerBucket existing))
                return;

            ServerHandlerBucket<TMessage> bucket = (ServerHandlerBucket<TMessage>)existing;
            bucket.Remove(handler);

            if (bucket.Count == 0)
                serverHandlers.Remove(messageId);
        }

        static byte[] Serialize<TMessage>(TMessage message)
            where TMessage : struct, NetworkMessage
        {
            using (NetworkWriterPooled writer = NetworkWriterPool.Get())
            {
                writer.Write(message);
                return writer.ToArray();
            }
        }

        static TMessage Deserialize<TMessage>(byte[] payload)
            where TMessage : struct, NetworkMessage
        {
            using (NetworkReaderPooled reader = NetworkReaderPool.Get(payload ?? Array.Empty<byte>()))
            {
                return reader.Read<TMessage>();
            }
        }

        interface IClientHandlerBucket
        {
            int Count { get; }
            void Invoke(byte[] payload);
        }

        sealed class ClientHandlerBucket<TMessage> : IClientHandlerBucket
            where TMessage : struct, NetworkMessage
        {
            readonly List<Action<TMessage>> handlers = new List<Action<TMessage>>();

            public int Count => handlers.Count;

            public void Add(Action<TMessage> handler)
            {
                handlers.Add(handler);
            }

            public void Remove(Action<TMessage> handler)
            {
                handlers.Remove(handler);
            }

            public void Invoke(byte[] payload)
            {
                TMessage message = Deserialize<TMessage>(payload);
                Action<TMessage>[] snapshot = handlers.ToArray();

                foreach (Action<TMessage> handler in snapshot)
                    handler.Invoke(message);
            }
        }

        interface IServerHandlerBucket
        {
            int Count { get; }
            void Invoke(NetworkConnectionToClient connection, byte[] payload);
        }

        sealed class ServerHandlerBucket<TMessage> : IServerHandlerBucket
            where TMessage : struct, NetworkMessage
        {
            readonly List<Action<NetworkConnectionToClient, TMessage>> handlers = new List<Action<NetworkConnectionToClient, TMessage>>();

            public int Count => handlers.Count;

            public void Add(Action<NetworkConnectionToClient, TMessage> handler)
            {
                handlers.Add(handler);
            }

            public void Remove(Action<NetworkConnectionToClient, TMessage> handler)
            {
                handlers.Remove(handler);
            }

            public void Invoke(NetworkConnectionToClient connection, byte[] payload)
            {
                TMessage message = Deserialize<TMessage>(payload);
                Action<NetworkConnectionToClient, TMessage>[] snapshot = handlers.ToArray();

                foreach (Action<NetworkConnectionToClient, TMessage> handler in snapshot)
                    handler.Invoke(connection, message);
            }
        }

        sealed class ClientSubscription<TMessage> : IDisposable
            where TMessage : struct, NetworkMessage
        {
            readonly MirrorNetworkMessagesService owner;
            readonly Action<TMessage> handler;
            readonly int channelId;
            bool isDisposed;

            public ClientSubscription(MirrorNetworkMessagesService owner, Action<TMessage> handler, int channelId)
            {
                this.owner = owner;
                this.handler = handler;
                this.channelId = channelId;
            }

            public void Dispose()
            {
                if (isDisposed)
                    return;

                isDisposed = true;
                owner.RemoveClientHandler(handler, channelId);
            }
        }

        sealed class ServerHandlerSubscription<TMessage> : IDisposable
            where TMessage : struct, NetworkMessage
        {
            readonly MirrorNetworkMessagesService owner;
            readonly Action<NetworkConnectionToClient, TMessage> handler;
            bool isDisposed;

            public ServerHandlerSubscription(MirrorNetworkMessagesService owner, Action<NetworkConnectionToClient, TMessage> handler)
            {
                this.owner = owner;
                this.handler = handler;
            }

            public void Dispose()
            {
                if (isDisposed)
                    return;

                isDisposed = true;
                owner.RemoveServerHandler(handler);
            }
        }
    }
}
