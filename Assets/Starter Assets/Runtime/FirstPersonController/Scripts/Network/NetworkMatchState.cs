using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Estado autoritativo de la partida multijugador sincronizado entre Host y Clientes.
    /// </summary>
    public class NetworkMatchState : NetworkBehaviour
    {
        public static NetworkMatchState Instance { get; private set; }

        public NetworkVariable<FixedString64Bytes> NetMapName = new NetworkVariable<FixedString64Bytes>("de_dust2 (A / B)");
        public NetworkVariable<int> NetPlayersPerTeam = new NetworkVariable<int>(3);
        public NetworkVariable<int> NetBotDifficulty = new NetworkVariable<int>((int)BotDifficulty.Normal);
        public NetworkVariable<bool> NetMatchInProgress = new NetworkVariable<bool>(false);
        public NetworkVariable<int> NetRoundNumber = new NetworkVariable<int>(0);
        public NetworkVariable<int> NetTerroristScore = new NetworkVariable<int>(0);
        public NetworkVariable<int> NetCTScore = new NetworkVariable<int>(0);
        public NetworkVariable<int> NetPhase = new NetworkVariable<int>((int)RoundPhase.BuyFreeze);
        public NetworkVariable<float> NetBuyFreezeRemaining = new NetworkVariable<float>(0f);
        public NetworkVariable<float> NetBuyWindowRemaining = new NetworkVariable<float>(0f);
        public NetworkVariable<float> NetRoundTimeRemaining = new NetworkVariable<float>(115f);

        private string _clientAppliedMap = string.Empty;

        public override void OnNetworkSpawn()
        {
            Instance = this;
            NetMapName.OnValueChanged += (_, newMap) =>
            {
                if (!IsServer)
                {
                    PushLobbyConfigToUI();
                    if (NetMatchInProgress.Value)
                    {
                        ApplyClientMapAndJoinState(newMap.ToString());
                    }
                }
            };
            NetPlayersPerTeam.OnValueChanged += (_, _) =>
            {
                if (!IsServer) PushLobbyConfigToUI();
            };
            NetBotDifficulty.OnValueChanged += (_, _) =>
            {
                if (!IsServer) PushLobbyConfigToUI();
            };
            NetMatchInProgress.OnValueChanged += (_, active) =>
            {
                if (!IsServer && active)
                {
                    ApplyClientMapAndJoinState(NetMapName.Value.ToString());
                }
            };

            if (!IsServer)
            {
                PushLobbyConfigToUI();
                if (NetMatchInProgress.Value)
                {
                    ApplyClientMapAndJoinState(NetMapName.Value.ToString());
                }
            }
        }

        private void PushLobbyConfigToUI()
        {
            GameMenuUI.Instance?.ApplyNetworkLobbyConfigFromHost(
                NetMapName.Value.ToString(),
                NetPlayersPerTeam.Value,
                (BotDifficulty)Mathf.Clamp(NetBotDifficulty.Value, 0, 2));
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this) Instance = null;
        }

        public void SetLobbyConfig(string mapName, int playersPerTeam, BotDifficulty diff)
        {
            if (!IsServer) return;
            NetMapName.Value = mapName ?? "de_dust2 (A / B)";
            NetPlayersPerTeam.Value = Mathf.Clamp(playersPerTeam, 1, 12);
            NetBotDifficulty.Value = (int)diff;
        }

        public void HostStartMatch(string mapName, int playersPerTeam, BotDifficulty diff)
        {
            if (!IsServer) return;
            SetLobbyConfig(mapName, playersPerTeam, diff);
            NetMatchInProgress.Value = true;
            StartMatchClientRpc(NetMapName.Value, NetPlayersPerTeam.Value, NetBotDifficulty.Value);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void StartMatchClientRpc(FixedString64Bytes mapName, int playersPerTeam, int diffInt)
        {
            var mm = MatchRoundManager.Instance;
            if (mm == null) return;

            if (IsServer)
            {
                var localAv = NetworkPlayerAvatar.LocalAvatar;
                PlayerTeam hostTeam = localAv != null ? localAv.Team : PlayerTeam.Terrorist;
                mm.StartMatchFromMenu(hostTeam, playersPerTeam, (BotDifficulty)diffInt, mapName.ToString());
                GameMenuUI.Instance?.SetScreen(MenuScreen.Playing);
            }
            else
            {
                ApplyClientMapAndJoinState(mapName.ToString());
            }
        }

        private void ApplyClientMapAndJoinState(string mapName)
        {
            var mm = MatchRoundManager.Instance;
            if (mm == null) return;
            if (_clientAppliedMap != mapName)
            {
                _clientAppliedMap = mapName;
                mm.ApplyClientNetworkMatchStart(mapName, NetPlayersPerTeam.Value, (BotDifficulty)NetBotDifficulty.Value);
            }
            GameMenuUI.Instance?.SetScreen(MenuScreen.Playing);
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer) return;
            var mm = MatchRoundManager.Instance;
            if (mm == null || !mm.IsMatchStarted) return;

            NetRoundNumber.Value = mm.RoundNumber;
            NetTerroristScore.Value = mm.TerroristScore;
            NetCTScore.Value = mm.CTScore;
            NetPhase.Value = (int)mm.Phase;
            NetBuyFreezeRemaining.Value = mm.BuyFreezeRemaining;
            NetBuyWindowRemaining.Value = mm.BuyWindowRemaining;
            NetRoundTimeRemaining.Value = mm.RoundTimeRemaining;
        }

        // ==========================================
        // COMBATE, FX Y EVENTOS DE RED
        // ==========================================
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void BroadcastShotRpc(ulong shooterClientId, Vector3 muzzlePos, Vector3 dir, FixedString64Bytes weaponName, RpcParams rpcParams = default)
        {
            BroadcastShotClientRpc(shooterClientId, muzzlePos, dir, weaponName);
        }

        public void BroadcastBotShot(Vector3 muzzlePos, Vector3 dir, string weaponName)
        {
            if (!IsServer) return;
            BroadcastShotClientRpc(ulong.MaxValue, muzzlePos, dir, weaponName ?? "M4A1");
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void BroadcastShotClientRpc(ulong shooterClientId, Vector3 muzzlePos, Vector3 dir, FixedString64Bytes weaponName)
        {
            if (IsServer && shooterClientId == ulong.MaxValue) return;
            if (NetworkManager.Singleton != null && shooterClientId == NetworkManager.Singleton.LocalClientId) return;
            StartCoroutine(TacticalCombatFX.SpawnMuzzleFlash(muzzlePos, Quaternion.LookRotation(dir), 0.065f));
            StartCoroutine(TacticalCombatFX.SpawnBulletTracer(muzzlePos, muzzlePos + dir * 55f, true));

            AudioClip clip = TacticalWeaponAudio.GetShootClip(weaponName.ToString(), 1);
            if (clip != null)
            {
                TacticalCombatFX.PlayClip3D(clip, muzzlePos, 0.72f * TacticalAudioSettings.ShotsVolume, 3f, 45f, Random.Range(0.95f, 1.05f));
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestDamageAvatarRpc(ulong targetNetworkObjectId, float rawDamage, Vector3 hitPoint, Vector3 hitNormal, bool isHeadshot, FixedString64Bytes weaponName, RpcParams rpcParams = default)
        {
            if (NetworkManager.Singleton == null) return;
            if (!NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(targetNetworkObjectId, out NetworkObject targetObj)) return;

            var targetAv = targetObj.GetComponent<NetworkPlayerAvatar>();
            if (targetAv == null || !targetAv.IsAlive) return;

            ulong senderId = rpcParams.Receive.SenderClientId;
            NetworkPlayerAvatar attackerAv = null;
            for (int i = 0; i < NetworkPlayerAvatar.ActiveAvatars.Count; i++)
            {
                var av = NetworkPlayerAvatar.ActiveAvatars[i];
                if (av != null && av.OwnerClientId == senderId)
                {
                    attackerAv = av;
                    break;
                }
            }
            if (attackerAv != null && attackerAv.Team == targetAv.Team) return;

            targetAv.ReceiveDamage(rawDamage, hitPoint, hitNormal, isHeadshot, attackerAv);
            if (isHeadshot)
            {
                TacticalCombatFX.SpawnBodyImpact(hitPoint, hitNormal, true);
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestDamageBotRpc(ulong botNetworkObjectId, float rawDamage, Vector3 hitPoint, Vector3 hitNormal, bool isHeadshot, FixedString64Bytes weaponName, RpcParams rpcParams = default)
        {
            if (NetworkManager.Singleton == null) return;
            if (!NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(botNetworkObjectId, out NetworkObject botObj)) return;

            var botAv = botObj.GetComponent<NetworkBotAvatar>();
            if (botAv == null || botAv.ServerBot == null || !botAv.ServerBot.IsAlive) return;

            ulong senderId = rpcParams.Receive.SenderClientId;
            NetworkPlayerAvatar attackerAv = null;
            for (int i = 0; i < NetworkPlayerAvatar.ActiveAvatars.Count; i++)
            {
                var av = NetworkPlayerAvatar.ActiveAvatars[i];
                if (av != null && av.OwnerClientId == senderId)
                {
                    attackerAv = av;
                    break;
                }
            }
            if (attackerAv != null && attackerAv.Team == botAv.ServerBot.Team) return;

            botAv.ServerBot.SetPendingDamageWeapon(weaponName.ToString());
            botAv.ServerBot.ReceiveDamage(rawDamage, hitPoint, hitNormal, isHeadshot, attackerAv);
            if (isHeadshot)
            {
                TacticalCombatFX.SpawnBodyImpact(hitPoint, hitNormal, true);
            }
        }

        public void BroadcastBombPlantedFromServer(Vector3 plantPos, Quaternion plantRot)
        {
            if (!IsServer) return;
            BroadcastBombPlantedClientRpc(plantPos, plantRot, NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0);
        }

        public void BroadcastBombDefusedFromServer()
        {
            if (!IsServer) return;
            BroadcastBombDefusedClientRpc(NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestThrowGrenadeRpc(int grenadeType, Vector3 origin, Vector3 velocity, ulong throwerClientId)
        {
            SpawnGrenadeClientRpc(grenadeType, origin, velocity, throwerClientId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void SpawnGrenadeClientRpc(int grenadeType, Vector3 origin, Vector3 velocity, ulong throwerClientId)
        {
            if (NetworkManager.Singleton != null && throwerClientId == NetworkManager.Singleton.LocalClientId) return;
            ICombatant thrower = null;
            for (int i = 0; i < NetworkPlayerAvatar.ActiveAvatars.Count; i++)
            {
                if (NetworkPlayerAvatar.ActiveAvatars[i] != null && NetworkPlayerAvatar.ActiveAvatars[i].OwnerClientId == throwerClientId)
                {
                    thrower = NetworkPlayerAvatar.ActiveAvatars[i];
                    break;
                }
            }
            ThrownGrenade.Spawn((GrenadeType)grenadeType, origin, velocity, thrower, thrower != null ? thrower.Transform : null);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestPlantBombRpc(Vector3 plantPos, Quaternion plantRot, ulong planterClientId)
        {
            bool isHostCaller = NetworkManager.Singleton != null && planterClientId == NetworkManager.Singleton.LocalClientId;
            if (!isHostCaller && MatchRoundManager.Instance != null && MatchRoundManager.Instance.IsC4PlantedActive()) return;
            BroadcastBombPlantedClientRpc(plantPos, plantRot, planterClientId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void BroadcastBombPlantedClientRpc(Vector3 plantPos, Quaternion plantRot, ulong planterClientId)
        {
            if (NetworkManager.Singleton != null && planterClientId == NetworkManager.Singleton.LocalClientId) return;
            if (C4Bomb.Instance == null)
            {
                var wm = FindAnyObjectByType<WeaponManager>();
                GameObject c4Prefab = wm != null ? wm.c4WorldPrefab : null;
                GameObject bombObj;
                if (c4Prefab != null)
                {
                    bombObj = Instantiate(c4Prefab, plantPos, plantRot);
                    bombObj.name = "Planted_C4";
                }
                else
                {
                    bombObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    bombObj.name = "Planted_C4";
                    bombObj.transform.SetPositionAndRotation(plantPos, plantRot);
                    bombObj.transform.localScale = new Vector3(0.35f, 0.15f, 0.25f);
                    var bMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default"));
                    bMat.color = new Color(0.7f, 0.2f, 0.15f);
                    bombObj.GetComponent<Renderer>().sharedMaterial = bMat;
                }
                if (bombObj.GetComponent<C4Bomb>() == null) bombObj.AddComponent<C4Bomb>();
            }
            MatchRoundManager.Instance?.NotifyBombPlanted(null);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestDefuseBombRpc(ulong defuserClientId)
        {
            BroadcastBombDefusedClientRpc(defuserClientId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void BroadcastBombDefusedClientRpc(ulong defuserClientId)
        {
            if (NetworkManager.Singleton != null && defuserClientId == NetworkManager.Singleton.LocalClientId) return;
            ICombatant defuser = null;
            for (int i = 0; i < NetworkPlayerAvatar.ActiveAvatars.Count; i++)
            {
                var av = NetworkPlayerAvatar.ActiveAvatars[i];
                if (av != null && av.OwnerClientId == defuserClientId)
                {
                    defuser = av;
                    break;
                }
            }
            C4Bomb.Instance?.Defuse();
            MatchRoundManager.Instance?.NotifyBombDefused(defuser);
        }

        [Rpc(SendTo.ClientsAndHost)]
        public void SyncKillFeedClientRpc(FixedString64Bytes killerName, int killerTeamPlusOne, FixedString64Bytes victimName, int victimTeam, FixedString64Bytes weaponName, bool isHeadshot)
        {
            if (IsServer) return;
            PlayerTeam? kTeam = killerTeamPlusOne > 0 ? (PlayerTeam?)(killerTeamPlusOne - 1) : null;
            MatchRoundManager.Instance?.ReceiveClientKillFeed(
                killerName.ToString(),
                kTeam,
                victimName.ToString(),
                (PlayerTeam)victimTeam,
                weaponName.ToString(),
                isHeadshot);
        }

        [Rpc(SendTo.ClientsAndHost)]
        public void SyncRoundBannerClientRpc(FixedString64Bytes title, FixedString128Bytes subtitle, float duration)
        {
            if (IsServer) return;
            MatchRoundManager.Instance?.ApplyClientRoundBanner(title.ToString(), subtitle.ToString(), duration);
        }

        // ==========================================
        // ARMAS, C4, GRANADAS Y KITS CAÍDOS EN EL PISO
        // ==========================================
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestSpawnDroppedPickupRpc(int slotNumber, FixedString64Bytes weaponName, int clipAmmo, int reserveAmmo, Vector3 worldPos, Vector3 tossForward, RpcParams rpcParams = default)
        {
            Transform dropperTr = null;
            ulong senderId = rpcParams.Receive.SenderClientId;
            for (int i = 0; i < NetworkPlayerAvatar.ActiveAvatars.Count; i++)
            {
                var av = NetworkPlayerAvatar.ActiveAvatars[i];
                if (av != null && av.OwnerClientId == senderId)
                {
                    dropperTr = av.transform;
                    break;
                }
            }
            MatchRoundManager.Instance?.SpawnDroppedWeapon(slotNumber, weaponName.ToString(), clipAmmo, reserveAmmo, worldPos, tossForward, dropperTr, 0.85f);
        }

        public void BroadcastSpawnDroppedPickup(DroppedWeaponPickup pickup)
        {
            if (!IsServer || pickup == null || pickup.consumed) return;
            ulong droppedOwnerId = ulong.MaxValue;
            if (pickup.droppedBy != null)
            {
                var nav = pickup.droppedBy.GetComponentInParent<NetworkPlayerAvatar>();
                if (nav != null) droppedOwnerId = nav.OwnerClientId;
                else if (MatchRoundManager.Instance != null)
                {
                    var wm = pickup.droppedBy.GetComponent<WeaponManager>();
                    if (wm != null && NetworkManager.Singleton != null)
                    {
                        droppedOwnerId = NetworkManager.Singleton.LocalClientId;
                    }
                }
            }
            SpawnDroppedPickupClientRpc(
                pickup.networkPickupId,
                pickup.slotNumber,
                pickup.weaponName ?? string.Empty,
                pickup.clipAmmo,
                pickup.reserveAmmo,
                pickup.transform.position,
                pickup.transform.rotation,
                droppedOwnerId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void SpawnDroppedPickupClientRpc(int pickupNetId, int slotNumber, FixedString64Bytes weaponName, int clipAmmo, int reserveAmmo, Vector3 pos, Quaternion rot, ulong droppedOwnerId)
        {
            if (IsServer) return;
            Transform dropperTr = null;
            if (droppedOwnerId != ulong.MaxValue && NetworkManager.Singleton != null && droppedOwnerId == NetworkManager.Singleton.LocalClientId)
            {
                var wm = FindAnyObjectByType<WeaponManager>();
                if (wm != null) dropperTr = wm.transform;
            }
            MatchRoundManager.Instance?.SpawnNetworkPickupClient(pickupNetId, slotNumber, weaponName.ToString(), clipAmmo, reserveAmmo, pos, rot, dropperTr);
        }

        public void BroadcastConsumeDroppedPickup(int pickupNetId)
        {
            if (!IsServer || pickupNetId <= 0) return;
            ConsumeDroppedPickupClientRpc(pickupNetId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ConsumeDroppedPickupClientRpc(int pickupNetId)
        {
            if (IsServer) return;
            var p = DroppedWeaponPickup.FindByNetworkId(pickupNetId);
            if (p != null)
            {
                p.consumed = true;
                Destroy(p.gameObject);
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestClaimDroppedPickupRpc(int pickupNetId, int swapSlot, FixedString64Bytes swapWeaponName, int swapClip, int swapReserve, Vector3 swapPos, Vector3 swapForward, RpcParams rpcParams = default)
        {
            var p = DroppedWeaponPickup.FindByNetworkId(pickupNetId);
            if (p == null || p.consumed) return;

            ulong senderId = rpcParams.Receive.SenderClientId;
            NetworkPlayerAvatar senderAv = null;
            for (int i = 0; i < NetworkPlayerAvatar.ActiveAvatars.Count; i++)
            {
                var av = NetworkPlayerAvatar.ActiveAvatars[i];
                if (av != null && av.OwnerClientId == senderId)
                {
                    senderAv = av;
                    break;
                }
            }

            if (p.slotNumber == 4)
            {
                if (senderAv != null && senderAv.Team != PlayerTeam.Terrorist) return;
                if (MatchRoundManager.Instance != null && MatchRoundManager.Instance.IsC4PlantedActive()) return;
            }
            else if (p.slotNumber == 8)
            {
                if (senderAv != null && senderAv.Team != PlayerTeam.CounterTerrorist) return;
            }

            int claimedSlot = p.slotNumber;
            string claimedName = p.weaponName ?? string.Empty;
            int claimedClip = p.clipAmmo;
            int claimedReserve = p.reserveAmmo;
            Vector3 claimPos = p.transform.position;

            MatchRoundManager.Instance?.ConsumeDroppedPickup(p);

            if ((claimedSlot == 1 || claimedSlot == 2) && (swapSlot == 1 || swapSlot == 2))
            {
                MatchRoundManager.Instance?.SpawnDroppedWeapon(swapSlot, swapWeaponName.ToString(), swapClip, swapReserve, claimPos, swapForward);
            }

            GrantClaimedPickupClientRpc(senderId, claimedSlot, claimedName, claimedClip, claimedReserve);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void GrantClaimedPickupClientRpc(ulong claimerClientId, int slotNumber, FixedString64Bytes weaponName, int clipAmmo, int reserveAmmo)
        {
            if (NetworkManager.Singleton == null || NetworkManager.Singleton.LocalClientId != claimerClientId) return;
            var wm = FindAnyObjectByType<WeaponManager>();
            wm?.ApplyClaimedPickupFromServer(slotNumber, weaponName.ToString(), clipAmmo, reserveAmmo);
        }
    }
}
