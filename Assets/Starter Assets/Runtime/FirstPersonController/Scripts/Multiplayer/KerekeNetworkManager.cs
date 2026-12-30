using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Steamworks;
using Steamworks.Data;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace StarterAssets
{
    public enum NetworkSessionMode
    {
        OfflineSolo,
        LanHost,
        LanClient,
        SteamHost,
        SteamClient
    }

    public struct SteamLobbySummary
    {
        public Lobby Lobby;
        public string HostName;
        public string MapName;
        public int MemberCount;
        public int MaxMembers;
        public string Difficulty;
    }

    /// <summary>
    /// Coordina partidas Online (Steam Lobby + Steam Relay) y Locales (LAN UnityTransport + Descubrimiento UDP).
    /// </summary>
    public class KerekeNetworkManager : MonoBehaviour
    {
        public static KerekeNetworkManager Instance { get; private set; }

        public const uint SteamTestAppId = 480; // Spacewar AppID para pruebas gratis en Steam
        public const ushort DefaultLanPort = 7777;
        private const string SteamLobbyVersionKey = "kereke_v";
        private const string SteamLobbyVersionVal = "1";

        public NetworkSessionMode SessionMode { get; private set; } = NetworkSessionMode.OfflineSolo;
        public bool IsMultiplayer => SessionMode != NetworkSessionMode.OfflineSolo && _netManager != null && (_netManager.IsServer || _netManager.IsClient);
        public bool IsHostSession => SessionMode == NetworkSessionMode.LanHost || SessionMode == NetworkSessionMode.SteamHost;
        public bool IsClientOnly => SessionMode == NetworkSessionMode.LanClient || SessionMode == NetworkSessionMode.SteamClient;

        public bool IsSteamInitialized { get; private set; }
        public string SteamStatusText { get; private set; } = "Steam no iniciado";
        public string NetworkStatusMessage { get; private set; } = string.Empty;
        public string LocalSteamName => IsSteamInitialized ? SteamClient.Name : GameMenuUI.GetSavedPlayerName();

        public Lobby? CurrentSteamLobby { get; private set; }
        public readonly List<SteamLobbySummary> FoundSteamLobbies = new List<SteamLobbySummary>();

        public LanDiscovery LanDiscovery { get; private set; }

        // Configuración elegida para la partida de red
        public string PendingMapName { get; set; } = "de_dust2";
        public int PendingPlayersPerTeam { get; set; } = 3;
        public BotDifficulty PendingDifficulty { get; set; } = BotDifficulty.Normal;
        public PlayerTeam PendingHostTeam { get; set; } = PlayerTeam.Terrorist;

        private NetworkManager _netManager;
        private UnityTransport _unityTransport;
        private SteamRelayTransport _steamTransport;
        private GameObject _matchStatePrefab;
        private GameObject _playerAvatarPrefab;
        private GameObject _botAvatarPrefab;
        private NetworkMatchState _activeMatchState;

        public event Action OnNetworkStateChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            LanDiscovery = gameObject.AddComponent<LanDiscovery>();
            EnsureSteamInitialized();
            EnsureNetcodeSetup();
        }

        private void Start()
        {
            if (IsSteamInitialized)
            {
                SteamFriends.OnGameLobbyJoinRequested += HandleSteamInviteJoinRequested;
                TryJoinLobbyFromCommandLineArgs();
            }
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [DllImport("user32.dll")]
        private static extern bool AllowSetForegroundWindow(int dwProcessId);
#endif

        private void OnDestroy()
        {
            ShutdownNetworkSession(false);
            if (_netManager != null && _netManager.gameObject != null && _netManager.gameObject != gameObject)
            {
                Destroy(_netManager.gameObject);
                _netManager = null;
            }
            if (IsSteamInitialized)
            {
                SteamFriends.OnGameLobbyJoinRequested -= HandleSteamInviteJoinRequested;
                try { CurrentSteamLobby?.Leave(); } catch { }
                try { SteamClient.Shutdown(); } catch { }
                IsSteamInitialized = false;
            }
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (IsSteamInitialized)
            {
                try { SteamClient.RunCallbacks(); } catch { }
            }
        }

        public bool EnsureSteamInitialized()
        {
            if (IsSteamInitialized && SteamClient.IsValid) return true;

            try
            {
                SteamClient.Init(SteamTestAppId, false);
                IsSteamInitialized = SteamClient.IsValid;
                if (IsSteamInitialized)
                {
                    try { SteamNetworkingUtils.InitRelayNetworkAccess(); } catch { }
                }
                SteamStatusText = IsSteamInitialized
                    ? $"Steam conectado: {SteamClient.Name}"
                    : "Steam no disponible";
            }
            catch (Exception ex)
            {
                IsSteamInitialized = false;
                SteamStatusText = $"Steam desconectado: {ex.Message}";
            }
            return IsSteamInitialized;
        }

        private void EnsureNetcodeSetup()
        {
            _netManager = FindAnyObjectByType<NetworkManager>();
            if (_netManager == null)
            {
                // NetworkManager DEBE ser GameObject raíz (nunca hijo de MatchManager) y configurarse antes de OnEnable
                var go = new GameObject("Kereke_NGO_NetworkManager");
                go.SetActive(false);
                _netManager = go.AddComponent<NetworkManager>();
                _unityTransport = go.AddComponent<UnityTransport>();
                _steamTransport = go.AddComponent<SteamRelayTransport>();

                _matchStatePrefab = Resources.Load<GameObject>("Network/NetworkMatchState");
                _playerAvatarPrefab = Resources.Load<GameObject>("Network/NetworkPlayerAvatar");
                _botAvatarPrefab = Resources.Load<GameObject>("Network/NetworkBotAvatar");

                _netManager.NetworkConfig = new NetworkConfig
                {
                    EnableSceneManagement = false,
                    ForceSamePrefabs = true,
                    TickRate = 60,
                    NetworkTransport = _unityTransport
                };

                if (_playerAvatarPrefab != null)
                {
                    _netManager.NetworkConfig.PlayerPrefab = _playerAvatarPrefab;
                    TryAddNetworkPrefab(_playerAvatarPrefab);
                }
                if (_matchStatePrefab != null)
                {
                    TryAddNetworkPrefab(_matchStatePrefab);
                }
                if (_botAvatarPrefab != null)
                {
                    TryAddNetworkPrefab(_botAvatarPrefab);
                }

                go.SetActive(true);
            }
            else
            {
                if (_netManager.transform.parent != null)
                {
                    _netManager.transform.SetParent(null, true);
                }
                _unityTransport = _netManager.GetComponent<UnityTransport>();
                if (_unityTransport == null) _unityTransport = _netManager.gameObject.AddComponent<UnityTransport>();

                _steamTransport = _netManager.GetComponent<SteamRelayTransport>();
                if (_steamTransport == null) _steamTransport = _netManager.gameObject.AddComponent<SteamRelayTransport>();

                _matchStatePrefab = Resources.Load<GameObject>("Network/NetworkMatchState");
                _playerAvatarPrefab = Resources.Load<GameObject>("Network/NetworkPlayerAvatar");
                _botAvatarPrefab = Resources.Load<GameObject>("Network/NetworkBotAvatar");

                if (_netManager.NetworkConfig == null)
                {
                    _netManager.NetworkConfig = new NetworkConfig();
                }
                _netManager.NetworkConfig.EnableSceneManagement = false;
                _netManager.NetworkConfig.ForceSamePrefabs = true;
                _netManager.NetworkConfig.TickRate = 60;
                if (_netManager.NetworkConfig.NetworkTransport == null)
                {
                    _netManager.NetworkConfig.NetworkTransport = _unityTransport;
                }

                if (_playerAvatarPrefab != null)
                {
                    _netManager.NetworkConfig.PlayerPrefab = _playerAvatarPrefab;
                    TryAddNetworkPrefab(_playerAvatarPrefab);
                }
                if (_matchStatePrefab != null)
                {
                    TryAddNetworkPrefab(_matchStatePrefab);
                }
                if (_botAvatarPrefab != null)
                {
                    TryAddNetworkPrefab(_botAvatarPrefab);
                }
            }

            _netManager.OnServerStarted -= HandleServerStarted;
            _netManager.OnServerStarted += HandleServerStarted;
            _netManager.OnClientConnectedCallback -= HandleClientConnected;
            _netManager.OnClientConnectedCallback += HandleClientConnected;
            _netManager.OnClientDisconnectCallback -= HandleClientDisconnected;
            _netManager.OnClientDisconnectCallback += HandleClientDisconnected;
        }

        private void TryAddNetworkPrefab(GameObject prefab)
        {
            if (prefab == null || _netManager == null || _netManager.NetworkConfig == null) return;
            var list = _netManager.NetworkConfig.Prefabs.Prefabs;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].Prefab == prefab) return;
            }
            _netManager.AddNetworkPrefab(prefab);
        }

        // ==========================================
        // LOCAL (LAN)
        // ==========================================
        public bool StartLanHost(string mapName, PlayerTeam hostTeam, int playersPerTeam, BotDifficulty diff, ushort port = DefaultLanPort)
        {
            if (SessionMode == NetworkSessionMode.LanHost && _netManager != null && _netManager.IsHost)
            {
                UpdateHostLobbyMetadata(mapName, playersPerTeam, diff);
                NetworkStatusMessage = $"Sala LAN activa en puerto {port}";
                OnNetworkStateChanged?.Invoke();
                return true;
            }

            ShutdownNetworkSession(false);
            EnsureNetcodeSetup();

            if (_playerAvatarPrefab == null || _matchStatePrefab == null)
            {
                NetworkStatusMessage = "Faltan prefabs de red en Resources/Network";
                OnNetworkStateChanged?.Invoke();
                return false;
            }

            PendingMapName = mapName;
            PendingHostTeam = hostTeam;
            PendingPlayersPerTeam = Mathf.Clamp(playersPerTeam, 1, 12);
            PendingDifficulty = diff;

            _netManager.NetworkConfig.NetworkTransport = _unityTransport;
            _unityTransport.SetConnectionData("0.0.0.0", port, "0.0.0.0");

            SessionMode = NetworkSessionMode.LanHost;
            bool ok = _netManager.StartHost();
            if (!ok)
            {
                SessionMode = NetworkSessionMode.OfflineSolo;
                NetworkStatusMessage = $"Error al abrir puerto LAN {port}";
                OnNetworkStateChanged?.Invoke();
                return false;
            }

            LanDiscovery.StartBroadcasting(
                GameMenuUI.GetSavedPlayerName(),
                PendingMapName,
                port,
                1,
                PendingPlayersPerTeam * 2,
                PendingDifficulty.ToString());

            string localIp = GetLocalLanIPv4();
            NetworkStatusMessage = $"Sala LAN abierta {localIp}:{port} — Pulsa INICIAR PARTIDA";
            OnNetworkStateChanged?.Invoke();
            return true;
        }

        public static string GetLocalLanIPv4()
        {
            try
            {
                var host = System.Net.Dns.GetHostEntry(System.Net.Dns.GetHostName());
                for (int i = 0; i < host.AddressList.Length; i++)
                {
                    var addr = host.AddressList[i];
                    if (addr.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !System.Net.IPAddress.IsLoopback(addr))
                    {
                        return addr.ToString();
                    }
                }
            }
            catch { }
            return "127.0.0.1";
        }

        public bool JoinLanMatch(string ipAddress, ushort port = DefaultLanPort)
        {
            if (string.IsNullOrWhiteSpace(ipAddress)) ipAddress = "127.0.0.1";
            ShutdownNetworkSession(false);
            EnsureNetcodeSetup();

            LanDiscovery.StopAll();
            _netManager.NetworkConfig.NetworkTransport = _unityTransport;
            _unityTransport.SetConnectionData(ipAddress.Trim(), port);

            SessionMode = NetworkSessionMode.LanClient;
            bool ok = _netManager.StartClient();
            if (!ok)
            {
                SessionMode = NetworkSessionMode.OfflineSolo;
                NetworkStatusMessage = $"No se pudo conectar a {ipAddress}:{port}";
                OnNetworkStateChanged?.Invoke();
                return false;
            }

            NetworkStatusMessage = $"Conectando a LAN {ipAddress}:{port}...";
            OnNetworkStateChanged?.Invoke();
            return true;
        }

        // ==========================================
        // ONLINE (STEAM)
        // ==========================================
        public async Task<bool> CreateSteamLobbyAndHostAsync(string mapName, PlayerTeam hostTeam, int playersPerTeam, BotDifficulty diff)
        {
            if (!EnsureSteamInitialized())
            {
                NetworkStatusMessage = SteamStatusText;
                OnNetworkStateChanged?.Invoke();
                return false;
            }

            ShutdownNetworkSession(false);
            EnsureNetcodeSetup();

            if (_playerAvatarPrefab == null || _matchStatePrefab == null)
            {
                NetworkStatusMessage = "Faltan prefabs de red en Resources/Network";
                OnNetworkStateChanged?.Invoke();
                return false;
            }

            PendingMapName = mapName;
            PendingHostTeam = hostTeam;
            PendingPlayersPerTeam = Mathf.Clamp(playersPerTeam, 1, 12);
            PendingDifficulty = diff;

            NetworkStatusMessage = "Creando sala en Steam...";
            OnNetworkStateChanged?.Invoke();

            int maxMembers = Mathf.Clamp(PendingPlayersPerTeam * 2, 2, 24);
            Lobby? created = await SteamMatchmaking.CreateLobbyAsync(maxMembers);
            if (!created.HasValue)
            {
                NetworkStatusMessage = "No se pudo crear el Lobby en Steam";
                OnNetworkStateChanged?.Invoke();
                return false;
            }

            Lobby lobby = created.Value;
            lobby.SetPublic();
            lobby.SetJoinable(true);
            lobby.SetData(SteamLobbyVersionKey, SteamLobbyVersionVal);
            lobby.SetData("host_name", LocalSteamName);
            lobby.SetData("host_steam_id", SteamClient.SteamId.Value.ToString());
            lobby.SetData("map", PendingMapName);
            lobby.SetData("diff", PendingDifficulty.ToString());
            CurrentSteamLobby = lobby;
            try
            {
                SteamFriends.SetRichPresence("connect", $"+connect_lobby {lobby.Id}");
                SteamFriends.SetRichPresence("steam_display", "#Status_InLobby");
            }
            catch { }

            _netManager.NetworkConfig.NetworkTransport = _steamTransport;
            _steamTransport.TargetHostSteamId = 0;

            SessionMode = NetworkSessionMode.SteamHost;
            bool ok = _netManager.StartHost();
            if (!ok)
            {
                try { lobby.Leave(); } catch { }
                CurrentSteamLobby = null;
                SessionMode = NetworkSessionMode.OfflineSolo;
                NetworkStatusMessage = "Error iniciando Steam Relay Host";
                OnNetworkStateChanged?.Invoke();
                return false;
            }

            NetworkStatusMessage = $"Sala Steam de {LocalSteamName} abierta — Invita amigos o pulsa INICIAR PARTIDA";
            OnNetworkStateChanged?.Invoke();
            return true;
        }

        public async Task RefreshSteamLobbiesAsync()
        {
            FoundSteamLobbies.Clear();
            if (!EnsureSteamInitialized())
            {
                NetworkStatusMessage = SteamStatusText;
                OnNetworkStateChanged?.Invoke();
                return;
            }

            NetworkStatusMessage = "Buscando salas de Steam...";
            OnNetworkStateChanged?.Invoke();

            Lobby[] list = await SteamMatchmaking.LobbyList
                .WithKeyValue(SteamLobbyVersionKey, SteamLobbyVersionVal)
                .WithMaxResults(20)
                .RequestAsync();

            FoundSteamLobbies.Clear();
            if (list != null)
            {
                for (int i = 0; i < list.Length; i++)
                {
                    Lobby lb = list[i];
                    FoundSteamLobbies.Add(new SteamLobbySummary
                    {
                        Lobby = lb,
                        HostName = string.IsNullOrEmpty(lb.GetData("host_name")) ? lb.Owner.Name : lb.GetData("host_name"),
                        MapName = string.IsNullOrEmpty(lb.GetData("map")) ? "de_dust2" : lb.GetData("map"),
                        MemberCount = lb.MemberCount,
                        MaxMembers = lb.MaxMembers,
                        Difficulty = string.IsNullOrEmpty(lb.GetData("diff")) ? "Normal" : lb.GetData("diff")
                    });
                }
            }

            NetworkStatusMessage = $"Salas Steam encontradas: {FoundSteamLobbies.Count}";
            OnNetworkStateChanged?.Invoke();
        }

        public Task<bool> JoinSteamLobbyAsync(Lobby lobby) => JoinSteamLobbyAsync(lobby, 0);

        public async Task<bool> JoinSteamLobbyAsync(Lobby lobby, ulong fallbackHostSteamId)
        {
            if (!EnsureSteamInitialized())
            {
                NetworkStatusMessage = SteamStatusText;
                OnNetworkStateChanged?.Invoke();
                return false;
            }

            ShutdownNetworkSession(false);
            EnsureNetcodeSetup();

            NetworkStatusMessage = "Uniéndose a sala de Steam...";
            OnNetworkStateChanged?.Invoke();

            Lobby targetLobby = lobby;
            Lobby? joined = await SteamMatchmaking.JoinLobbyAsync(lobby.Id);
            if (joined.HasValue)
            {
                targetLobby = joined.Value;
            }
            else
            {
                RoomEnter res = await lobby.Join();
                if (res != RoomEnter.Success)
                {
                    NetworkStatusMessage = $"No se pudo entrar al lobby de Steam ({res})";
                    OnNetworkStateChanged?.Invoke();
                    return false;
                }
            }

            CurrentSteamLobby = targetLobby;
            try { SteamNetworkingUtils.InitRelayNetworkAccess(); } catch { }

            ulong ownerId = ResolveLobbyHostSteamId(targetLobby, fallbackHostSteamId);
            for (int attempt = 0; attempt < 8 && ownerId == 0; attempt++)
            {
                await Task.Delay(200);
                ownerId = ResolveLobbyHostSteamId(targetLobby, fallbackHostSteamId);
            }

            if (ownerId == 0)
            {
                try { targetLobby.Leave(); } catch { }
                CurrentSteamLobby = null;
                NetworkStatusMessage = "El host del lobby no está disponible";
                OnNetworkStateChanged?.Invoke();
                return false;
            }

            _netManager.NetworkConfig.NetworkTransport = _steamTransport;
            _steamTransport.TargetHostSteamId = ownerId;

            SessionMode = NetworkSessionMode.SteamClient;
            bool ok = _netManager.StartClient();
            if (!ok)
            {
                try { targetLobby.Leave(); } catch { }
                CurrentSteamLobby = null;
                SessionMode = NetworkSessionMode.OfflineSolo;
                NetworkStatusMessage = "Fallo al conectar por Steam Relay";
                OnNetworkStateChanged?.Invoke();
                return false;
            }

            try
            {
                SteamFriends.SetRichPresence("connect", $"+connect_lobby {targetLobby.Id}");
            }
            catch { }

            string hostLabel = targetLobby.GetData("host_name");
            if (string.IsNullOrEmpty(hostLabel)) hostLabel = targetLobby.Owner.Name;
            if (string.IsNullOrEmpty(hostLabel)) hostLabel = "Host";
            NetworkStatusMessage = $"Conectando a {hostLabel} por Steam...";
            GameMenuUI.Instance?.NotifySteamLobbyMode();
            OnNetworkStateChanged?.Invoke();
            return true;
        }

        private static ulong ResolveLobbyHostSteamId(Lobby lobby, ulong fallbackHostSteamId)
        {
            if (lobby.Owner.Id.Value != 0) return lobby.Owner.Id.Value;
            string rawId = lobby.GetData("host_steam_id");
            if (!string.IsNullOrEmpty(rawId) && ulong.TryParse(rawId, out ulong parsed) && parsed != 0)
            {
                return parsed;
            }
            return fallbackHostSteamId;
        }

        public async Task OpenSteamInviteOverlayOrCreateAsync(string mapName, PlayerTeam hostTeam, int playersPerTeam, BotDifficulty diff)
        {
            if (!EnsureSteamInitialized())
            {
                NetworkStatusMessage = SteamStatusText;
                OnNetworkStateChanged?.Invoke();
                return;
            }

            if (!CurrentSteamLobby.HasValue)
            {
                bool created = await CreateSteamLobbyAndHostAsync(mapName, hostTeam, playersPerTeam, diff);
                if (!created || !CurrentSteamLobby.HasValue) return;
            }

            OpenSteamInviteFriends();
        }

        public void OpenSteamInviteFriends()
        {
            if (!IsSteamInitialized || !CurrentSteamLobby.HasValue) return;
            try
            {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                AllowSetForegroundWindow(-1);
#endif
                SteamFriends.OpenGameInviteOverlay(CurrentSteamLobby.Value.Id);
                NetworkStatusMessage = SteamUtils.IsOverlayEnabled
                    ? "Overlay de Steam abierto para invitar amigos"
                    : "Overlay de Steam invocado (si no aparece, inicia Kereke desde Steam o habilita el Overlay en Steam)";
                OnNetworkStateChanged?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Kereke Steam] No se pudo abrir overlay de invitación: {ex.Message}");
            }
        }

        private async void TryJoinLobbyFromCommandLineArgs()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (args == null || args.Length == 0) return;

            ulong lobbyId = 0;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "+connect_lobby", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    ulong.TryParse(args[i + 1], out lobbyId);
                    break;
                }
                if (args[i] != null && args[i].StartsWith("steam://joinlobby/", StringComparison.OrdinalIgnoreCase))
                {
                    string[] parts = args[i].Split('/');
                    if (parts.Length >= 5)
                    {
                        ulong.TryParse(parts[4], out lobbyId);
                        break;
                    }
                }
            }

            if (lobbyId == 0) return;
            await Task.Delay(350);
            bool joined = await JoinSteamLobbyAsync(new Lobby(lobbyId), 0);
            if (joined && (MatchRoundManager.Instance == null || !MatchRoundManager.Instance.IsMatchStarted))
            {
                GameMenuUI.Instance?.NotifySteamLobbyMode();
                GameMenuUI.Instance?.SetScreen(MenuScreen.Lobby);
            }
        }

        private async void HandleSteamInviteJoinRequested(Lobby lobby, SteamId friendId)
        {
            bool joined = await JoinSteamLobbyAsync(lobby, friendId.Value);
            if (joined && (MatchRoundManager.Instance == null || !MatchRoundManager.Instance.IsMatchStarted))
            {
                GameMenuUI.Instance?.NotifySteamLobbyMode();
                GameMenuUI.Instance?.SetScreen(MenuScreen.Lobby);
            }
        }

        public void UpdateHostLobbyMetadata(string mapName, int playersPerTeam, BotDifficulty diff)
        {
            PendingMapName = mapName;
            PendingPlayersPerTeam = Mathf.Clamp(playersPerTeam, 1, 12);
            PendingDifficulty = diff;

            if (IsHostSession && _activeMatchState != null && _activeMatchState.IsSpawned)
            {
                _activeMatchState.SetLobbyConfig(mapName, PendingPlayersPerTeam, PendingDifficulty);
            }

            if (SessionMode == NetworkSessionMode.LanHost)
            {
                int connected = _netManager != null ? _netManager.ConnectedClientsIds.Count : 1;
                LanDiscovery.UpdateBroadcastMetadata(mapName, connected, PendingPlayersPerTeam * 2, diff.ToString());
            }
            else if (SessionMode == NetworkSessionMode.SteamHost && CurrentSteamLobby.HasValue)
            {
                var lb = CurrentSteamLobby.Value;
                lb.SetData("map", mapName);
                lb.SetData("diff", diff.ToString());
            }
        }

        public void ShutdownNetworkSession(bool notify = true)
        {
            LanDiscovery?.StopAll();

            if (CurrentSteamLobby.HasValue)
            {
                try { CurrentSteamLobby.Value.Leave(); } catch { }
                CurrentSteamLobby = null;
            }

            if (_activeMatchState != null && _activeMatchState.IsSpawned && _netManager != null && _netManager.IsServer)
            {
                _activeMatchState.NetworkObject.Despawn(true);
                _activeMatchState = null;
            }

            if (_netManager != null && (_netManager.IsListening || _netManager.IsServer || _netManager.IsClient))
            {
                _netManager.Shutdown();
            }

            SessionMode = NetworkSessionMode.OfflineSolo;
            if (notify)
            {
                NetworkStatusMessage = string.Empty;
                OnNetworkStateChanged?.Invoke();
            }
        }

        private void HandleServerStarted()
        {
            if (_netManager == null || !_netManager.IsServer) return;
            if (_activeMatchState == null && _matchStatePrefab != null)
            {
                var go = Instantiate(_matchStatePrefab);
                var netObj = go.GetComponent<NetworkObject>();
                netObj.Spawn(true);
                _activeMatchState = go.GetComponent<NetworkMatchState>();
                _activeMatchState.SetLobbyConfig(PendingMapName, PendingPlayersPerTeam, PendingDifficulty);
            }
            OnNetworkStateChanged?.Invoke();
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (SessionMode == NetworkSessionMode.LanHost && _netManager != null)
            {
                LanDiscovery.UpdateBroadcastMetadata(PendingMapName, _netManager.ConnectedClientsIds.Count, PendingPlayersPerTeam * 2, PendingDifficulty.ToString());
            }
            if (IsHostSession && _netManager != null && clientId != _netManager.LocalClientId &&
                MatchRoundManager.Instance != null && MatchRoundManager.Instance.IsMatchStarted)
            {
                StartCoroutine(SyncLateJoiningClientRoutine(clientId));
            }
            if (!IsHostSession && _netManager != null && clientId == _netManager.LocalClientId)
            {
                NetworkStatusMessage = "Conectado a la sala. Esperando que el Host inicie...";
            }
            OnNetworkStateChanged?.Invoke();
        }

        private IEnumerator SyncLateJoiningClientRoutine(ulong clientId)
        {
            float deadline = Time.realtimeSinceStartup + 4f;
            NetworkPlayerAvatar joinedAvatar = null;
            while (Time.realtimeSinceStartup < deadline)
            {
                for (int i = 0; i < NetworkPlayerAvatar.ActiveAvatars.Count; i++)
                {
                    var av = NetworkPlayerAvatar.ActiveAvatars[i];
                    if (av != null && av.IsSpawned && av.OwnerClientId == clientId)
                    {
                        joinedAvatar = av;
                        break;
                    }
                }
                if (joinedAvatar != null) break;
                yield return new WaitForSecondsRealtime(0.1f);
            }

            if (joinedAvatar != null && MatchRoundManager.Instance != null && MatchRoundManager.Instance.IsMatchStarted)
            {
                MatchRoundManager.Instance.SpawnLateJoiningNetworkPlayer(joinedAvatar);
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if (!IsHostSession && _netManager != null && (clientId == _netManager.LocalClientId || clientId == NetworkManager.ServerClientId))
            {
                NetworkStatusMessage = "Desconectado del Host";
                ShutdownNetworkSession(false);
                MatchRoundManager.Instance?.ReturnToMainMenu();
                GameMenuUI.Instance?.SetScreen(MenuScreen.Lobby);
            }
            else if (SessionMode == NetworkSessionMode.LanHost && _netManager != null)
            {
                LanDiscovery.UpdateBroadcastMetadata(PendingMapName, _netManager.ConnectedClientsIds.Count, PendingPlayersPerTeam * 2, PendingDifficulty.ToString());
            }
            OnNetworkStateChanged?.Invoke();
        }

        public void NotifyLobbyRosterChanged()
        {
            OnNetworkStateChanged?.Invoke();
        }

        public NetworkBotAvatar EnsureBotAvatarFor(BotAgent bot)
        {
            if (bot == null || !IsHostSession || _netManager == null || !_netManager.IsServer) return null;
            if (bot.NetworkAvatar != null && bot.NetworkAvatar.IsSpawned)
            {
                bot.NetworkAvatar.SetServerActive(true);
                return bot.NetworkAvatar;
            }
            if (_botAvatarPrefab == null)
            {
                _botAvatarPrefab = Resources.Load<GameObject>("Network/NetworkBotAvatar");
                if (_botAvatarPrefab != null) TryAddNetworkPrefab(_botAvatarPrefab);
            }
            if (_botAvatarPrefab == null) return null;

            var go = Instantiate(_botAvatarPrefab, bot.transform.position, bot.transform.rotation);
            var netObj = go.GetComponent<NetworkObject>();
            var avatar = go.GetComponent<NetworkBotAvatar>();
            if (netObj == null || avatar == null)
            {
                Destroy(go);
                return null;
            }
            netObj.Spawn(true);
            avatar.BindBot(bot);
            avatar.SetServerActive(true);
            return avatar;
        }

        public void HostStartNetworkMatch()
        {
            if (!IsHostSession || _activeMatchState == null) return;
            _activeMatchState.SetLobbyConfig(PendingMapName, PendingPlayersPerTeam, PendingDifficulty);
            _activeMatchState.HostStartMatch(PendingMapName, PendingPlayersPerTeam, PendingDifficulty);
        }
    }
}

// netcode-sync
