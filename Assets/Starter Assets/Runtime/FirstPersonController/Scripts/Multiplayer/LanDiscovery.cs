using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace StarterAssets
{
    public struct LanServerInfo
    {
        public string IpAddress;
        public ushort Port;
        public string HostName;
        public string MapName;
        public int PlayerCount;
        public int MaxPlayers;
        public string Difficulty;
        public float LastSeenTime;
    }

    /// <summary>
    /// Descubrimiento automático UDP en red local (LAN) para encontrar partidas sin escribir la IP manualmente.
    /// </summary>
    public class LanDiscovery : MonoBehaviour
    {
        public const int DiscoveryPort = 47777;
        private const string MagicHeader = "KEREKE_LAN_V1";

        private UdpClient _broadcaster;
        private UdpClient _listener;
        private bool _isBroadcasting;
        private bool _isListening;
        private float _nextBroadcastTime;

        private string _hostName = "Host";
        private string _mapName = "de_dust2";
        private ushort _gamePort = 7777;
        private int _playerCount = 1;
        private int _maxPlayers = 10;
        private string _difficulty = "Normal";

        private readonly ConcurrentQueue<LanServerInfo> _incoming = new ConcurrentQueue<LanServerInfo>();
        private readonly List<LanServerInfo> _servers = new List<LanServerInfo>();
        public IReadOnlyList<LanServerInfo> DiscoveredServers => _servers;
        public event Action OnServersChanged;

        public void StartBroadcasting(string hostName, string mapName, ushort gamePort, int playerCount, int maxPlayers, string difficulty)
        {
            StopAll();
            _hostName = string.IsNullOrWhiteSpace(hostName) ? "Jugador" : hostName.Replace("|", "");
            _mapName = (mapName ?? "de_dust2").Replace("|", "");
            _gamePort = gamePort;
            _playerCount = Mathf.Max(1, playerCount);
            _maxPlayers = Mathf.Max(2, maxPlayers);
            _difficulty = (difficulty ?? "Normal").Replace("|", "");

            try
            {
                _broadcaster = new UdpClient();
                _broadcaster.EnableBroadcast = true;
                _isBroadcasting = true;
                _nextBroadcastTime = 0f;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Kereke LAN] No se pudo iniciar difusión UDP: {ex.Message}");
                _isBroadcasting = false;
            }
        }

        public void UpdateBroadcastMetadata(string mapName, int playerCount, int maxPlayers, string difficulty)
        {
            _mapName = (mapName ?? _mapName).Replace("|", "");
            _playerCount = Mathf.Max(1, playerCount);
            _maxPlayers = Mathf.Max(2, maxPlayers);
            _difficulty = (difficulty ?? _difficulty).Replace("|", "");
        }

        public void StartListening()
        {
            if (_isListening) return;
            StopAll();

            try
            {
                _listener = new UdpClient();
                _listener.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _listener.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
                _listener.EnableBroadcast = true;
                _isListening = true;
                _listener.BeginReceive(OnUdpReceive, null);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Kereke LAN] No se pudo escuchar en puerto {DiscoveryPort}: {ex.Message}");
                _isListening = false;
            }
        }

        private void OnUdpReceive(IAsyncResult ar)
        {
            if (!_isListening || _listener == null) return;
            try
            {
                IPEndPoint remoteEp = new IPEndPoint(IPAddress.Any, 0);
                byte[] bytes = _listener.EndReceive(ar, ref remoteEp);
                string msg = Encoding.UTF8.GetString(bytes);
                string[] parts = msg.Split('|');
                if (parts.Length >= 7 && parts[0] == MagicHeader)
                {
                    if (ushort.TryParse(parts[3], out ushort gPort) &&
                        int.TryParse(parts[4], out int pCount) &&
                        int.TryParse(parts[5], out int maxP))
                    {
                        _incoming.Enqueue(new LanServerInfo
                        {
                            IpAddress = remoteEp.Address.ToString(),
                            HostName = parts[1],
                            MapName = parts[2],
                            Port = gPort,
                            PlayerCount = pCount,
                            MaxPlayers = maxP,
                            Difficulty = parts[6],
                            LastSeenTime = 0f
                        });
                    }
                }
            }
            catch { }
            finally
            {
                if (_isListening && _listener != null)
                {
                    try { _listener.BeginReceive(OnUdpReceive, null); } catch { }
                }
            }
        }

        private void Update()
        {
            if (_isBroadcasting && _broadcaster != null && Time.realtimeSinceStartup >= _nextBroadcastTime)
            {
                _nextBroadcastTime = Time.realtimeSinceStartup + 0.85f;
                string payload = $"{MagicHeader}|{_hostName}|{_mapName}|{_gamePort}|{_playerCount}|{_maxPlayers}|{_difficulty}";
                byte[] data = Encoding.UTF8.GetBytes(payload);
                try
                {
                    _broadcaster.Send(data, data.Length, new IPEndPoint(IPAddress.Broadcast, DiscoveryPort));
                }
                catch { }
            }

            if (_isListening)
            {
                bool changed = false;
                float now = Time.realtimeSinceStartup;
                while (_incoming.TryDequeue(out LanServerInfo info))
                {
                    info.LastSeenTime = now;
                    int idx = _servers.FindIndex(s => s.IpAddress == info.IpAddress && s.Port == info.Port);
                    if (idx >= 0) _servers[idx] = info;
                    else
                    {
                        _servers.Add(info);
                        changed = true;
                    }
                }

                for (int i = _servers.Count - 1; i >= 0; i--)
                {
                    if (now - _servers[i].LastSeenTime > 4.0f)
                    {
                        _servers.RemoveAt(i);
                        changed = true;
                    }
                }

                if (changed)
                {
                    OnServersChanged?.Invoke();
                }
            }
        }

        public void StopAll()
        {
            _isBroadcasting = false;
            _isListening = false;
            if (_broadcaster != null)
            {
                try { _broadcaster.Close(); } catch { }
                _broadcaster = null;
            }
            if (_listener != null)
            {
                try { _listener.Close(); } catch { }
                _listener = null;
            }
            while (_incoming.TryDequeue(out _)) { }
            _servers.Clear();
        }

        private void OnDestroy()
        {
            StopAll();
        }
    }
}

// netcode-sync
