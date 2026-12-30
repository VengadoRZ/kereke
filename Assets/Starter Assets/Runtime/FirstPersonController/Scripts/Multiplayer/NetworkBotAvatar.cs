using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Replica en red cada BotAgent del Host hacia todos los Clientes (cuerpo 3ra persona,
    /// animaciones, arma en mano, hitboxes para dispararle, marcador y killfeed).
    /// </summary>
    public class NetworkBotAvatar : NetworkBehaviour, ICombatant
    {
        public static readonly List<NetworkBotAvatar> ActiveBots = new List<NetworkBotAvatar>();

        public NetworkVariable<bool> NetActive = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<Vector3> NetPosition = new NetworkVariable<Vector3>(Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<float> NetYaw = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<float> NetPitch = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<float> NetMoveX = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<float> NetMoveZ = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<float> NetSpeed = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<bool> NetGrounded = new NetworkVariable<bool>(true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<FixedString64Bytes> NetBotName = new NetworkVariable<FixedString64Bytes>("Bot", NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<int> NetTeam = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<bool> NetIsAlive = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<float> NetHealth = new NetworkVariable<float>(100f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<float> NetArmor = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<bool> NetHasHelmet = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<bool> NetHasDefuseKit = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<bool> NetCarriesC4 = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<int> NetMoney = new NetworkVariable<int>(800, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<FixedString64Bytes> NetWeaponName = new NetworkVariable<FixedString64Bytes>("Mark 23", NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<int> NetKills = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<int> NetDeaths = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<int> NetAssists = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<int> NetTotalDamage = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<int> NetRoundKills = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<int> NetRoundDamage = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<int> NetMvpCount = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public bool IsBotActiveInMatch => IsSpawned && NetActive.Value;
        public BotAgent ServerBot => _serverBot;

        public PlayerTeam Team => (PlayerTeam)Mathf.Clamp(NetTeam.Value, 0, 1);
        public bool IsAlive => NetActive.Value && NetIsAlive.Value;
        public Transform Transform => transform;
        public Vector3 AimOrigin => transform.position + Vector3.up * 1.48f;
        public string DisplayName => NetBotName.Value.ToString();
        public int Kills => NetKills.Value;
        public int Deaths => NetDeaths.Value;
        public int Assists => NetAssists.Value;
        public int TotalDamage => NetTotalDamage.Value;
        public int RoundKills => NetRoundKills.Value;
        public int RoundDamage => NetRoundDamage.Value;
        public int MvpCount => NetMvpCount.Value;
        public int CurrentMoney => NetMoney.Value;
        public string EquippedWeaponLabel => NetWeaponName.Value.ToString();

        private BotAgent _serverBot;
        private float _lastPushTime;

        private GameObject _visualModel;
        private GameObject _heldWeaponVisual;
        private Animator _animator;
        private CapsuleCollider _bodyCollider;
        private SphereCollider _headCollider;
        private Transform _headBone;
        private Transform _rightHand;
        private readonly TacticalThirdPersonRig _thirdPersonRig = new TacticalThirdPersonRig();
        private PlayerTeam? _builtTeam;
        private string _builtWeaponName = string.Empty;

        private int _animIDMoveX;
        private int _animIDMoveZ;
        private int _animIDSpeed;
        private int _animIDGrounded;
        private int _animIDCrouched;
        private int _animIDDie;
        private bool _wasAliveClient = true;
        private Vector3 _prevClientPos;
        private bool _hasPrevClientPos;
        private float _clientFootstepDist;
        private int _clientStepIndex;

        public void BindBot(BotAgent bot)
        {
            _serverBot = bot;
            if (bot != null)
            {
                bot.NetworkAvatar = this;
                if (IsServer) PushFromServerBot(true);
            }
        }

        public void SetServerActive(bool active)
        {
            if (IsServer && IsSpawned)
            {
                NetActive.Value = active;
            }
        }

        public override void OnNetworkSpawn()
        {
            if (!ActiveBots.Contains(this)) ActiveBots.Add(this);
            gameObject.name = $"NetBot_{NetworkObjectId}";

            _animIDMoveX = Animator.StringToHash("MoveX");
            _animIDMoveZ = Animator.StringToHash("MoveZ");
            _animIDSpeed = Animator.StringToHash("Speed");
            _animIDGrounded = Animator.StringToHash("IsGrounded");
            _animIDCrouched = Animator.StringToHash("IsCrouched");
            _animIDDie = Animator.StringToHash("Die");

            if (!IsServer)
            {
                SetupClientColliders();
                RebuildClientVisualIfNeeded();
                NetActive.OnValueChanged += (_, _) => ApplyClientVisibility();
                NetTeam.OnValueChanged += (_, _) => RebuildClientVisualIfNeeded();
                NetWeaponName.OnValueChanged += (_, _) => RebuildClientHeldWeapon();
                NetIsAlive.OnValueChanged += (_, _) => ApplyClientVisibility();
                NetBotName.OnValueChanged += (_, n) => { gameObject.name = $"NetBot_{n}"; };
            }
        }

        public override void OnNetworkDespawn()
        {
            ActiveBots.Remove(this);
        }

        private void Update()
        {
            if (!IsSpawned) return;

            if (IsServer)
            {
                PushFromServerBot(false);
            }
            else
            {
                UpdateClientVisual();
            }
        }

        private void PushFromServerBot(bool force)
        {
            if (_serverBot == null || !_serverBot.gameObject.activeInHierarchy)
            {
                if (NetActive.Value) NetActive.Value = false;
                return;
            }

            if (!force && Time.unscaledTime - _lastPushTime < 0.025f) return;
            _lastPushTime = Time.unscaledTime;

            if (!NetActive.Value) NetActive.Value = true;
            Vector3 p = _serverBot.transform.position;
            if ((NetPosition.Value - p).sqrMagnitude > 0.0001f) NetPosition.Value = p;
            float yaw = _serverBot.transform.eulerAngles.y;
            if (Mathf.Abs(Mathf.DeltaAngle(NetYaw.Value, yaw)) > 0.5f) NetYaw.Value = yaw;
            float pitch = _serverBot.GetAimPitchDeg();
            if (Mathf.Abs(NetPitch.Value - pitch) > 0.4f) NetPitch.Value = pitch;

            _serverBot.GetNetworkAnimState(out float mx, out float mz, out float spd, out bool grd);
            NetMoveX.Value = mx;
            NetMoveZ.Value = mz;
            NetSpeed.Value = spd;
            if (NetGrounded.Value != grd) NetGrounded.Value = grd;

            string bName = _serverBot.DisplayName ?? "Bot";
            if (NetBotName.Value.ToString() != bName) NetBotName.Value = bName;
            int teamInt = (int)_serverBot.Team;
            if (NetTeam.Value != teamInt) NetTeam.Value = teamInt;
            if (NetIsAlive.Value != _serverBot.IsAlive) NetIsAlive.Value = _serverBot.IsAlive;
            if (Mathf.Abs(NetHealth.Value - _serverBot.Health) > 0.1f) NetHealth.Value = _serverBot.Health;
            if (Mathf.Abs(NetArmor.Value - _serverBot.Armor) > 0.1f) NetArmor.Value = _serverBot.Armor;
            if (NetHasHelmet.Value != _serverBot.HasHelmet) NetHasHelmet.Value = _serverBot.HasHelmet;
            if (NetHasDefuseKit.Value != _serverBot.HasDefuseKit) NetHasDefuseKit.Value = _serverBot.HasDefuseKit;
            if (NetCarriesC4.Value != _serverBot.CarriesC4) NetCarriesC4.Value = _serverBot.CarriesC4;
            if (NetMoney.Value != _serverBot.Money) NetMoney.Value = _serverBot.Money;

            string wName = _serverBot.EquippedWeaponLabel ?? "Mark 23";
            if (NetWeaponName.Value.ToString() != wName) NetWeaponName.Value = wName;

            if (NetKills.Value != _serverBot.Kills) NetKills.Value = _serverBot.Kills;
            if (NetDeaths.Value != _serverBot.Deaths) NetDeaths.Value = _serverBot.Deaths;
            if (NetAssists.Value != _serverBot.Assists) NetAssists.Value = _serverBot.Assists;
            if (NetTotalDamage.Value != _serverBot.TotalDamage) NetTotalDamage.Value = _serverBot.TotalDamage;
            if (NetRoundKills.Value != _serverBot.RoundKills) NetRoundKills.Value = _serverBot.RoundKills;
            if (NetRoundDamage.Value != _serverBot.RoundDamage) NetRoundDamage.Value = _serverBot.RoundDamage;
            if (NetMvpCount.Value != _serverBot.MvpCount) NetMvpCount.Value = _serverBot.MvpCount;
        }

        private void SetupClientColliders()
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

        private void RebuildClientVisualIfNeeded()
        {
            if (IsServer) return;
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
            _headCollider = null;

            GameObject tpl = mm.GetCharacterTemplate(t);
            if (tpl == null) return;

            _visualModel = Instantiate(tpl, transform);
            _visualModel.name = t == PlayerTeam.Terrorist ? "NetBotVisual_T" : "NetBotVisual_CT";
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
            _thirdPersonRig.BindFromVisual(_visualModel);

            if (_headBone != null)
            {
                var headGo = new GameObject("NetBotHeadHitbox");
                headGo.transform.SetParent(_headBone, false);
                headGo.transform.localPosition = new Vector3(0f, 0.09f, 0.02f);
                _headCollider = headGo.AddComponent<SphereCollider>();
                _headCollider.radius = 0.14f;
                var hh = headGo.AddComponent<DamageHitbox>();
                hh.ownerComponent = this;
                hh.isHead = true;
                hh.damageMultiplier = 2.6f;
            }

            RebuildClientHeldWeapon();
            ApplyClientVisibility();
        }

        private void RebuildClientHeldWeapon()
        {
            if (IsServer || _visualModel == null) return;
            var mm = MatchRoundManager.Instance;
            if (mm == null) return;

            string wName = NetWeaponName.Value.ToString();
            if (_builtWeaponName == wName && _heldWeaponVisual != null) return;
            _builtWeaponName = wName;

            if (_heldWeaponVisual != null)
            {
                Destroy(_heldWeaponVisual);
                _heldWeaponVisual = null;
            }

            int slot = wName == "Mark 23" ? 2 : 1;
            GameObject tpl = mm.ResolveWeaponVisualTemplatePublic(slot, wName);
            if (tpl == null) return;

            _heldWeaponVisual = Instantiate(tpl, _visualModel.transform);
            _heldWeaponVisual.SetActive(true);
            foreach (var r in _heldWeaponVisual.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = true;
            }
        }

        private void ApplyClientVisibility()
        {
            bool active = NetActive.Value;
            bool alive = NetIsAlive.Value;

            // Mantener el cuerpo muerto tirado en el piso igual que en el Host mientras la ronda sigue
            if (_visualModel != null)
            {
                _visualModel.SetActive(active);
                if (active && _animator != null)
                {
                    if (!alive && _wasAliveClient)
                    {
                        _animator.SetFloat(_animIDSpeed, 0f);
                        _animator.SetFloat(_animIDMoveX, 0f);
                        _animator.SetFloat(_animIDMoveZ, 0f);
                        _animator.SetTrigger(_animIDDie);
                    }
                    else if (alive && !_wasAliveClient)
                    {
                        _animator.Rebind();
                        _animator.Update(0f);
                    }
                }
            }
            _wasAliveClient = active && alive;

            bool hitActive = active && alive;
            if (_bodyCollider != null) _bodyCollider.enabled = hitActive;
            if (_headCollider != null) _headCollider.enabled = hitActive;
            if (_heldWeaponVisual != null) _heldWeaponVisual.SetActive(hitActive);
        }

        private void UpdateClientVisual()
        {
            if (_visualModel == null) RebuildClientVisualIfNeeded();
            ApplyClientVisibility();
            if (!NetActive.Value || !NetIsAlive.Value)
            {
                _hasPrevClientPos = false;
                _clientFootstepDist = 0f;
                return;
            }

            Vector3 nextPos = Vector3.Lerp(transform.position, NetPosition.Value, Time.deltaTime * 20f);
            if (_hasPrevClientPos && NetGrounded.Value && NetSpeed.Value > 2.2f)
            {
                float horizMove = new Vector2(nextPos.x - _prevClientPos.x, nextPos.z - _prevClientPos.z).magnitude;
                _clientFootstepDist += horizMove;
                if (_clientFootstepDist >= 2.0f)
                {
                    _clientFootstepDist = 0f;
                    var mm = MatchRoundManager.Instance;
                    AudioClip stepClip = null;
                    if (mm != null && mm.botFootstepClips != null && mm.botFootstepClips.Length > 0)
                    {
                        stepClip = mm.botFootstepClips[Random.Range(0, mm.botFootstepClips.Length)];
                    }
                    if (stepClip == null) stepClip = TacticalCombatFX.GetFallbackFootstepClip(_clientStepIndex++);
                    TacticalCombatFX.PlayClip3D(stepClip, nextPos + Vector3.up * 0.1f, 0.54f * TacticalAudioSettings.StepsVolume, 2.0f, 22.0f, Random.Range(0.92f, 1.08f));
                }
            }
            else if (NetSpeed.Value <= 2.2f)
            {
                _clientFootstepDist = 0f;
            }
            _prevClientPos = nextPos;
            _hasPrevClientPos = true;

            transform.position = nextPos;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, NetYaw.Value, 0f), Time.deltaTime * 20f);

            if (_animator != null)
            {
                _animator.SetFloat(_animIDMoveX, NetMoveX.Value, 0.08f, Time.deltaTime);
                _animator.SetFloat(_animIDMoveZ, NetMoveZ.Value, 0.08f, Time.deltaTime);
                _animator.SetFloat(_animIDSpeed, NetSpeed.Value, 0.08f, Time.deltaTime);
                _animator.SetBool(_animIDGrounded, NetGrounded.Value);
                _animator.SetBool(_animIDCrouched, false);
            }
        }

        private void LateUpdate()
        {
            if (IsServer || !IsSpawned || !NetActive.Value || !NetIsAlive.Value || _visualModel == null) return;
            _thirdPersonRig.ApplyPosture(transform, NetPitch.Value);
            bool hasRifle = !string.Equals(NetWeaponName.Value.ToString(), "Mark 23", System.StringComparison.OrdinalIgnoreCase);
            _thirdPersonRig.ApplyWeaponAndArmIK(transform, _heldWeaponVisual, hasRifle, NetPitch.Value);
        }

        private static Transform FindBone(Transform root, string containsName)
        {
            if (root == null) return null;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.IndexOf(containsName, System.StringComparison.OrdinalIgnoreCase) >= 0) return t;
            }
            return null;
        }

        public void RecordKill() { if (IsServer) _serverBot?.RecordKill(); }
        public void RecordDeath() { if (IsServer) _serverBot?.RecordDeath(); }
        public void RecordAssist() { if (IsServer) _serverBot?.RecordAssist(); }
        public void AddRoundDamage(int dmg) { if (IsServer) _serverBot?.AddRoundDamage(dmg); }
        public void RecordMvp() { if (IsServer) _serverBot?.RecordMvp(); }
        public void ResetRoundStats() { if (IsServer) _serverBot?.ResetRoundStats(); }
        public void ResetMatchStats() { if (IsServer) _serverBot?.ResetMatchStats(); }

        public void ReceiveDamage(float rawDamage, Vector3 hitPoint, Vector3 hitNormal, bool isHeadshot, ICombatant attacker)
        {
            if (!IsAlive || rawDamage <= 0f) return;

            if (IsServer)
            {
                _serverBot?.ReceiveDamage(rawDamage, hitPoint, hitNormal, isHeadshot, attacker);
            }
            else if (NetworkMatchState.Instance != null)
            {
                string wName = attacker != null ? attacker.EquippedWeaponLabel : "M4A1";
                NetworkMatchState.Instance.RequestDamageBotRpc(NetworkObjectId, rawDamage, hitPoint, hitNormal, isHeadshot, wName);
            }
        }

        public void ReceiveExplosionDamage(float rawDamage, float distance)
        {
            ReceiveDamage(rawDamage, transform.position, Vector3.up, false, null);
        }
    }
}
