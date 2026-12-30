using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Steamworks;
using Steamworks.Data;
using Unity.Netcode;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Transporte de Netcode for GameObjects sobre Steam Networking Sockets (Relay P2P).
    /// Permite jugar Online con amigos de Steam sin abrir puertos del router ni exponer IP.
    /// </summary>
    public class SteamRelayTransport : NetworkTransport, ISocketManager, IConnectionManager
    {
        public ulong TargetHostSteamId { get; set; }
        public int VirtualPort { get; set; } = 0;

        public override ulong ServerClientId => 0;

        private struct QueuedEvent
        {
            public NetworkEvent Type;
            public ulong ClientId;
            public byte[] Payload;
            public float ReceiveTime;
        }

        private SocketManager _socketManager;
        private ConnectionManager _connectionManager;

        private readonly Queue<QueuedEvent> _eventQueue = new Queue<QueuedEvent>();
        private readonly Dictionary<uint, ulong> _connIdToClientId = new Dictionary<uint, ulong>();
        private readonly Dictionary<ulong, Connection> _clientIdToConn = new Dictionary<ulong, Connection>();
        private ulong _nextClientId = 1;
        private bool _isServer;
        private bool _isClient;
        private byte[] _sendScratch = new byte[4096];

        public override void Initialize(NetworkManager networkManager = null)
        {
            _eventQueue.Clear();
            _connIdToClientId.Clear();
            _clientIdToConn.Clear();
            _nextClientId = 1;
        }

        public override bool StartServer()
        {
            if (!SteamClient.IsValid)
            {
                Debug.LogError("[Kereke SteamTransport] SteamClient no inicializado. Asegúrate de tener Steam abierto.");
                return false;
            }

            try
            {
                SteamNetworkingUtils.InitRelayNetworkAccess();
                _socketManager = SteamNetworkingSockets.CreateRelaySocket(VirtualPort, this);
                _isServer = _socketManager != null;
                _isClient = false;
                return _isServer;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Kereke SteamTransport] Error al iniciar Relay Server: {ex.Message}");
                return false;
            }
        }

        public override bool StartClient()
        {
            if (!SteamClient.IsValid)
            {
                Debug.LogError("[Kereke SteamTransport] SteamClient no inicializado. Asegúrate de tener Steam abierto.");
                return false;
            }
            if (TargetHostSteamId == 0)
            {
                Debug.LogError("[Kereke SteamTransport] TargetHostSteamId no asignado.");
                return false;
            }

            try
            {
                SteamNetworkingUtils.InitRelayNetworkAccess();
                _connectionManager = SteamNetworkingSockets.ConnectRelay((SteamId)TargetHostSteamId, VirtualPort, this);
                _isClient = _connectionManager != null;
                _isServer = false;
                return _isClient;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Kereke SteamTransport] Error al conectar al Host de Steam: {ex.Message}");
                return false;
            }
        }

        protected override void OnEarlyUpdate()
        {
            if (_isServer && _socketManager != null)
            {
                _socketManager.Receive(64, true);
            }
            if (_isClient && _connectionManager != null)
            {
                _connectionManager.Receive(64, true);
            }
        }

        public override void Send(ulong clientId, ArraySegment<byte> payload, NetworkDelivery networkDelivery)
        {
            if (payload.Count <= 0) return;

            SendType sendType = ToSteamSendType(networkDelivery);
            byte[] data;
            int offset;
            if (payload.Array != null)
            {
                data = payload.Array;
                offset = payload.Offset;
            }
            else
            {
                if (_sendScratch.Length < payload.Count) _sendScratch = new byte[payload.Count];
                for (int i = 0; i < payload.Count; i++) _sendScratch[i] = payload[i];
                data = _sendScratch;
                offset = 0;
            }

            if (_isServer)
            {
                if (_clientIdToConn.TryGetValue(clientId, out Connection conn))
                {
                    conn.SendMessage(data, offset, payload.Count, sendType, 0);
                }
            }
            else if (_isClient && _connectionManager != null)
            {
                _connectionManager.Connection.SendMessage(data, offset, payload.Count, sendType, 0);
            }
        }

        public override NetworkEvent PollEvent(out ulong clientId, out ArraySegment<byte> payload, out float receiveTime)
        {
            if (_eventQueue.Count > 0)
            {
                var evt = _eventQueue.Dequeue();
                clientId = evt.ClientId;
                payload = evt.Payload != null ? new ArraySegment<byte>(evt.Payload) : default;
                receiveTime = evt.ReceiveTime;
                return evt.Type;
            }

            clientId = 0;
            payload = default;
            receiveTime = Time.realtimeSinceStartup;
            return NetworkEvent.Nothing;
        }

        public override void DisconnectRemoteClient(ulong clientId)
        {
            if (_clientIdToConn.TryGetValue(clientId, out Connection conn))
            {
                _connIdToClientId.Remove(conn.Id);
                _clientIdToConn.Remove(clientId);
                conn.Close(false, 0, "Disconnected by host");
            }
        }

        public override void DisconnectLocalClient()
        {
            if (_connectionManager != null)
            {
                _connectionManager.Close(false, 0, "Client disconnected");
                _connectionManager = null;
            }
            _isClient = false;
        }

        public override ulong GetCurrentRtt(ulong clientId)
        {
            if (_isServer && _clientIdToConn.TryGetValue(clientId, out Connection sConn))
            {
                return (ulong)Mathf.Max(0, sConn.QuickStatus().Ping);
            }
            if (_isClient && _connectionManager != null)
            {
                return (ulong)Mathf.Max(0, _connectionManager.Connection.QuickStatus().Ping);
            }
            return 0;
        }

        public override void Shutdown()
        {
            foreach (var kv in _clientIdToConn)
            {
                try { kv.Value.Close(false, 0, "Shutdown"); } catch { }
            }
            _clientIdToConn.Clear();
            _connIdToClientId.Clear();

            if (_socketManager != null)
            {
                try { _socketManager.Close(); } catch { }
                _socketManager = null;
            }
            if (_connectionManager != null)
            {
                try { _connectionManager.Close(false, 0, "Shutdown"); } catch { }
                _connectionManager = null;
            }
            _isServer = false;
            _isClient = false;
            _eventQueue.Clear();
        }

        private static SendType ToSteamSendType(NetworkDelivery delivery)
        {
            switch (delivery)
            {
                case NetworkDelivery.Reliable:
                case NetworkDelivery.ReliableSequenced:
                case NetworkDelivery.ReliableFragmentedSequenced:
                    return SendType.Reliable;
                default:
                    return SendType.Unreliable | SendType.NoNagle;
            }
        }

        // --- ISocketManager (Host) ---
        void ISocketManager.OnConnecting(Connection connection, ConnectionInfo info)
        {
            connection.Accept();
        }

        void ISocketManager.OnConnected(Connection connection, ConnectionInfo info)
        {
            ulong clientId = _nextClientId++;
            _connIdToClientId[connection.Id] = clientId;
            _clientIdToConn[clientId] = connection;
            _eventQueue.Enqueue(new QueuedEvent
            {
                Type = NetworkEvent.Connect,
                ClientId = clientId,
                Payload = null,
                ReceiveTime = Time.realtimeSinceStartup
            });
        }

        void ISocketManager.OnDisconnected(Connection connection, ConnectionInfo info)
        {
            if (_connIdToClientId.TryGetValue(connection.Id, out ulong clientId))
            {
                _connIdToClientId.Remove(connection.Id);
                _clientIdToConn.Remove(clientId);
                _eventQueue.Enqueue(new QueuedEvent
                {
                    Type = NetworkEvent.Disconnect,
                    ClientId = clientId,
                    Payload = null,
                    ReceiveTime = Time.realtimeSinceStartup
                });
            }
        }

        void ISocketManager.OnMessage(Connection connection, NetIdentity identity, IntPtr data, int size, long messageNum, long recvTime, int channel)
        {
            if (size <= 0) return;
            if (!_connIdToClientId.TryGetValue(connection.Id, out ulong clientId)) return;

            byte[] copy = new byte[size];
            Marshal.Copy(data, copy, 0, size);
            _eventQueue.Enqueue(new QueuedEvent
            {
                Type = NetworkEvent.Data,
                ClientId = clientId,
                Payload = copy,
                ReceiveTime = Time.realtimeSinceStartup
            });
        }

        // --- IConnectionManager (Client) ---
        void IConnectionManager.OnConnecting(ConnectionInfo info) { }

        void IConnectionManager.OnConnected(ConnectionInfo info)
        {
            _eventQueue.Enqueue(new QueuedEvent
            {
                Type = NetworkEvent.Connect,
                ClientId = ServerClientId,
                Payload = null,
                ReceiveTime = Time.realtimeSinceStartup
            });
        }

        void IConnectionManager.OnDisconnected(ConnectionInfo info)
        {
            _eventQueue.Enqueue(new QueuedEvent
            {
                Type = NetworkEvent.Disconnect,
                ClientId = ServerClientId,
                Payload = null,
                ReceiveTime = Time.realtimeSinceStartup
            });
        }

        void IConnectionManager.OnMessage(IntPtr data, int size, long messageNum, long recvTime, int channel)
        {
            if (size <= 0) return;
            byte[] copy = new byte[size];
            Marshal.Copy(data, copy, 0, size);
            _eventQueue.Enqueue(new QueuedEvent
            {
                Type = NetworkEvent.Data,
                ClientId = ServerClientId,
                Payload = copy,
                ReceiveTime = Time.realtimeSinceStartup
            });
        }
    }
}

// netcode-sync
