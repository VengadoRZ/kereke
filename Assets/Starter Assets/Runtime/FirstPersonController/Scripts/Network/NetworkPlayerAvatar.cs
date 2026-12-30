using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Representa a cada jugador humano conectado en una partida Online (Steam) o Local (LAN).
    /// Para el dueño local sincroniza estado hacia la red; para jugadores remotos construye
    /// el cuerpo 3.ª persona (Terrorista/SWAT), arma en mano, hitboxes y nombre.
    /// </summary>
    public class NetworkPlayerAvatar : NetworkBehaviour, ICombatant
    {
        public static readonly List<NetworkPlayerAvatar> ActiveAvatars = new List<NetworkPlayerAvatar>();
        public static NetworkPlayerAvatar LocalAvatar { get; private set; }

        // Estado de transform y postura escrito por el dueño local
        public NetworkVariable<Vector3> NetPosition = new NetworkVariable<Vector3>(Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<float> NetYaw = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<float> NetPitch = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<float> NetMoveX = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<float> NetMoveZ = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<float> NetSpeed = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<bool> NetCrouched = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<bool> NetStealth = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // Identidad y equipo
        public NetworkVariable<FixedString64Bytes> NetPlayerName = new NetworkVariable<FixedString64Bytes>("Jugador", NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<int> NetTeam = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<int> NetSelectedLobbyTeam = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // Armamento y equipo visible
        public NetworkVariable<int> NetEquippedSlot = new NetworkVariable<int>(2, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<FixedString64Bytes> NetEquippedWeapon = new NetworkVariable<FixedString64Bytes>("Mark 23", NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<bool> NetHasHelmet = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<bool> NetHasDefuseKit = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<bool> NetCarriesC4 = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<int> NetMoney = new NetworkVariable<int>(800, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // Salud y estadísticas autoritativas en Servidor
        public NetworkVariable<float> NetHealth = new NetworkVariable<float>(100f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<float> NetArmor = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<bool> NetIsAlive = new NetworkVariable<bool>(true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<int> NetKills = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<int> NetDeaths = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<int> NetAssists = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<int> NetTotalDamage = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<int> NetRoundKills = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<int> NetRoundDamage = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<int> NetMvpCount = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        // ICombatant
        public PlayerTeam Team => (PlayerTeam)NetTeam.Value;
        public bool IsAlive => NetIsAlive.Value;
        public Transform Transform => IsOwner && _localWm != null ? _localWm.transform : transform;
        public Vector3 AimOrigin => IsOwner && _localWm != null
            ? _localWm.AimOrigin
            : (_headBone != null ? _headBone.position : transform.position + Vector3.up * 1.55f);
        public string DisplayName => NetPlayerName.Value.ToString();
        public int Kills => NetKills.Value;
        public int Deaths => NetDeaths.Value;
        public int Assists => NetAssists.Value;
        public int TotalDamage => NetTotalDamage.Value;
        public int RoundKills => NetRoundKills.Value;
        public int RoundDamage => NetRoundDamage.Value;
        public int MvpCount => NetMvpCount.Value;
        public int CurrentMoney => NetMoney.Value;
        public string EquippedWeaponLabel => NetEquippedWeapon.Value.ToString();

        private WeaponManager _localWm;
        private FirstPersonController _localFpc;
        private CapsuleCollider _bodyCollider;
        private SphereCollider _headCollider;
        private GameObject _visualModel;
        private PlayerTeam? _builtTeam;
        private Animator _animator;
        private Transform _headBone;
        private Transform _rightHand;
        private Transform _leftHand;
        private readonly TacticalThirdPersonRig _thirdPersonRig = new TacticalThirdPersonRig();
        private GameObject _heldWeaponVisual;
        private GameObject _backC4Visual;
        private string _builtWeaponKey;
        private int _builtWeaponSlot = -1;
        private float _lastWeaponHitTime;
        private string _lastHitWeaponName;
        private bool _lastHitWasHeadshot;
        private float _lastSyncSendTime;

        private int _animIDMoveX;
        private int _animIDMoveZ;
        private int _animIDSpeed;
        private int _animIDGrounded;
        private int _animIDCrouched;
        private int _animIDDie;
        private bool _wasAliveRemote = true;
        private Vector3 _prevRemotePos;
        private bool _hasPrevRemotePos;
        private float _remoteFootstepDist;
        private int _remoteStepIndex;

        public override void OnNetworkSpawn()
        {
            if (!ActiveAvatars.Contains(this)) ActiveAvatars.Add(this);
            gameObject.name = $"NetPlayer_{OwnerClientId}";

            _animIDMoveX = Animator.StringToHash("MoveX");
            _animIDMoveZ = Animator.StringToHash("MoveZ");
            _animIDSpeed = Animator.StringToHash("Speed");
            _animIDGrounded = Animator.StringToHash("IsGrounded");
            _animIDCrouched = Animator.StringToHash("IsCrouched");
            _animIDDie = Animator.StringToHash("Die");

            if (IsOwner)
            {
                LocalAvatar = this;
                _localWm = FindAnyObjectByType<WeaponManager>();
                _localFpc = _localWm != null ? _localWm.GetComponent<FirstPersonController>() : null;

                var net = KerekeNetworkManager.Instance;
                bool isSteamSession = net != null && net.IsSteamInitialized &&
                    (net.SessionMode == NetworkSessionMode.SteamHost || net.SessionMode == NetworkSessionMode.SteamClient);
                string chosenName = isSteamSession
                    ? net.LocalSteamName
                    : GameMenuUI.GetSavedPlayerName();
                if (!string.IsNullOrWhiteSpace(chosenName))
                {
                    chosenName = chosenName.Trim();
                    if (chosenName.Length > 18) chosenName = chosenName.Substring(0, 18);
                }
                NetPlayerName.Value = string.IsNullOrEmpty(chosenName) ? $"Jugador_{OwnerClientId}" : chosenName;

                PlayerTeam desiredTeam = GameMenuUI.Instance != null
                    ? GameMenuUI.Instance.SelectedTeam
                    : PlayerTeam.Terrorist;
                NetSelectedLobbyTeam.Value = (int)desiredTeam;
                RequestSetTeamRpc((int)desiredTeam);
            }
            if (!IsOwner)
            {
                SetupRemoteProxyColliders();
            }

            NetPlayerName.OnValueChanged += (_, _) =>
            {
                KerekeNetworkManager.Instance?.NotifyLobbyRosterChanged();
            };
            NetTeam.OnValueChanged += (_, _) =>
            {
                if (!IsOwner) RebuildRemoteVisualIfNeeded();
                else if (_localWm != null && _localWm.playerTeam != Team) _localWm.SetTeam(Team, false);
                KerekeNetworkManager.Instance?.NotifyLobbyRosterChanged();
            };
            NetEquippedWeapon.OnValueChanged += (_, _) =>
            {
                if (!IsOwner) RebuildRemoteHeldWeapon();
            };
            NetEquippedSlot.OnValueChanged += (_, _) =>
            {
                if (!IsOwner) RebuildRemoteHeldWeapon();
            };
            NetIsAlive.OnValueChanged += (_, alive) =>
            {
                if (!IsOwner) ApplyRemoteAliveState(alive);
            };

            if (!IsOwner)
            {
                RebuildRemoteVisualIfNeeded();
            }

            KerekeNetworkManager.Instance?.UpdateHostLobbyMetadata(
                KerekeNetworkManager.Instance.PendingMapName,
                KerekeNetworkManager.Instance.PendingPlayersPerTeam,
                KerekeNetworkManager.Instance.PendingDifficulty);
            KerekeNetworkManager.Instance?.NotifyLobbyRosterChanged();
        }

        public override void OnNetworkDespawn()
        {
            ActiveAvatars.Remove(this);
            if (LocalAvatar == this) LocalAvatar = null;
            KerekeNetworkManager.Instance?.NotifyLobbyRosterChanged();
        }

        private void Update()
        {
            if (!IsSpawned) return;

            if (IsOwner)
            {
                PushOwnerState();
            }
            else
            {
                ApplyRemoteInterpolation();
            }
        }

        private void PushOwnerState()
        {
            if (_localWm == null)
            {
                _localWm = FindAnyObjectByType<WeaponManager>();
                _localFpc = _localWm != null ? _localWm.GetComponent<FirstPersonController>() : null;
            }
            if (_localWm == null) return;

            if (Time.unscaledTime - _lastSyncSendTime < 0.02f) return;
            _lastSyncSendTime = Time.unscaledTime;

            NetPosition.Value = _localWm.transform.position;
            NetYaw.Value = _localWm.transform.eulerAngles.y;
            if (_localWm.playerCamera != null)
            {
                float p = _localWm.playerCamera.transform.localEulerAngles.x;
                if (p > 180f) p -= 360f;
                NetPitch.Value = p;
            }

            Vector2 mv = WeaponManager.IsGameMenuBlockingInput ? Vector2.zero : KerekeInput.GetMoveVector();
            bool crouch = _localFpc != null && _localFpc.IsCrouched;
            bool stealth = _localFpc != null && _localFpc.IsStealthWalking;
            NetMoveX.Value = mv.x;
            NetMoveZ.Value = mv.y;
            NetSpeed.Value = mv.sqrMagnitude > 0.01f ? (crouch ? 2.1f : (stealth ? 2.3f : 4.8f)) : 0f;
            NetCrouched.Value = crouch;
            NetStealth.Value = stealth;

            var cur = _localWm.CurrentWeapon;
            int slot = cur != null ? cur.slotNumber : 2;
            string wName = cur != null ? cur.weaponName : "Mark 23";
            if (NetEquippedSlot.Value != slot) NetEquippedSlot.Value = slot;
            if (NetEquippedWeapon.Value.ToString() != wName) NetEquippedWeapon.Value = wName;
            if (NetHasHelmet.Value != _localWm.hasHelmet) NetHasHelmet.Value = _localWm.hasHelmet;
            if (NetHasDefuseKit.Value != _localWm.hasDefuseKit) NetHasDefuseKit.Value = _localWm.hasDefuseKit;
            if (NetCarriesC4.Value != _localWm.HasC4) NetCarriesC4.Value = _localWm.HasC4;
            if (NetMoney.Value != _localWm.Money) NetMoney.Value = _localWm.Money;

            if (IsServer)
            {
                if (Mathf.Abs(NetHealth.Value - _localWm.health) > 0.05f) NetHealth.Value = _localWm.health;
                if (Mathf.Abs(NetArmor.Value - _localWm.armor) > 0.05f) NetArmor.Value = _localWm.armor;
                bool alive = !_localWm.IsDead;
                if (NetIsAlive.Value != alive) NetIsAlive.Value = alive;
            }
            else
            {
                bool alive = !_localWm.IsDead;
                if (NetIsAlive.Value != alive || Mathf.Abs(NetHealth.Value - _localWm.health) > 0.5f)
                {
                    ReportLocalVitalsRpc(_localWm.health, _localWm.armor, alive);
                }
            }
        }

        private void ApplyRemoteInterpolation()
        {
            if (_visualModel == null || _builtTeam != Team) RebuildRemoteVisualIfNeeded();
            if (_visualModel != null && _heldWeaponVisual == null) RebuildRemoteHeldWeapon();
            if (_backC4Visual != null)
            {
                _backC4Visual.SetActive(IsAlive && NetCarriesC4.Value && NetEquippedSlot.Value != 4);
            }
            if (!IsAlive)
            {
                _hasPrevRemotePos = false;
                _remoteFootstepDist = 0f;
                return;
            }

            float distToNet = Vector3.Distance(transform.position, NetPosition.Value);
            Vector3 nextPos;
            if (distToNet > 3.5f)
            {
                nextPos = NetPosition.Value;
                _hasPrevRemotePos = false;
            }
            else
            {
                nextPos = Vector3.Lerp(transform.position, NetPosition.Value, Time.deltaTime * 18f);
            }
            if (_hasPrevRemotePos && !NetCrouched.Value && !NetStealth.Value && NetSpeed.Value > 3.1f)
            {
                float horizMove = new Vector2(nextPos.x - _prevRemotePos.x, nextPos.z - _prevRemotePos.z).magnitude;
                _remoteFootstepDist += horizMove;
                if (_remoteFootstepDist >= 1.95f)
                {
                    _remoteFootstepDist = 0f;
                    AudioClip stepClip = TacticalCombatFX.GetFallbackFootstepClip(_remoteStepIndex++);
                    TacticalCombatFX.PlayClip3D(stepClip, nextPos + Vector3.up * 0.1f, 0.56f * TacticalAudioSettings.StepsVolume, 2.0f, 22.0f, Random.Range(0.93f, 1.07f));
                    if (IsServer)
                    {
                        MatchRoundManager.Instance?.BroadcastNoise(nextPos, 16.5f, Team, this);
                    }
                }
            }
            else if (NetSpeed.Value <= 3.1f || NetCrouched.Value || NetStealth.Value)
            {
                _remoteFootstepDist = 0f;
            }
            _prevRemotePos = nextPos;
            _hasPrevRemotePos = true;

            transform.position = nextPos;
            Quaternion targetRot = Quaternion.Euler(0f, NetYaw.Value, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 18f);

            if (_animator != null)
            {
                _animator.SetFloat(_animIDMoveX, NetMoveX.Value, 0.08f, Time.deltaTime);
                _animator.SetFloat(_animIDMoveZ, NetMoveZ.Value, 0.08f, Time.deltaTime);
                _animator.SetFloat(_animIDSpeed, NetSpeed.Value, 0.08f, Time.deltaTime);
                _animator.SetBool(_animIDGrounded, true);
                _animator.SetBool(_animIDCrouched, NetCrouched.Value);
            }

            if (_bodyCollider != null)
            {
                _bodyCollider.height = NetCrouched.Value ? 1.02f : 1.42f;
                _bodyCollider.center = new Vector3(0f, NetCrouched.Value ? 0.56f : 0.78f, 0f);
            }
        }

        private void SetupRemoteProxyColliders()
        {
            _bodyCollider = gameObject.GetComponent<CapsuleCollider>();
            if (_bodyCollider == null) _bodyCollider = gameObject.AddComponent<CapsuleCollider>();
            _bodyCollider.center = new Vector3(0f, 0.78f, 0f);
            _bodyCollider.radius = 0.28f;
            _bodyCollider.height = 1.42f;

            var bodyHit = gameObject.GetComponent<DamageHitbox>();
            if (bodyHit == null) bodyHit = gameObject.AddComponent<DamageHitbox>();
            bodyHit.ownerComponent = this;
            bodyHit.isHead = false;
            bodyHit.damageMultiplier = 1f;
        }

        private void RebuildRemoteVisualIfNeeded()
        {
            if (IsOwner) return;
            var mm = MatchRoundManager.Instance;
            if (mm == null) return;

            PlayerTeam t = Team;
            if (_builtTeam == t && _visualModel != null) return;
            _builtTeam = t;

            if (_visualModel != null)
            {
                Destroy(_visualModel);
                _visualModel = null;
            }
            _heldWeaponVisual = null;
            _backC4Visual = null;
            _builtWeaponKey = null;
            _builtWeaponSlot = -1;
            _headCollider = null;

            GameObject tpl = mm.GetCharacterTemplate(t);
            if (tpl == null) return;

            _visualModel = Instantiate(tpl, transform);
            _visualModel.name = t == PlayerTeam.Terrorist ? "NetVisual_T" : "NetVisual_CT";
            _visualModel.transform.localPosition = Vector3.zero;
            _visualModel.transform.localRotation = Quaternion.identity;
            _visualModel.SetActive(true);

            foreach (var smr in _visualModel.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                smr.enabled = true;
            }

            _animator = _visualModel.GetComponent<Animator>();
            if (_animator != null)
            {
                if (mm.BotAnimatorController != null && _animator.runtimeAnimatorController == null)
                {
                    _animator.runtimeAnimatorController = mm.BotAnimatorController;
                }
                _animator.applyRootMotion = false;
                _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            _headBone = FindBone(_visualModel.transform, "Head");
            _rightHand = FindBone(_visualModel.transform, "RightHand");
            _leftHand = FindBone(_visualModel.transform, "LeftHand");
            Transform spine2 = FindBone(_visualModel.transform, "Spine2");
            if (spine2 != null)
            {
                GameObject c4Tpl = mm.ResolveWeaponVisualTemplatePublic(4, "C4");
                if (c4Tpl != null)
                {
                    _backC4Visual = Instantiate(c4Tpl, spine2, false);
                    _backC4Visual.name = "RemoteBackC4";
                    _backC4Visual.transform.localPosition = new Vector3(0f, 0.04f, -0.17f);
                    _backC4Visual.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    _backC4Visual.SetActive(false);
                }
            }
            _thirdPersonRig.BindFromVisual(_visualModel);

            if (_headBone != null)
            {
                var headGo = new GameObject("NetHeadHitbox");
                headGo.transform.SetParent(_headBone, false);
                headGo.transform.localPosition = new Vector3(0f, 0.09f, 0.02f);
                _headCollider = headGo.AddComponent<SphereCollider>();
                _headCollider.radius = 0.14f;
                var hh = headGo.AddComponent<DamageHitbox>();
                hh.ownerComponent = this;
                hh.isHead = true;
                hh.damageMultiplier = 2.5f;
            }

            RebuildRemoteHeldWeapon();
            ApplyRemoteAliveState(NetIsAlive.Value);
        }

        private void LateUpdate()
        {
            if (IsOwner || !IsSpawned || !IsAlive || _visualModel == null) return;
            float aimPitch = -NetPitch.Value;
            _thirdPersonRig.ApplyPosture(transform, aimPitch);
            int slot = NetEquippedSlot.Value;
            var pose = slot == 1
                ? TacticalThirdPersonRig.HeldItemPose.Rifle
                : (slot == 2
                    ? TacticalThirdPersonRig.HeldItemPose.Pistol
                    : (slot == 4
                        ? TacticalThirdPersonRig.HeldItemPose.TwoHandBomb
                        : TacticalThirdPersonRig.HeldItemPose.OneHandTool));
            _thirdPersonRig.ApplyWeaponAndArmIK(transform, _heldWeaponVisual, pose, aimPitch);
        }

        private void RebuildRemoteHeldWeapon()
        {
            if (IsOwner || _visualModel == null) return;
            var mm = MatchRoundManager.Instance;
            if (mm == null) return;

            int slot = NetEquippedSlot.Value;
            string wName = NetEquippedWeapon.Value.ToString();
            if (_builtWeaponSlot == slot && _builtWeaponKey == wName && _heldWeaponVisual != null) return;

            _builtWeaponSlot = slot;
            _builtWeaponKey = wName;
            if (_heldWeaponVisual != null)
            {
                Destroy(_heldWeaponVisual);
                _heldWeaponVisual = null;
            }

            GameObject tpl = mm.ResolveWeaponVisualTemplatePublic(slot, wName);
            if (tpl == null) return;

            _heldWeaponVisual = Instantiate(tpl, _visualModel.transform);
            _heldWeaponVisual.SetActive(IsAlive);
            foreach (var r in _heldWeaponVisual.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = true;
            }
        }

        private void ApplyRemoteAliveState(bool alive)
        {
            if (_visualModel != null)
            {
                _visualModel.SetActive(true);
                if (_animator != null)
                {
                    if (!alive && _wasAliveRemote)
                    {
                        _animator.SetFloat(_animIDSpeed, 0f);
                        _animator.SetFloat(_animIDMoveX, 0f);
                        _animator.SetFloat(_animIDMoveZ, 0f);
                        _animator.SetTrigger(_animIDDie);
                    }
                    else if (alive && !_wasAliveRemote)
                    {
                        _animator.Rebind();
                        _animator.Update(0f);
                    }
                }
            }
            _wasAliveRemote = alive;
            if (_bodyCollider != null) _bodyCollider.enabled = alive;
            if (_headCollider != null) _headCollider.enabled = alive;
            if (_heldWeaponVisual != null) _heldWeaponVisual.SetActive(alive);
            if (_backC4Visual != null) _backC4Visual.SetActive(alive && NetCarriesC4.Value && NetEquippedSlot.Value != 4);
        }

        private static Transform FindBone(Transform root, string part)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.EndsWith(":" + part) || t.name == part) return t;
            }
            return null;
        }

        // ==========================================
        // RPCs DE EQUIPO, SPAWN Y DAÑO
        // ==========================================
        [Rpc(SendTo.Server)]
        public void RequestSetTeamRpc(int teamInt)
        {
            int clamped = teamInt == (int)PlayerTeam.CounterTerrorist
                ? (int)PlayerTeam.CounterTerrorist
                : (int)PlayerTeam.Terrorist;
            NetTeam.Value = clamped;
            NetSelectedLobbyTeam.Value = clamped;
        }

        public void ServerSwapTeam()
        {
            if (!IsServer) return;
            NetTeam.Value = Team == PlayerTeam.Terrorist ? (int)PlayerTeam.CounterTerrorist : (int)PlayerTeam.Terrorist;
        }

        [Rpc(SendTo.ClientsAndHost)]
        public void SpawnForRoundClientRpc(Vector3 spawnPos, Quaternion spawnRot, bool giveC4, bool survivedPrevious)
        {
            if (IsServer)
            {
                NetIsAlive.Value = true;
                NetHealth.Value = 100f;
            }
            if (IsOwner)
            {
                if (!IsServer)
                {
                    MatchRoundManager.Instance?.CleanupSceneRoundObjects();
                }
                if (_localWm == null) _localWm = FindAnyObjectByType<WeaponManager>();
                if (_localWm != null)
                {
                    _localWm.RespawnForNewRound(spawnPos, spawnRot, giveC4, survivedPrevious);
                    NetPosition.Value = spawnPos;
                    NetYaw.Value = spawnRot.eulerAngles.y;
                }
            }
            else
            {
                _hasPrevRemotePos = false;
                _remoteFootstepDist = 0f;
                transform.SetPositionAndRotation(spawnPos, spawnRot);
                ApplyRemoteAliveState(true);
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        public void ReceiveDamageFromServerClientRpc(float rawDamage, Vector3 hitPoint, Vector3 hitNormal, bool isHeadshot, FixedString64Bytes weaponName, FixedString64Bytes attackerName, Vector3 attackerPos, ulong attackerClientId)
        {
            if (!IsOwner) return;
            if (_localWm == null) _localWm = FindAnyObjectByType<WeaponManager>();
            if (_localWm == null || _localWm.IsDead) return;

            _localWm.SetLastHitMetadata(weaponName.ToString(), isHeadshot, attackerPos);
            ICombatant attackerRef = null;
            for (int i = 0; i < ActiveAvatars.Count; i++)
            {
                if (ActiveAvatars[i] != null && ActiveAvatars[i].OwnerClientId == attackerClientId)
                {
                    attackerRef = ActiveAvatars[i];
                    break;
                }
            }
            _localWm.ReceiveDamage(rawDamage, hitPoint, hitNormal, isHeadshot, attackerRef);
            if (IsOwner && KerekeNetworkManager.Instance != null && KerekeNetworkManager.Instance.IsClientOnly)
            {
                ReportLocalVitalsRpc(_localWm.health, _localWm.armor, !_localWm.IsDead);
            }
        }

        [Rpc(SendTo.Server)]
        public void ReportLocalVitalsRpc(float hp, float arm, bool alive)
        {
            NetHealth.Value = hp;
            NetArmor.Value = arm;
            NetIsAlive.Value = alive;
        }

        [Rpc(SendTo.ClientsAndHost)]
        public void AddMoneyClientRpc(int amount)
        {
            if (!IsOwner) return;
            if (_localWm == null) _localWm = FindAnyObjectByType<WeaponManager>();
            _localWm?.AddMoney(amount);
        }

        // ==========================================
        // ICombatant (para Radar, Scoreboard, KillFeed, Bots)
        // ==========================================
        public void RecordKill()
        {
            if (IsServer)
            {
                NetKills.Value++;
                NetRoundKills.Value++;
            }
        }

        public void RecordDeath()
        {
            if (IsServer) NetDeaths.Value++;
        }

        public void RecordAssist()
        {
            if (IsServer) NetAssists.Value++;
        }

        public void AddRoundDamage(int dmg)
        {
            if (IsServer && dmg > 0)
            {
                NetRoundDamage.Value += dmg;
                NetTotalDamage.Value += dmg;
            }
        }

        public void RecordMvp()
        {
            if (IsServer) NetMvpCount.Value++;
        }

        public void ResetRoundStats()
        {
            if (IsServer)
            {
                NetRoundKills.Value = 0;
                NetRoundDamage.Value = 0;
            }
        }

        public void ResetMatchStats()
        {
            if (IsServer)
            {
                NetKills.Value = 0;
                NetDeaths.Value = 0;
                NetAssists.Value = 0;
                NetTotalDamage.Value = 0;
                NetRoundKills.Value = 0;
                NetRoundDamage.Value = 0;
                NetMvpCount.Value = 0;
            }
        }

        public void ReceiveDamage(float rawDamage, Vector3 hitPoint, Vector3 hitNormal, bool isHeadshot, ICombatant attacker)
        {
            if (!IsAlive || rawDamage <= 0f) return;

            if (IsServer)
            {
                string wLabel = attacker != null ? attacker.EquippedWeaponLabel : "M4A1";
                string aName = attacker != null ? attacker.DisplayName : "Rival";
                Vector3 aPos = attacker != null && attacker.Transform != null ? attacker.Transform.position : hitPoint;
                ulong aCid = attacker is NetworkPlayerAvatar nav ? nav.OwnerClientId : 0;

                if (IsOwner)
                {
                    _localWm?.SetLastHitMetadata(wLabel, isHeadshot, aPos);
                    _localWm?.ReceiveDamage(rawDamage, hitPoint, hitNormal, isHeadshot, attacker);
                    if (_localWm != null)
                    {
                        NetHealth.Value = _localWm.health;
                        NetArmor.Value = _localWm.armor;
                        NetIsAlive.Value = !_localWm.IsDead;
                    }
                }
                else
                {
                    float armorAbsorb = isHeadshot && (!NetHasHelmet.Value || NetArmor.Value <= 0f) ? 0f : Mathf.Min(NetArmor.Value, rawDamage * 0.45f);
                    float effDmg = isHeadshot && NetHasHelmet.Value && NetArmor.Value > 0f
                        ? (rawDamage >= 200f ? rawDamage * 0.85f : rawDamage * 0.62f)
                        : rawDamage;
                    NetArmor.Value = Mathf.Max(0f, NetArmor.Value - armorAbsorb);
                    float hpLoss = Mathf.Max(0f, effDmg - armorAbsorb * 0.5f);
                    NetHealth.Value = Mathf.Max(0f, NetHealth.Value - hpLoss);
                    if (NetHealth.Value <= 0f) NetIsAlive.Value = false;

                    ReceiveDamageFromServerClientRpc(rawDamage, hitPoint, hitNormal, isHeadshot, wLabel, aName, aPos, aCid);
                }
            }
            else if (NetworkMatchState.Instance != null)
            {
                NetworkMatchState.Instance.RequestDamageAvatarRpc(
                    NetworkObjectId,
                    rawDamage,
                    hitPoint,
                    hitNormal,
                    isHeadshot,
                    attacker != null ? attacker.EquippedWeaponLabel : string.Empty);
            }
        }

        public void ReceiveExplosionDamage(float rawDamage, float distance)
        {
            ReceiveDamage(rawDamage, transform.position, Vector3.up, false, null);
        }
    }
}
