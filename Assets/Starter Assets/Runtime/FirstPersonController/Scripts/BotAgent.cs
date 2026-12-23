using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace StarterAssets
{
    public enum TerroristTacticalRole
    {
        Entry,
        Support,
        MidControl,
        Lurker,
        FakePush
    }

    /// <summary>
    /// Bot con IA para Terroristas (SOLDADO) y Policías (SWAT):
    /// respeta ronda de pistola inicial, economía para comprar M4/chaleco, dificultad configurable
    /// y suelta al suelo su arma equipada con las balas exactas al morir.
    /// </summary>
    public class BotAgent : MonoBehaviour, ICombatant
    {
        [Header("Combat Stats")]
        public float maxHealth = 100f;
        public float viewDistance = 28f;
        public float fireRate = 0.20f;
        public float rawBulletDamage = 15f;
        public float bulletSpreadDegrees = 4.5f;

        public PlayerTeam Team { get; private set; }
        public bool IsAlive { get; private set; }
        public Transform Transform => transform;
        public Vector3 AimOrigin => transform.position + Vector3.up * 1.48f;
        public string DisplayName => !string.IsNullOrEmpty(_customDisplayName) ? _customDisplayName : gameObject.name;
        private string _customDisplayName;

        public void SetBotDisplayName(string botName)
        {
            _customDisplayName = botName;
            if (!string.IsNullOrEmpty(botName))
            {
                gameObject.name = botName;
            }
        }
        public int Kills { get; private set; }
        public int Deaths { get; private set; }
        public int Assists { get; private set; }
        public int TotalDamage { get; private set; }
        public int RoundKills { get; private set; }
        public int RoundDamage { get; private set; }
        public int MvpCount { get; private set; }
        public int CurrentMoney => Money;
        public enum BotPrimaryType
        {
            None,
            M4A1,
            AK47,
            Remington870,
            L96A1
        }

        public string EquippedWeaponLabel
        {
            get
            {
                if (!HasRifle) return "Mark 23";
                switch (_primaryType)
                {
                    case BotPrimaryType.AK47: return "AK-47";
                    case BotPrimaryType.Remington870: return "Remington 870";
                    case BotPrimaryType.L96A1: return "L96A1";
                    default: return "M4A1";
                }
            }
        }

        public void RecordKill() { Kills++; RoundKills++; }
        public void RecordDeath() => Deaths++;
        public void RecordAssist() => Assists++;
        public void AddRoundDamage(int dmg)
        {
            if (dmg <= 0) return;
            RoundDamage += dmg;
            TotalDamage += dmg;
        }
        public void RecordMvp() => MvpCount++;
        public void ResetRoundStats()
        {
            RoundKills = 0;
            RoundDamage = 0;
        }
        public void ResetMatchStats()
        {
            Kills = 0;
            Deaths = 0;
            Assists = 0;
            TotalDamage = 0;
            RoundKills = 0;
            RoundDamage = 0;
            MvpCount = 0;
        }

        public float Health { get; private set; }
        public float Armor { get; private set; }
        public int Money { get; private set; } = 800;
        public bool HasRifle { get; private set; }
        public bool HasArmor { get; private set; }
        public bool HasHelmet { get; private set; }
        public bool HasDefuseKit { get; private set; }
        public bool HasHEGrenade { get; private set; }
        public bool HasFlashGrenade { get; private set; }
        public bool HasSmokeGrenade { get; private set; }
        public bool CarriesC4 => _carriesC4;
        public int ClipAmmo { get; private set; } = 12;
        public int ReserveAmmo { get; private set; } = 48;

        private MatchRoundManager _manager;
        private NavMeshAgent _agent;
        private CapsuleCollider _bodyCollider;
        private SphereCollider _headCollider;
        private Animator _animator;
        private GameObject _visualModel;
        private GameObject _rifleVisual;
        private GameObject _akmVisual;
        private GameObject _akmVisualTemplate;
        private GameObject _shotgunVisual;
        private GameObject _shotgunVisualTemplate;
        private GameObject _sniperVisual;
        private GameObject _sniperVisualTemplate;
        private GameObject _pistolVisual;
        private BotPrimaryType _primaryType = BotPrimaryType.None;
        private Transform _rightArm;
        private Transform _rightForeArm;
        private Transform _rightHand;
        private Transform _rightIdx1;
        private Transform _rightMid1;
        private Transform _rightPnk1;
        private Transform _leftArm;
        private Transform _leftForeArm;
        private Transform _leftHand;
        private Transform _leftIdx1;
        private Transform _leftMid1;
        private Transform _leftPnk1;
        private readonly System.Collections.Generic.List<BotFingerBone> _rightFingers = new System.Collections.Generic.List<BotFingerBone>();
        private readonly System.Collections.Generic.List<BotFingerBone> _leftFingers = new System.Collections.Generic.List<BotFingerBone>();

        private struct BotFingerBone
        {
            public Transform bone;
            public Transform child;
            public bool isThumb;
            public bool isIndex;
            public int segment;
        }
        private Transform _hips;
        private Vector3 _defaultHipsLocalPos;
        private Transform _spine;
        private Transform _spine2;
        private Transform _neck;
        private Transform _neck1;
        private Transform _head;
        private Transform _jaw;
        private Vector3 _neck1BaseLocalPos;
        private bool _seatSwatHead;
        private Transform _rifleMuzzle;
        private Transform _akmMuzzle;
        private Transform _shotgunMuzzle;
        private Transform _sniperMuzzle;
        private Transform _pistolMuzzle;
        private AudioSource _audioSource;
        private AudioClip _shootClip;
        private GameObject _c4WorldPrefab;

        private bool _carriesC4;
        private bool _isPlantingC4;
        private bool _isDefusingC4;
        private float _objectiveProgress;
        private float _nextBotC4ClickTime;
        private float _nextFireTime;
        private float _reloadingUntil;
        private int _burstShotsRemaining = 4;
        private float _nextDecisionTime;
        private Vector3 _patrolTarget;
        private float _fireRateMult = 1f;
        private float _reactionDelay = 0.25f;
        private float _headAimChance = 0.14f;
        private BotDifficulty _difficulty = BotDifficulty.Normal;
        private float _firstSeenEnemyTime = -10f;
        private ICombatant _lastSeenEnemy;
        private bool _diedLastRound = true;
        private Transform _assignedBombSite;
        private float _flashedUntil = -10f;
        private float _nextGrenadeTime = -10f;
        private float _hearingMult = 1.0f;
        private Vector3 _investigatePos;
        private float _investigateUntil = -10f;
        private Vector3 _lastKnownEnemyPos;
        private float _lastKnownEnemyUntil = -10f;
        private float _lastDamagedTime = -10f;
        private float _footstepDist;
        private int _botStepIndex;
        private string _pendingDamageWeapon;
        private float _pendingDamageUntil;
        private bool _pendingWasHeadshot;
        private TerroristTacticalRole _tacticalRole = TerroristTacticalRole.Entry;
        private float _laneSign;
        private float _baseMoveSpeed = 3.5f;
        private float _roundStartDelay;
        private Vector3 _laneWaypoint;
        private bool _reachedLaneWaypoint;
        private float _tacticalPauseUntil = -10f;
        private float _nextTacticalPauseTime = -10f;
        private Vector3 _tacticalPeekDir = Vector3.forward;
        private float _personalLateralSpread;

        private int _animIDMoveX;
        private int _animIDMoveZ;
        private int _animIDSpeed;
        private int _animIDGrounded;
        private int _animIDCrouched;
        private int _animIDDie;

        private PlayerTeam? _configuredTeam;

        private void Awake()
        {
            _agent = gameObject.AddComponent<NavMeshAgent>();
            _agent.speed = 3.5f;
            _agent.angularSpeed = 420f;
            _agent.acceleration = 14f;
            _agent.stoppingDistance = 0.35f;
            _agent.radius = 0.34f;
            _agent.height = 1.80f;
            _agent.autoBraking = true;

            _bodyCollider = gameObject.AddComponent<CapsuleCollider>();
            _bodyCollider.center = new Vector3(0f, 0.78f, 0f);
            _bodyCollider.radius = 0.28f;
            _bodyCollider.height = 1.42f;
            var bodyHit = gameObject.AddComponent<DamageHitbox>();
            bodyHit.ownerComponent = this;
            bodyHit.isHead = false;
            bodyHit.damageMultiplier = 1f;

            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.spatialBlend = 0.85f;
            _audioSource.minDistance = 3f;
            _audioSource.maxDistance = 36f;
            _audioSource.playOnAwake = false;

            _animIDMoveX = Animator.StringToHash("MoveX");
            _animIDMoveZ = Animator.StringToHash("MoveZ");
            _animIDSpeed = Animator.StringToHash("Speed");
            _animIDGrounded = Animator.StringToHash("IsGrounded");
            _animIDCrouched = Animator.StringToHash("IsCrouched");
            _animIDDie = Animator.StringToHash("Die");
        }

        public void SetAkmVisualTemplate(GameObject akmTemplate)
        {
            _akmVisualTemplate = akmTemplate;
        }

        public void SetExtraPrimaryVisualTemplates(GameObject shotgunTemplate, GameObject sniperTemplate)
        {
            _shotgunVisualTemplate = shotgunTemplate;
            _sniperVisualTemplate = sniperTemplate;
        }

        public void ConfigureForTeam(
            PlayerTeam team,
            int botNumber,
            MatchRoundManager manager,
            GameObject visualTemplate,
            GameObject rifleTemplate,
            GameObject pistolTemplate,
            AudioClip shootClip,
            GameObject c4WorldPrefab,
            RuntimeAnimatorController animCtrl)
        {
            _manager = manager;
            _shootClip = shootClip;
            _c4WorldPrefab = c4WorldPrefab;

            if (_configuredTeam == team && _visualModel != null) return;
            _configuredTeam = team;
            Team = team;
            gameObject.name = !string.IsNullOrEmpty(_customDisplayName)
                ? _customDisplayName
                : (team == PlayerTeam.Terrorist ? $"Bot_T_{botNumber}" : $"Bot_CT_{botNumber}");

            if (_visualModel != null)
            {
                _visualModel.SetActive(false);
                Destroy(_visualModel);
                _visualModel = null;
            }
            _headCollider = null;
            _rifleVisual = null;
            _akmVisual = null;
            _shotgunVisual = null;
            _sniperVisual = null;
            _pistolVisual = null;
            _rifleMuzzle = null;
            _akmMuzzle = null;
            _shotgunMuzzle = null;
            _sniperMuzzle = null;
            _pistolMuzzle = null;

            if (visualTemplate != null)
            {
                _visualModel = Instantiate(visualTemplate, transform);
                _visualModel.name = team == PlayerTeam.Terrorist ? "Visual_Terrorist" : "Visual_SWAT";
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
                    if (animCtrl != null && _animator.runtimeAnimatorController == null)
                    {
                        _animator.runtimeAnimatorController = animCtrl;
                    }
                    _animator.applyRootMotion = false;
                    _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                }

                Transform headBone = FindBoneContaining(_visualModel.transform, "Head");
                _hips = FindBoneContaining(_visualModel.transform, "Hips");
                _defaultHipsLocalPos = _hips != null ? _hips.localPosition : Vector3.zero;
                _head = headBone;
                _jaw = FindBoneContaining(_visualModel.transform, "Jaw");
                _neck = FindBoneContaining(_visualModel.transform, "Neck");
                _neck1 = FindBoneContaining(_visualModel.transform, "Neck1");
                _spine = FindBoneContaining(_visualModel.transform, "Spine");
                _spine2 = FindBoneContaining(_visualModel.transform, "Spine2");
                _seatSwatHead = false;
                if (_neck1 != null)
                {
                    foreach (var smr in _visualModel.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        if (smr.name.IndexOf("Soldier_head", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            _seatSwatHead = true;
                            _neck1BaseLocalPos = _neck1.localPosition;
                            break;
                        }
                    }
                }
                if (headBone != null)
                {
                    var headGo = new GameObject("BotHeadHitbox");
                    headGo.transform.SetParent(headBone, false);
                    headGo.transform.localPosition = new Vector3(0f, 0.09f, 0.02f);
                    _headCollider = headGo.AddComponent<SphereCollider>();
                    _headCollider.radius = 0.14f;
                    var hh = headGo.AddComponent<DamageHitbox>();
                    hh.ownerComponent = this;
                    hh.isHead = true;
                    hh.damageMultiplier = 2.5f;
                }

                _rightArm = FindBoneContaining(_visualModel.transform, "RightArm");
                _rightForeArm = FindBoneContaining(_visualModel.transform, "RightForeArm");
                _rightHand = FindBoneContaining(_visualModel.transform, "RightHand");
                _rightIdx1 = FindBoneContaining(_visualModel.transform, "RightHandIndex1");
                _rightMid1 = FindBoneContaining(_visualModel.transform, "RightHandMiddle1");
                _rightPnk1 = FindBoneContaining(_visualModel.transform, "RightHandPinky1");

                _leftArm = FindBoneContaining(_visualModel.transform, "LeftArm");
                _leftForeArm = FindBoneContaining(_visualModel.transform, "LeftForeArm");
                _leftHand = FindBoneContaining(_visualModel.transform, "LeftHand");
                _leftIdx1 = FindBoneContaining(_visualModel.transform, "LeftHandIndex1");
                _leftMid1 = FindBoneContaining(_visualModel.transform, "LeftHandMiddle1");
                _leftPnk1 = FindBoneContaining(_visualModel.transform, "LeftHandPinky1");

                CollectBotFingers(_rightHand, _rightFingers);
                CollectBotFingers(_leftHand, _leftFingers);

                if (rifleTemplate != null && _rightHand != null)
                {
                    _rifleVisual = Instantiate(rifleTemplate, _visualModel.transform);
                    _rifleVisual.name = "Bot_M4_Visual";
                    foreach (var t in _rifleVisual.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == "BotMuzzle") { _rifleMuzzle = t; break; }
                    }
                }
                if (_akmVisualTemplate != null && _rightHand != null)
                {
                    _akmVisual = Instantiate(_akmVisualTemplate, _visualModel.transform);
                    _akmVisual.name = "Bot_AKM_Visual";
                    foreach (var t in _akmVisual.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == "BotMuzzle") { _akmMuzzle = t; break; }
                    }
                }
                if (_shotgunVisualTemplate != null && _rightHand != null)
                {
                    _shotgunVisual = Instantiate(_shotgunVisualTemplate, _visualModel.transform);
                    _shotgunVisual.name = "Bot_Shotgun_Visual";
                    foreach (var t in _shotgunVisual.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == "BotMuzzle") { _shotgunMuzzle = t; break; }
                    }
                }
                if (_sniperVisualTemplate != null && _rightHand != null)
                {
                    _sniperVisual = Instantiate(_sniperVisualTemplate, _visualModel.transform);
                    _sniperVisual.name = "Bot_Sniper_Visual";
                    foreach (var t in _sniperVisual.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == "BotMuzzle") { _sniperMuzzle = t; break; }
                    }
                }
                if (pistolTemplate != null && _rightHand != null)
                {
                    _pistolVisual = Instantiate(pistolTemplate, _visualModel.transform);
                    _pistolVisual.name = "Bot_Pistol_Visual";
                    foreach (var t in _pistolVisual.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == "BotMuzzle") { _pistolMuzzle = t; break; }
                    }
                }
            }
        }

        public void ResetMatchEconomy()
        {
            Money = 800;
            HasRifle = false;
            _primaryType = BotPrimaryType.None;
            HasArmor = false;
            HasHelmet = false;
            HasDefuseKit = false;
            HasHEGrenade = false;
            HasFlashGrenade = false;
            HasSmokeGrenade = false;
            Armor = 0f;
            ClipAmmo = 12;
            ReserveAmmo = 48;
            _diedLastRound = true;
        }

        public void SetPendingDamageWeapon(string weaponName)
        {
            _pendingDamageWeapon = weaponName;
            _pendingDamageUntil = Time.time + 0.15f;
        }

        public void ApplyFlashBlind(float duration)
        {
            _flashedUntil = Mathf.Max(_flashedUntil, Time.time + Mathf.Max(0.2f, duration));
        }

        public void AddMoney(int amount)
        {
            Money = Mathf.Clamp(Money + amount, 0, WeaponManager.MaxMoney);
        }

        public void PrepareAndSpawnForRound(Vector3 spawnPos, Quaternion spawnRot, bool carriesC4, BotDifficulty difficulty, bool isPistolRound)
        {
            ApplyDifficulty(difficulty);

            if (isPistolRound || _diedLastRound)
            {
                HasRifle = false;
                _primaryType = BotPrimaryType.None;
                HasArmor = false;
                HasHelmet = false;
                HasDefuseKit = false;
                HasHEGrenade = false;
                HasFlashGrenade = false;
                HasSmokeGrenade = false;
                Armor = 0f;
                ClipAmmo = 12;
                ReserveAmmo = 48;
            }

            if (!isPistolRound)
            {
                if (!HasRifle)
                {
                    int riflePrice = Team == PlayerTeam.Terrorist ? WeaponManager.PriceAKM : WeaponManager.PriceM4A1;
                    float roll = Random.value;
                    if (!carriesC4 && _sniperVisual != null && Money >= WeaponManager.PriceL96A1 && roll < 0.20f)
                    {
                        Money -= WeaponManager.PriceL96A1;
                        HasRifle = true;
                        _primaryType = BotPrimaryType.L96A1;
                    }
                    else if (Money >= riflePrice)
                    {
                        if (_shotgunVisual != null && roll >= 0.78f)
                        {
                            Money -= WeaponManager.PriceRemington870;
                            HasRifle = true;
                            _primaryType = BotPrimaryType.Remington870;
                        }
                        else
                        {
                            Money -= riflePrice;
                            HasRifle = true;
                            _primaryType = (Team == PlayerTeam.Terrorist && _akmVisual != null)
                                ? BotPrimaryType.AK47
                                : BotPrimaryType.M4A1;
                        }
                    }
                    else if (_shotgunVisual != null && Money >= WeaponManager.PriceRemington870 && roll < 0.55f)
                    {
                        Money -= WeaponManager.PriceRemington870;
                        HasRifle = true;
                        _primaryType = BotPrimaryType.Remington870;
                    }
                }
                bool wantsHelmet = difficulty != BotDifficulty.Facil || Random.value < 0.65f;
                if ((!HasArmor || Armor < 65f))
                {
                    if (wantsHelmet && Money >= WeaponManager.PriceArmorHelmet)
                    {
                        Money -= WeaponManager.PriceArmorHelmet;
                        HasArmor = true;
                        HasHelmet = true;
                        Armor = 100f;
                    }
                    else if (Money >= WeaponManager.PriceArmor)
                    {
                        Money -= WeaponManager.PriceArmor;
                        HasArmor = true;
                        Armor = 100f;
                    }
                }
                else if (wantsHelmet && !HasHelmet && Money >= WeaponManager.PriceHelmetUpgrade)
                {
                    Money -= WeaponManager.PriceHelmetUpgrade;
                    HasHelmet = true;
                    Armor = 100f;
                }

                if (Team == PlayerTeam.CounterTerrorist && !HasDefuseKit && Money >= WeaponManager.PriceDefuseKit)
                {
                    float kitChance = difficulty == BotDifficulty.Dificil ? 0.85f : (difficulty == BotDifficulty.Normal ? 0.55f : 0.25f);
                    if (Random.value < kitChance)
                    {
                        Money -= WeaponManager.PriceDefuseKit;
                        HasDefuseKit = true;
                    }
                }
                float nadeChance = difficulty == BotDifficulty.Dificil ? 0.70f : (difficulty == BotDifficulty.Normal ? 0.45f : 0.22f);
                if (!HasHEGrenade && Money >= WeaponManager.PriceHE && Random.value < nadeChance)
                {
                    Money -= WeaponManager.PriceHE;
                    HasHEGrenade = true;
                }
                if (!HasFlashGrenade && Money >= WeaponManager.PriceFlash && Random.value < nadeChance * 0.85f)
                {
                    Money -= WeaponManager.PriceFlash;
                    HasFlashGrenade = true;
                }
                if (!HasSmokeGrenade && Money >= WeaponManager.PriceSmoke && Random.value < nadeChance * 0.78f)
                {
                    Money -= WeaponManager.PriceSmoke;
                    HasSmokeGrenade = true;
                }
            }

            ClipAmmo = GetMaxClipAmmo();
            ReserveAmmo = GetDefaultReserveAmmo();

            _assignedBombSite = (_manager != null && _manager.RoundAttackSite != null && (carriesC4 || Random.value < 0.72f))
                ? _manager.RoundAttackSite
                : ((_manager != null && _manager.bombSiteB != null && Random.value < 0.5f)
                    ? _manager.bombSiteB
                    : (_manager != null ? _manager.bombSiteA : null));
            _flashedUntil = -10f;
            _nextGrenadeTime = Time.time + Random.Range(3.5f, 8.5f);
            _investigateUntil = -10f;
            _lastKnownEnemyUntil = -10f;
            _footstepDist = 0f;
            _pendingDamageWeapon = null;
            _pendingWasHeadshot = false;
            _tacticalRole = TerroristTacticalRole.Entry;
            _laneSign = 0f;
            _baseMoveSpeed = 3.5f * Random.Range(0.91f, 1.09f);
            _roundStartDelay = Random.Range(0.0f, 0.45f);
            _reachedLaneWaypoint = false;
            _tacticalPauseUntil = -10f;
            _nextTacticalPauseTime = Time.time + Random.Range(3.5f, 7.0f);
            _personalLateralSpread = Random.Range(-1.8f, 1.8f);
            if (_agent != null)
            {
                _agent.speed = _baseMoveSpeed;
                _agent.avoidancePriority = 30 + ((_botStepIndex * 11 + Random.Range(0, 19)) % 50);
            }

            IsAlive = true;
            _diedLastRound = false;
            Health = maxHealth;
            _carriesC4 = carriesC4;
            _isPlantingC4 = false;
            _isDefusingC4 = false;
            _objectiveProgress = 0f;
            _reloadingUntil = 0f;
            _burstShotsRemaining = GetBurstLength();
            _nextFireTime = Time.time + Random.Range(0.4f, 0.9f);
            _nextDecisionTime = 0f;
            _lastSeenEnemy = null;

            if (_bodyCollider != null) _bodyCollider.enabled = true;
            if (_headCollider != null) _headCollider.enabled = true;
            RefreshBotWeaponVisuals();

            if (_agent != null)
            {
                _agent.enabled = true;
                Vector3 navPos = spawnPos;
                if (NavMesh.SamplePosition(spawnPos, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
                {
                    navPos = hit.position;
                }
                _agent.Warp(navPos);
                _agent.isStopped = false;
                spawnPos = navPos;
            }
            transform.SetPositionAndRotation(spawnPos, spawnRot);

            if (_animator != null)
            {
                _animator.Rebind();
                _animator.Update(0f);
                _animator.SetBool(_animIDGrounded, true);
                _animator.SetBool(_animIDCrouched, false);
            }

            PickNewPatrolPoint();
        }

        public void ConfigureTerroristTactics(TerroristTacticalRole role, float laneSign)
        {
            _tacticalRole = role;
            _laneSign = laneSign;
            _reachedLaneWaypoint = false;

            Transform mainSite = _manager != null ? _manager.RoundAttackSite : null;
            Transform offSite = (_manager != null && mainSite == _manager.bombSiteA && _manager.bombSiteB != null)
                ? _manager.bombSiteB
                : (_manager != null ? _manager.bombSiteA : null);

            switch (role)
            {
                case TerroristTacticalRole.Lurker:
                case TerroristTacticalRole.FakePush:
                    _assignedBombSite = offSite != null ? offSite : mainSite;
                    break;
                default:
                    _assignedBombSite = mainSite != null ? mainSite : offSite;
                    break;
            }

            float speedMult = 1f;
            switch (role)
            {
                case TerroristTacticalRole.Entry:
                    _roundStartDelay = Random.Range(0.0f, 0.30f);
                    speedMult = 1.05f;
                    break;
                case TerroristTacticalRole.FakePush:
                    _roundStartDelay = Random.Range(0.05f, 0.45f);
                    speedMult = 1.04f;
                    break;
                case TerroristTacticalRole.MidControl:
                    _roundStartDelay = Random.Range(0.25f, 0.65f);
                    speedMult = 1.0f;
                    break;
                case TerroristTacticalRole.Lurker:
                    _roundStartDelay = Random.Range(0.55f, 1.15f);
                    speedMult = 0.92f;
                    break;
                default: // Support / C4 carrier
                    _roundStartDelay = Random.Range(0.75f, 1.45f);
                    speedMult = _carriesC4 ? 0.97f : 1.0f;
                    break;
            }

            _baseMoveSpeed = 3.5f * Random.Range(0.92f, 1.08f) * speedMult;
            if (_agent != null)
            {
                _agent.speed = _baseMoveSpeed;
            }

            _laneWaypoint = ComputeLaneWaypoint(role, laneSign, mainSite, offSite);
            _patrolTarget = _laneWaypoint;
            _nextDecisionTime = Time.time + Random.Range(1.5f, 2.8f);
        }

        private Vector3 ComputeLaneWaypoint(TerroristTacticalRole role, float laneSign, Transform mainSite, Transform offSite)
        {
            Vector3 origin = (_manager != null && _manager.terroristSpawn != null)
                ? _manager.terroristSpawn.position
                : transform.position;

            Vector3 targetPos = origin;
            float lerpT = 0.52f;
            float lateralDist = laneSign * Random.Range(5.5f, 9.5f);

            if (role == TerroristTacticalRole.MidControl)
            {
                Vector3 ctPos = (_manager != null && _manager.ctSpawn != null)
                    ? _manager.ctSpawn.position
                    : (mainSite != null ? mainSite.position : origin);
                targetPos = Vector3.Lerp(origin, ctPos, 0.48f);
                lateralDist = laneSign * Random.Range(2.5f, 5.0f);
            }
            else if (role == TerroristTacticalRole.Lurker || role == TerroristTacticalRole.FakePush)
            {
                Vector3 refPos = offSite != null ? offSite.position : (mainSite != null ? mainSite.position : origin);
                targetPos = Vector3.Lerp(origin, refPos, 0.55f);
                lateralDist = laneSign * Random.Range(3.5f, 6.5f);
            }
            else if (mainSite != null)
            {
                lerpT = Random.Range(0.42f, 0.62f);
                targetPos = Vector3.Lerp(origin, mainSite.position, lerpT);
            }
            else if (_manager != null && _manager.ctSpawn != null)
            {
                lerpT = Random.Range(0.38f, 0.68f);
                targetPos = Vector3.Lerp(origin, _manager.ctSpawn.position, lerpT);
            }

            Vector3 dir = targetPos - origin;
            dir.y = 0f;
            Vector3 side = dir.sqrMagnitude > 1e-4f
                ? Vector3.Cross(Vector3.up, dir.normalized)
                : transform.right;

            Vector3 candidate = ClampArena(targetPos + side * lateralDist);
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 6.0f, NavMesh.AllAreas))
            {
                return hit.position;
            }
            return candidate;
        }

        private void ApplyDifficulty(BotDifficulty diff)
        {
            _difficulty = diff;
            switch (diff)
            {
                case BotDifficulty.Facil:
                    bulletSpreadDegrees = 5.2f;
                    rawBulletDamage = 14f;
                    _fireRateMult = 1.38f;
                    _reactionDelay = 0.42f;
                    _hearingMult = 0.70f;
                    _headAimChance = 0.04f;
                    break;
                case BotDifficulty.Dificil:
                    bulletSpreadDegrees = 0.55f;
                    rawBulletDamage = 24f;
                    _fireRateMult = 0.65f;
                    _reactionDelay = 0.04f;
                    _hearingMult = 1.45f;
                    _headAimChance = 0.28f;
                    break;
                default:
                    bulletSpreadDegrees = 1.65f;
                    rawBulletDamage = 20f;
                    _fireRateMult = 0.85f;
                    _reactionDelay = 0.12f;
                    _hearingMult = 1.15f;
                    _headAimChance = 0.14f;
                    break;
            }
        }

        private void Update()
        {
            if (!IsAlive || _manager == null || !_manager.IsMatchStarted || _manager.Phase != RoundPhase.Playing)
            {
                if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
                {
                    _agent.isStopped = true;
                }
                UpdateAnimatorLocomotion(Vector3.zero);
                return;
            }

            if (Time.time < _flashedUntil)
            {
                _lastSeenEnemy = null;
                if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
                {
                    _agent.isStopped = true;
                }
                UpdateAnimatorLocomotion(Vector3.zero);
                return;
            }

            if (TryPickupTouchingWeapon())
            {
                // Equipa el arma recogida al instante y continúa su comportamiento
            }

            ICombatant enemy = FindVisibleEnemy();
            var bomb = C4Bomb.Instance;
            bool bombActive = bomb != null && bomb.isPlanted && !bomb.isDefused && !bomb.isExploded;

            // Salida escalonada al iniciar la ronda para evitar salir todos pegados en fila
            if (enemy == null && _manager.PlayingStartTime > 0f && Time.time < _manager.PlayingStartTime + _roundStartDelay)
            {
                if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
                {
                    _agent.isStopped = true;
                }
                UpdateBotFootsteps(Vector3.zero);
                UpdateAnimatorLocomotion(Vector3.zero);
                return;
            }

            if (Team == PlayerTeam.CounterTerrorist && bombActive)
            {
                float distToBomb = Vector3.Distance(transform.position, bomb.transform.position);
                bool immediateThreat = enemy != null && (Vector3.Distance(transform.position, enemy.Transform.position) < 15f || Time.time - _lastDamagedTime < 1.5f);

                if (distToBomb <= 2.15f && !immediateThreat && !IsAnotherAllyDefusing())
                {
                    RunDefuseBehavior(bomb);
                    UpdateBotFootsteps(_agent.velocity);
                    UpdateAnimatorLocomotion(_agent.velocity);
                    return;
                }
                if (_isDefusingC4)
                {
                    _isDefusingC4 = false;
                    _objectiveProgress = 0f;
                }
                if (enemy == null)
                {
                    if (HasSmokeGrenade && distToBomb >= 6.5f && distToBomb <= 18.5f && !IsAnotherAllyDefusing())
                    {
                        TryThrowBotGrenade(bomb.transform.position, false, true);
                    }
                    // Si otro compañero ya está desactivando, cubrir el perímetro alrededor de la bomba
                    if (IsAnotherAllyDefusing() && distToBomb < 6.5f)
                    {
                        RunPatrolBehavior(bomb.transform.position, true);
                    }
                    else
                    {
                        MoveTo(bomb.transform.position, 1.3f);
                    }
                    UpdateBotFootsteps(_agent.velocity);
                    UpdateAnimatorLocomotion(_agent.velocity);
                    return;
                }
            }
            else if (_isDefusingC4)
            {
                _isDefusingC4 = false;
                _objectiveProgress = 0f;
            }

            // Si la C4 esta caida en el suelo, los bots Terroristas van a recogerla
            if (Team == PlayerTeam.Terrorist && !_carriesC4 && !bombActive)
            {
                var droppedC4 = DroppedWeaponPickup.FindActiveDroppedC4();
                if (droppedC4 != null && droppedC4.CanBePickedUpBy(transform) &&
                    (_manager == null || !_manager.IsC4CarriedOrPlanted(this)))
                {
                    float distToC4 = Vector3.Distance(transform.position, droppedC4.transform.position);
                    if (enemy == null || distToC4 < 12f)
                    {
                        _isPlantingC4 = false;
                        MoveTo(droppedC4.transform.position, 0.25f);
                        UpdateBotFootsteps(_agent.velocity);
                        UpdateAnimatorLocomotion(_agent.velocity);
                        return;
                    }
                }
            }

            Transform targetSite = _assignedBombSite != null ? _assignedBombSite : _manager.bombSiteA;
            if (Team == PlayerTeam.Terrorist && _carriesC4 && !bombActive && targetSite != null)
            {
                bool insideSite = _manager != null && _manager.IsPositionInsideBombSite(transform.position, out _);
                float distSite = Vector3.Distance(transform.position, targetSite.position);
                bool closeEnemy = enemy != null && Vector3.Distance(transform.position, enemy.Transform.position) < 10f;
                if (insideSite && distSite <= 2.2f && !closeEnemy)
                {
                    RunPlantBehavior();
                    UpdateBotFootsteps(_agent.velocity);
                    UpdateAnimatorLocomotion(_agent.velocity);
                    return;
                }
                _isPlantingC4 = false;
                if (enemy == null)
                {
                    if (Time.time < _tacticalPauseUntil)
                    {
                        if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
                        {
                            _agent.isStopped = true;
                        }
                        if (_tacticalPeekDir.sqrMagnitude > 1e-4f)
                        {
                            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(_tacticalPeekDir), Time.deltaTime * 6.5f);
                        }
                        UpdateBotFootsteps(Vector3.zero);
                        UpdateAnimatorLocomotion(Vector3.zero);
                        return;
                    }

                    Vector3 moveGoal = targetSite.position;
                    if (!_reachedLaneWaypoint)
                    {
                        if (Vector3.Distance(transform.position, _laneWaypoint) <= 2.8f ||
                            (_manager.PlayingStartTime > 0f && Time.time > _manager.PlayingStartTime + 12f))
                        {
                            _reachedLaneWaypoint = true;
                        }
                        else
                        {
                            moveGoal = _laneWaypoint;
                        }
                    }

                    // Si el portador va primero al sitio al inicio de la ronda, hace una breve pausa táctica para dejar pasar a los entry
                    if (_reachedLaneWaypoint && distSite > 6.5f && distSite < 16f &&
                        _manager.PlayingStartTime > 0f && Time.time < _manager.PlayingStartTime + 14f &&
                        !HasAllyCloserTo(targetSite.position, distSite - 1.5f))
                    {
                        TryTriggerTacticalPause(targetSite.position, 0.7f, 1.3f, true);
                    }
                    else if (distSite > 6f)
                    {
                        TryTriggerTacticalPause(moveGoal, 0.45f, 0.95f, false);
                    }

                    Vector3 spreadGoal = distSite > 6f ? GetSpreadDestination(moveGoal, 1.35f) : moveGoal;
                    MoveTo(spreadGoal, 0.7f);
                    UpdateBotFootsteps(_agent.velocity);
                    UpdateAnimatorLocomotion(_agent.velocity);
                    return;
                }
            }
            else
            {
                _isPlantingC4 = false;
            }

            DroppedWeaponPickup desiredGroundRifle = FindDesiredGroundRifle(enemy);
            if (desiredGroundRifle != null)
            {
                _lastSeenEnemy = enemy;
                MoveTo(desiredGroundRifle.transform.position, 0.25f);
                UpdateBotFootsteps(_agent.velocity);
                UpdateAnimatorLocomotion(_agent.velocity);
                return;
            }

            if (enemy != null)
            {
                if (enemy != _lastSeenEnemy)
                {
                    _lastSeenEnemy = enemy;
                    _firstSeenEnemyTime = Time.time;
                }
                _lastKnownEnemyPos = enemy.Transform.position;
                _lastKnownEnemyUntil = Time.time + 3.5f;
                _investigateUntil = -10f;
                RunCombatBehavior(enemy);
            }
            else
            {
                _lastSeenEnemy = null;
                if (Time.time < _lastKnownEnemyUntil && TryThrowBotGrenade(_lastKnownEnemyPos, false))
                {
                    // Granada táctica hacia la última posición vista
                }
                if (Time.time < _investigateUntil)
                {
                    float dNoise = Vector3.Distance(transform.position, _investigatePos);
                    if (dNoise <= 2.2f)
                    {
                        _investigateUntil = -10f;
                    }
                    else
                    {
                        Vector3 lookNoise = _investigatePos - transform.position;
                        lookNoise.y = 0f;
                        if (lookNoise.sqrMagnitude > 1e-4f)
                        {
                            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookNoise.normalized), Time.deltaTime * 6f);
                        }
                        MoveTo(_investigatePos, 1.4f);
                    }
                }
                else
                {
                    if (Time.time < _tacticalPauseUntil)
                    {
                        if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
                        {
                            _agent.isStopped = true;
                        }
                        if (_tacticalPeekDir.sqrMagnitude > 1e-4f)
                        {
                            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(_tacticalPeekDir), Time.deltaTime * 6.5f);
                        }
                    }
                    else
                    {
                        RunPatrolBehavior(bombActive ? bomb.transform.position : Vector3.zero, bombActive);
                    }
                }
            }

            UpdateBotFootsteps(_agent.velocity);
            UpdateAnimatorLocomotion(_agent.velocity);
        }

        public void OnHeardNoise(Vector3 worldPos, float radius)
        {
            if (!IsAlive || Time.time < _flashedUntil || _isPlantingC4 || _isDefusingC4) return;
            if (_lastSeenEnemy != null && _lastSeenEnemy.IsAlive) return;
            float dist = Vector3.Distance(transform.position, worldPos);
            if (dist <= radius * _hearingMult)
            {
                _investigatePos = ClampArena(worldPos);
                _investigateUntil = Time.time + 4.5f;
            }
        }

        private bool IsAnotherAllyDefusing()
        {
            if (_manager == null) return false;
            for (int i = 0; i < _manager.Combatants.Count; i++)
            {
                if (_manager.Combatants[i] is BotAgent other && other != this && other.IsAlive &&
                    other.Team == Team && other._isDefusingC4)
                {
                    return true;
                }
            }
            if (_manager.Combatants.Count > 0)
            {
                for (int i = 0; i < _manager.Combatants.Count; i++)
                {
                    if (_manager.Combatants[i] is WeaponManager pw && pw.IsAlive && pw.Team == Team && pw.IsDefusing)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private void UpdateBotFootsteps(Vector3 worldVelocity)
        {
            if (!IsAlive || !_agent.enabled) return;
            float horizSpeed = new Vector2(worldVelocity.x, worldVelocity.z).magnitude;
            if (horizSpeed < 2.2f)
            {
                _footstepDist = 0f;
                return;
            }
            _footstepDist += horizSpeed * Time.deltaTime;
            if (_footstepDist >= 2.05f)
            {
                _footstepDist = 0f;
                AudioClip stepClip = null;
                if (_manager != null && _manager.botFootstepClips != null && _manager.botFootstepClips.Length > 0)
                {
                    int idx = Random.Range(0, _manager.botFootstepClips.Length);
                    stepClip = _manager.botFootstepClips[idx];
                }
                if (stepClip == null)
                {
                    stepClip = TacticalCombatFX.GetFallbackFootstepClip(_botStepIndex++);
                }
                TacticalCombatFX.PlayClip3D(stepClip, transform.position + Vector3.up * 0.1f, 0.34f, 1.5f, 16.5f, Random.Range(0.92f, 1.08f));
            }
        }

        private bool TryThrowBotGrenade(Vector3 targetPos, bool preferHE, bool preferSmoke = false)
        {
            if (Time.time < _nextGrenadeTime) return false;
            float dist = Vector3.Distance(transform.position, targetPos);
            if (dist < 6.5f || dist > 22f) return false;

            GrenadeType gType;
            Vector3 aimPoint = targetPos;
            if (preferSmoke && HasSmokeGrenade)
            {
                gType = GrenadeType.Smoke;
                aimPoint = Vector3.Lerp(transform.position, targetPos, 0.58f);
            }
            else
            {
                bool useHE = preferHE ? HasHEGrenade : (HasFlashGrenade || HasHEGrenade);
                if (preferHE && !HasHEGrenade && HasFlashGrenade) useHE = false;
                if (useHE && HasHEGrenade) gType = GrenadeType.HE;
                else if (!useHE && HasFlashGrenade) gType = GrenadeType.Flash;
                else if (HasSmokeGrenade && dist >= 11f)
                {
                    gType = GrenadeType.Smoke;
                    aimPoint = Vector3.Lerp(transform.position, targetPos, 0.58f);
                }
                else return false;
            }

            // No lanzar HE/Flash si hay un aliado pegado al punto de impacto
            if (gType != GrenadeType.Smoke && _manager != null)
            {
                for (int i = 0; i < _manager.Combatants.Count; i++)
                {
                    var c = _manager.Combatants[i];
                    if (c == null || !c.IsAlive || c.Team != Team || ReferenceEquals(c, this)) continue;
                    if (Vector3.Distance(c.Transform.position, aimPoint) < 4.5f) return false;
                }
            }

            if (gType == GrenadeType.HE) HasHEGrenade = false;
            else if (gType == GrenadeType.Flash) HasFlashGrenade = false;
            else HasSmokeGrenade = false;
            _nextGrenadeTime = Time.time + 11f;

            float aimDist = Vector3.Distance(transform.position, aimPoint);
            Vector3 throwDir = ((aimPoint + Vector3.up * 0.85f) - AimOrigin).normalized;
            Vector3 vel = throwDir * Mathf.Clamp(aimDist * 1.15f, 8.5f, 15.5f) + Vector3.up * 3.8f;
            ThrownGrenade.Spawn(gType, AimOrigin + throwDir * 0.45f, vel, this, transform);

            var localPlayer = FindAnyObjectByType<WeaponManager>();
            if (localPlayer != null && localPlayer.playerTeam == Team)
            {
                TacticalWeaponAudio.PlayRadio("fireinhole", 0.48f);
            }
            return true;
        }

        private void RunCombatBehavior(ICombatant enemy)
        {
            if (_isDefusingC4 || _isPlantingC4) return;
            Vector3 toEnemy = enemy.Transform.position - transform.position;
            float dist = toEnemy.magnitude;
            toEnemy.y = 0f;
            if (toEnemy.sqrMagnitude > 1e-4f)
            {
                Quaternion targetRot = Quaternion.LookRotation(toEnemy.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 10f);
            }

            float idealDist = !HasRifle ? 7.5f : (_primaryType == BotPrimaryType.Remington870 ? 6.2f : (_primaryType == BotPrimaryType.L96A1 ? 24.0f : 10.5f));
            if (dist > idealDist)
            {
                MoveTo(enemy.Transform.position, 5.5f);
            }
            else if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                // Mantenerse firme en distancia de tiro sin menearse de lado a lado
                _agent.isStopped = true;
            }

            bool wantSmoke = dist >= 13.5f && HasSmokeGrenade && Random.value < 0.40f;
            TryThrowBotGrenade(enemy.Transform.position, dist >= 10f, wantSmoke);

            if (Time.time - _firstSeenEnemyTime >= _reactionDelay && Time.time >= _nextFireTime && Time.time >= _reloadingUntil)
            {
                FireAt(enemy);
            }
        }

        private void FireAt(ICombatant enemy)
        {
            if (_isDefusingC4 || _isPlantingC4) return;
            if (ClipAmmo <= 0)
            {
                if (ReserveAmmo > 0)
                {
                    int maxClip = GetMaxClipAmmo();
                    int take = Mathf.Min(maxClip, ReserveAmmo);
                    ClipAmmo += take;
                    ReserveAmmo -= take;
                    float reloadWait = _primaryType == BotPrimaryType.Remington870 ? 1.55f : (_primaryType == BotPrimaryType.L96A1 ? 2.4f : 1.8f);
                    _reloadingUntil = Time.time + reloadWait;
                }
                return;
            }

            ClipAmmo--;
            bool isShotgun = HasRifle && _primaryType == BotPrimaryType.Remington870;
            bool isSniper = HasRifle && _primaryType == BotPrimaryType.L96A1;
            float baseCadence = !HasRifle ? 0.36f : (isShotgun ? 0.85f : (isSniper ? 1.45f : fireRate));
            _burstShotsRemaining--;
            if (_burstShotsRemaining <= 0)
            {
                _burstShotsRemaining = GetBurstLength();
                _nextFireTime = Time.time + ((isShotgun || isSniper) ? baseCadence : Random.Range(0.45f, 0.80f)) * _fireRateMult;
            }
            else
            {
                _nextFireTime = Time.time + baseCadence * _fireRateMult;
            }

            AudioClip botClip = TacticalWeaponAudio.GetShootClip(EquippedWeaponLabel, HasRifle ? 1 : 2) ?? _shootClip;
            if (botClip != null && _audioSource != null)
            {
                float pitch = Random.Range(0.95f, 1.05f);
                float vol = !HasRifle ? 0.65f : (isSniper ? 0.92f : (isShotgun ? 0.85f : 0.78f));
                _audioSource.pitch = pitch;
                _audioSource.PlayOneShot(botClip, vol);
            }
            _manager?.BroadcastNoise(transform.position, isSniper ? 36f : 24f, Team, this);

            Vector3 origin = AimOrigin;
            bool aimHead = !isShotgun && Random.value < _headAimChance;
            Vector3 targetPt = aimHead
                ? (enemy.AimOrigin + Vector3.up * 0.14f)
                : (enemy.AimOrigin - Vector3.up * 0.08f);
            Vector3 baseDir = (targetPt - origin).normalized;
            int pellets = isShotgun ? 8 : 1;
            float spreadDeg = isShotgun ? Mathf.Max(bulletSpreadDegrees * 1.45f, 3.2f) : (isSniper ? bulletSpreadDegrees * 0.20f : bulletSpreadDegrees);
            Transform muz = GetActiveMuzzleTransform();
            Vector3 tracerStart = muz != null ? muz.position : (origin + baseDir * 0.45f);
            bool flashed = false;
            Quaternion aimRot = Quaternion.LookRotation(baseDir);

            for (int p = 0; p < pellets; p++)
            {
                Vector3 dir = aimRot * Quaternion.Euler(
                    Random.Range(-spreadDeg, spreadDeg),
                    Random.Range(-spreadDeg, spreadDeg),
                    0f) * Vector3.forward;

                Vector3 endPt = origin + dir * (isSniper ? 110f : 60f);
                var hits = Physics.RaycastAll(origin, dir, isSniper ? 110f : 60f, ~0, QueryTriggerInteraction.Ignore);
                float bestD = float.MaxValue;
                RaycastHit bestHit = default;
                bool gotHit = false;
                for (int i = 0; i < hits.Length; i++)
                {
                    var c = hits[i].collider;
                    if (c == null || c.transform.IsChildOf(transform)) continue;
                    if (hits[i].distance < bestD)
                    {
                        bestD = hits[i].distance;
                        bestHit = hits[i];
                        gotHit = true;
                    }
                }

                if (gotHit)
                {
                    endPt = bestHit.point;
                    var hitbox = bestHit.collider.GetComponent<DamageHitbox>();
                    ICombatant hitCombatant = hitbox != null ? hitbox.Owner : bestHit.collider.GetComponentInParent<ICombatant>();
                    if (hitCombatant != null && hitCombatant.IsAlive && hitCombatant.Team != Team)
                    {
                        bool isHead = hitbox != null && hitbox.isHead;
                        float mult = hitbox != null ? hitbox.damageMultiplier : 1f;
                        float baseDmg = !HasRifle ? 13f : (isShotgun ? 14f : (isSniper ? 92f : rawBulletDamage));
                        float dmg = baseDmg * mult;
                        hitCombatant.ReceiveDamage(dmg, bestHit.point, bestHit.normal, isHead, this);
                        TacticalCombatFX.SpawnBodyImpact(bestHit.point, bestHit.normal, isHead);
                    }
                    else
                    {
                        TacticalCombatFX.SpawnWorldImpact(bestHit.point, bestHit.normal);
                    }
                }

                if (!flashed)
                {
                    flashed = true;
                    StartCoroutine(TacticalCombatFX.SpawnMuzzleFlash(tracerStart, Quaternion.LookRotation(dir), 0.065f));
                }
                StartCoroutine(TacticalCombatFX.SpawnBulletTracer(tracerStart, endPt, true));
            }
        }

        private void RunPlantBehavior()
        {
            if (_manager != null && (!_manager.IsPositionInsideBombSite(transform.position, out _) || _manager.IsC4PlantedActive()))
            {
                _objectiveProgress = 0f;
                _isPlantingC4 = false;
                _nextBotC4ClickTime = 0f;
                return;
            }
            if (_agent.isOnNavMesh) _agent.isStopped = true;
            _isPlantingC4 = true;
            if (Time.time >= _nextBotC4ClickTime)
            {
                _nextBotC4ClickTime = Time.time + 0.42f;
                AudioClip clickClip = TacticalWeaponAudio.Load("c4_click");
                if (clickClip != null && _audioSource != null)
                {
                    _audioSource.PlayOneShot(clickClip, 0.55f);
                }
            }
            _objectiveProgress += Time.deltaTime / 3.0f;
            if (_objectiveProgress >= 1f)
            {
                _objectiveProgress = 0f;
                _isPlantingC4 = false;
                _nextBotC4ClickTime = 0f;
                _carriesC4 = false;

                Vector3 pos = transform.position + transform.forward * 0.45f;
                float surfaceY = transform.position.y;
                var hits = Physics.RaycastAll(pos + Vector3.up * 1.4f, Vector3.down, 4.0f, ~0, QueryTriggerInteraction.Ignore);
                float bestDist = float.MaxValue;
                for (int h = 0; h < hits.Length; h++)
                {
                    var col = hits[h].collider;
                    if (col == null || col.transform.IsChildOf(transform)) continue;
                    if (hits[h].distance < bestDist)
                    {
                        bestDist = hits[h].distance;
                        pos = hits[h].point;
                        surfaceY = hits[h].point.y;
                    }
                }
                if (_c4WorldPrefab != null)
                {
                    var obj = Instantiate(_c4WorldPrefab, pos, transform.rotation);
                    obj.name = "Planted_C4";
                    var renderers = obj.GetComponentsInChildren<Renderer>(true);
                    if (renderers.Length > 0)
                    {
                        Bounds b = renderers[0].bounds;
                        for (int r = 1; r < renderers.Length; r++)
                        {
                            if (renderers[r] != null) b.Encapsulate(renderers[r].bounds);
                        }
                        if (b.min.y < surfaceY + 0.005f)
                        {
                            obj.transform.position += Vector3.up * ((surfaceY + 0.005f) - b.min.y);
                        }
                    }
                    _manager?.NotifyBombPlanted(this);
                }
            }
        }

        private void RunDefuseBehavior(C4Bomb bomb)
        {
            if (_agent.isOnNavMesh) _agent.isStopped = true;
            Vector3 look = bomb.transform.position - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 1e-4f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look.normalized), Time.deltaTime * 8f);
            }

            bool justStarted = !_isDefusingC4;
            _isDefusingC4 = true;
            if (justStarted) bomb.PlayDefuseStartSound();
            float defuseDur = bomb.GetDefuseDuration(HasDefuseKit);
            _objectiveProgress += Time.deltaTime / defuseDur;
            if (_objectiveProgress >= 1f)
            {
                _objectiveProgress = 0f;
                _isDefusingC4 = false;
                _manager?.NotifyBombDefused(this);
                bomb.Defuse();
            }
        }

        private void RunPatrolBehavior(Vector3 bombPos, bool bombActive)
        {
            if (Team == PlayerTeam.Terrorist && !bombActive && _manager != null)
            {
                float elapsed = _manager.PlayingStartTime > 0f ? (Time.time - _manager.PlayingStartTime) : 0f;

                if (!_reachedLaneWaypoint)
                {
                    if (Vector3.Distance(transform.position, _laneWaypoint) <= 2.8f || elapsed > 13f)
                    {
                        _reachedLaneWaypoint = true;
                    }
                    else
                    {
                        Vector3 laneDest = GetSpreadDestination(_laneWaypoint, 1.5f);
                        TryTriggerTacticalPause(laneDest, 0.45f, 0.95f, false);
                        MoveTo(laneDest, 0.4f);
                        return;
                    }
                }

                if (_tacticalRole == TerroristTacticalRole.FakePush && _assignedBombSite != null && elapsed < 16f)
                {
                    float distFake = Vector3.Distance(transform.position, _assignedBombSite.position);
                    if (distFake < 20f)
                    {
                        TryThrowBotGrenade(_assignedBombSite.position, distFake >= 10f, HasSmokeGrenade);
                    }
                }
                else if (_assignedBombSite != null && HasSmokeGrenade && elapsed >= 6f)
                {
                    float distSite = Vector3.Distance(transform.position, _assignedBombSite.position);
                    if (distSite >= 8.5f && distSite <= 20f)
                    {
                        TryThrowBotGrenade(_assignedBombSite.position, false, true);
                    }
                }
                else if (_tacticalRole == TerroristTacticalRole.FakePush && elapsed >= 16f && _manager.RoundAttackSite != null)
                {
                    // Después del fake, rotar hacia el sitio principal
                    _assignedBombSite = _manager.RoundAttackSite;
                }
                else if (_tacticalRole == TerroristTacticalRole.Lurker && elapsed >= 28f && _manager.RoundAttackSite != null)
                {
                    _assignedBombSite = _manager.RoundAttackSite;
                }
            }

            if (Time.time >= _nextDecisionTime || (_agent.isOnNavMesh && !_agent.pathPending && _agent.remainingDistance < 0.7f))
            {
                if (bombActive)
                {
                    float minR = Team == PlayerTeam.Terrorist ? 3.5f : 3.2f;
                    float maxR = Team == PlayerTeam.Terrorist ? 8.5f : 6.2f;
                    Vector2 dir2 = Random.insideUnitCircle.normalized;
                    if (dir2.sqrMagnitude < 1e-4f) dir2 = Vector2.right;
                    Vector2 offset = dir2 * Random.Range(minR, maxR);
                    _patrolTarget = ClampArena(bombPos + new Vector3(offset.x, 0f, offset.y));
                }
                else if (Team == PlayerTeam.Terrorist && _tacticalRole == TerroristTacticalRole.MidControl &&
                         _manager != null && _manager.PlayingStartTime > 0f && Time.time - _manager.PlayingStartTime < 14f)
                {
                    Vector2 r = Random.insideUnitCircle * 4.5f;
                    _patrolTarget = ClampArena(_laneWaypoint + new Vector3(r.x, 0f, r.y));
                }
                else if (Team == PlayerTeam.Terrorist && _assignedBombSite != null && Random.value < 0.75f)
                {
                    float spreadRadius = _tacticalRole == TerroristTacticalRole.Lurker ? 6.5f : 4.5f;
                    Vector2 r = Random.insideUnitCircle * spreadRadius;
                    _patrolTarget = ClampArena(_assignedBombSite.position + new Vector3(r.x, 0f, r.y));
                }
                else
                {
                    PickNewPatrolPoint();
                }
                _nextDecisionTime = Time.time + Random.Range(2.2f, 4.0f);
            }

            Vector3 finalDest = Team == PlayerTeam.Terrorist
                ? GetSpreadDestination(_patrolTarget, 1.4f)
                : _patrolTarget;
            if (Team == PlayerTeam.Terrorist && Vector3.Distance(transform.position, finalDest) > 5.5f)
            {
                TryTriggerTacticalPause(finalDest, 0.45f, 1.1f, false);
            }
            MoveTo(finalDest, 0.4f);
        }

        private Vector3 GetSpreadDestination(Vector3 target, float scale)
        {
            Vector3 toTarget = target - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;
            if (dist < 4.0f) return target;

            Vector3 side = Vector3.Cross(Vector3.up, toTarget.normalized);
            float lateral = _personalLateralSpread * scale * Mathf.Clamp01((dist - 3.5f) / 10f);
            return ClampArena(target + side * lateral);
        }

        private void TryTriggerTacticalPause(Vector3 lookRef, float minDur, float maxDur, bool force)
        {
            if (!force && Time.time < _nextTacticalPauseTime) return;
            _nextTacticalPauseTime = Time.time + Random.Range(4.5f, 8.0f);
            if (!force && Random.value > 0.55f) return;

            _tacticalPauseUntil = Time.time + Random.Range(minDur, maxDur);
            Vector3 baseDir = lookRef - transform.position;
            baseDir.y = 0f;
            if (baseDir.sqrMagnitude < 1e-4f) baseDir = transform.forward;
            float peekYaw = Random.Range(-32f, 32f);
            _tacticalPeekDir = (Quaternion.Euler(0f, peekYaw, 0f) * baseDir.normalized);
        }

        private bool HasAllyCloserTo(Vector3 target, float maxDist)
        {
            if (_manager == null) return false;
            var list = _manager.Combatants;
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                if (c == null || !c.IsAlive || c.Team != Team || ReferenceEquals(c, this)) continue;
                if (Vector3.Distance(c.Transform.position, target) < maxDist)
                {
                    return true;
                }
            }
            return false;
        }

        private void PickNewPatrolPoint()
        {
            Vector3 focusPos = transform.position;
            if (_manager != null)
            {
                if (_manager.bombSiteA == null && _manager.bombSiteB == null)
                {
                    Vector3 tPos = _manager.terroristSpawn != null ? _manager.terroristSpawn.position : transform.position;
                    Vector3 ctPos = _manager.ctSpawn != null ? _manager.ctSpawn.position : transform.position;
                    float r = Random.value;
                    if (r < 0.45f) focusPos = Vector3.Lerp(tPos, ctPos, 0.5f);
                    else if (r < 0.78f) focusPos = Team == PlayerTeam.Terrorist ? ctPos : tPos;
                    else focusPos = Team == PlayerTeam.Terrorist ? tPos : ctPos;
                }
                else
                {
                    float r = Random.value;
                    if (r < 0.34f && _manager.bombSiteA != null) focusPos = _manager.bombSiteA.position;
                    else if (r < 0.68f && _manager.bombSiteB != null) focusPos = _manager.bombSiteB.position;
                    else if (r < 0.86f) focusPos = new Vector3(0f, 0.25f, 0f);
                    else focusPos = Team == PlayerTeam.Terrorist
                        ? (_manager.ctSpawn != null ? _manager.ctSpawn.position : focusPos)
                        : (_manager.terroristSpawn != null ? _manager.terroristSpawn.position : focusPos);
                }
            }
            Vector2 jitter = Random.insideUnitCircle * 4.5f;
            _patrolTarget = ClampArena(focusPos + new Vector3(jitter.x, 0f, jitter.y));
        }

        private Vector3 ClampArena(Vector3 p)
        {
            if (_manager != null)
            {
                _manager.GetMapPlayableBounds(out float minX, out float maxX, out float minZ, out float maxZ);
                p.x = Mathf.Clamp(p.x, minX, maxX);
                p.z = Mathf.Clamp(p.z, minZ, maxZ);
            }
            else
            {
                p.x = Mathf.Clamp(p.x, -8.8f, 8.8f);
                p.z = Mathf.Clamp(p.z, -8.8f, 8.8f);
            }
            return p;
        }

        private void MoveTo(Vector3 destination, float stopDist)
        {
            if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh) return;
            _agent.isStopped = false;
            _agent.stoppingDistance = stopDist;
            if (NavMesh.SamplePosition(destination, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
            {
                _agent.SetDestination(hit.position);
            }
        }

        private ICombatant FindVisibleEnemy()
        {
            if (_manager == null) return null;
            var list = _manager.Combatants;
            ICombatant best = null;
            float bestDist = viewDistance;
            Vector3 myEye = AimOrigin;

            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                if (c == null || !c.IsAlive || c.Team == Team) continue;
                Vector3 targetPt = c.AimOrigin - Vector3.up * 0.15f;
                float d = Vector3.Distance(myEye, targetPt);
                if (d > bestDist) continue;

                Vector3 dir = (targetPt - myEye).normalized;
                var hits = Physics.RaycastAll(myEye, dir, d, ~0, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                for (int h = 0; h < hits.Length; h++)
                {
                    var col = hits[h].collider;
                    if (col == null || col.transform.IsChildOf(transform)) continue;
                    if (col.transform.IsChildOf(c.Transform)) continue;
                    blocked = true;
                    break;
                }
                if (!blocked && ThrownGrenade.SegmentIntersectsAnySmoke(myEye, targetPt))
                {
                    blocked = true;
                }
                if (!blocked)
                {
                    bestDist = d;
                    best = c;
                }
            }
            return best;
        }

        public void ReceiveDamage(float rawDamage, Vector3 hitPoint, Vector3 hitNormal, bool isHeadshot, ICombatant attacker)
        {
            if (!IsAlive || rawDamage <= 0f) return;

            _lastDamagedTime = Time.time;
            _pendingWasHeadshot = isHeadshot;
            if (Time.time > _pendingDamageUntil) _pendingDamageWeapon = null;

            float prevHp = Health;
            float hpLoss;
            if (isHeadshot)
            {
                if (HasHelmet && Armor > 0f)
                {
                    float mitigated = rawDamage >= 200f ? rawDamage * 0.85f : rawDamage * 0.62f;
                    float armorAbsorb = Mathf.Min(Armor, mitigated * 0.45f);
                    Armor = Mathf.Max(0f, Armor - armorAbsorb);
                    hpLoss = Mathf.Max(0f, mitigated - armorAbsorb * 0.5f);
                }
                else
                {
                    hpLoss = rawDamage;
                }
            }
            else
            {
                float armorAbsorb = Mathf.Min(Armor, rawDamage * 0.45f);
                Armor = Mathf.Max(0f, Armor - armorAbsorb);
                hpLoss = Mathf.Max(0f, rawDamage - armorAbsorb * 0.5f);
            }
            Health = Mathf.Max(0f, Health - hpLoss);
            float actualLoss = Mathf.Max(0f, prevHp - Health);
            if (attacker != null && actualLoss > 0f)
            {
                _manager?.RecordCombatDamage(attacker, this, actualLoss);
            }
            if (Health <= 0f)
            {
                Die(attacker);
            }
        }

        public void ReceiveExplosionDamage(float rawDamage, float distance)
        {
            if (!IsAlive || rawDamage <= 0f) return;
            ReceiveDamage(rawDamage, transform.position, Vector3.up, false, null);
        }

        private void Die(ICombatant attacker)
        {
            if (!IsAlive) return;
            IsAlive = false;
            _diedLastRound = true;
            _isPlantingC4 = false;
            _isDefusingC4 = false;

            // Soltar en el suelo el arma que llevaba en la mano y, si llevaba la C4, soltar tambien la C4
            if (_manager != null)
            {
                int slot = HasRifle ? 1 : 2;
                string wName = GetEquippedWeaponDropName();
                _manager.SpawnDroppedWeapon(slot, wName, ClipAmmo, ReserveAmmo, transform.position + Vector3.up * 0.85f, transform.forward);

                if (Team == PlayerTeam.Terrorist && _carriesC4)
                {
                    _carriesC4 = false;
                    _manager.SpawnDroppedWeapon(4, "C4", 1, 0, transform.position + Vector3.up * 0.85f, -transform.right * 0.35f + transform.forward * 0.3f);
                }
            }

            if (_bodyCollider != null) _bodyCollider.enabled = false;
            if (_headCollider != null) _headCollider.enabled = false;
            if (_agent != null && _agent.enabled)
            {
                if (_agent.isOnNavMesh) _agent.isStopped = true;
                _agent.enabled = false;
            }
            if (_rifleVisual != null) _rifleVisual.SetActive(false);
            if (_akmVisual != null) _akmVisual.SetActive(false);
            if (_shotgunVisual != null) _shotgunVisual.SetActive(false);
            if (_sniperVisual != null) _sniperVisual.SetActive(false);
            if (_pistolVisual != null) _pistolVisual.SetActive(false);

            if (_animator != null)
            {
                _animator.SetFloat(_animIDSpeed, 0f);
                _animator.SetFloat(_animIDMoveX, 0f);
                _animator.SetFloat(_animIDMoveZ, 0f);
                _animator.SetTrigger(_animIDDie);
            }

            if (_manager != null)
            {
                string killWep = (Time.time <= _pendingDamageUntil && !string.IsNullOrEmpty(_pendingDamageWeapon))
                    ? _pendingDamageWeapon
                    : (attacker != null ? attacker.EquippedWeaponLabel : "C4");
                _manager.NotifyCombatantDied(this, attacker, killWep, _pendingWasHeadshot);
            }
        }

        private void LateUpdate()
        {
            if (IsAlive)
            {
                StraightenBotPosture();
            }

            GameObject activeGun = GetActiveGunVisual();
            if (IsAlive && activeGun != null && activeGun.activeSelf)
            {
                PoseWeaponAndArms(activeGun);
            }
        }

        private static void CollectBotFingers(Transform hand, System.Collections.Generic.List<BotFingerBone> list)
        {
            list.Clear();
            if (hand == null) return;
            string[] names = { "Thumb", "Index", "Middle", "Ring", "Pinky" };
            Transform[] children = hand.GetComponentsInChildren<Transform>(true);
            foreach (var fName in names)
            {
                for (int seg = 1; seg <= 3; seg++)
                {
                    string suffix = fName + seg;
                    Transform b = null;
                    for (int k = 0; k < children.Length; k++)
                    {
                        if (children[k].name.EndsWith(suffix, System.StringComparison.OrdinalIgnoreCase))
                        {
                            b = children[k];
                            break;
                        }
                    }
                    if (b == null) continue;
                    list.Add(new BotFingerBone
                    {
                        bone = b,
                        child = b.childCount > 0 ? b.GetChild(0) : null,
                        isThumb = fName == "Thumb",
                        isIndex = fName == "Index",
                        segment = seg
                    });
                }
            }
        }

        private void PoseWeaponAndArms(GameObject activeGun)
        {
            Vector3 aimDir = (_lastSeenEnemy != null && _lastSeenEnemy.IsAlive)
                ? (_lastSeenEnemy.AimOrigin - (_head != null ? _head.position : (transform.position + Vector3.up * 1.48f)))
                : transform.forward;
            aimDir.y = Mathf.Clamp(aimDir.sqrMagnitude > 1e-4f ? aimDir.normalized.y : 0f, -0.35f, 0.35f);
            Vector3 horizFwd = new Vector3(aimDir.x, 0f, aimDir.z);
            if (horizFwd.sqrMagnitude < 1e-4f) horizFwd = transform.forward;
            horizFwd.Normalize();
            aimDir = (horizFwd + Vector3.up * aimDir.y).normalized;

            Vector3 aimRight = Vector3.Cross(Vector3.up, horizFwd).normalized;
            Vector3 aimUp = Vector3.Cross(aimDir, aimRight).normalized;

            Vector3 shoulderCenter = (_rightArm != null && _leftArm != null)
                ? (_rightArm.position + _leftArm.position) * 0.5f
                : (transform.position + Vector3.up * 1.42f);

            if (HasRifle)
            {
                // M4A1: culata apoyada hacia hombro derecho y mano izquierda sosteniendo el guardamanos
                Vector3 gunFwd = (aimDir * 0.985f - aimRight * 0.16f).normalized;
                if (_lastSeenEnemy != null && _lastSeenEnemy.IsAlive) gunFwd = aimDir;
                Quaternion gunRot = Quaternion.LookRotation(gunFwd, Vector3.up);

                Vector3 rHandPos = shoulderCenter + aimDir * 0.25f + aimRight * 0.11f - Vector3.up * 0.10f;
                Vector3 rUp = (aimUp * 0.95f + gunFwd * 0.31f).normalized;
                Vector3 rPalm = -aimRight;

                Vector3 lHandPos = shoulderCenter + aimDir * 0.43f + aimRight * 0.01f - Vector3.up * 0.09f;
                Vector3 lUp = (gunFwd * 0.92f + aimUp * 0.39f).normalized;
                Vector3 lPalm = (aimUp * 0.88f + aimRight * 0.48f).normalized;

                SolveBotArmIK(_rightArm, _rightForeArm, _rightHand, _rightIdx1, _rightMid1, _rightPnk1,
                    rHandPos, rUp, rPalm, false, -aimUp * 0.85f + aimRight * 0.55f - aimDir * 0.20f);
                SolveBotArmIK(_leftArm, _leftForeArm, _leftHand, _leftIdx1, _leftMid1, _leftPnk1,
                    lHandPos, lUp, lPalm, true, -aimUp * 0.85f - aimRight * 0.55f - aimDir * 0.20f);

                ApplyBotFingerGrip(_rightHand, _rightIdx1, _rightMid1, _rightPnk1, _rightFingers, false, true);
                ApplyBotFingerGrip(_leftHand, _leftIdx1, _leftMid1, _leftPnk1, _leftFingers, true, true);

                Vector3 rGrip = (_rightHand != null && _rightMid1 != null)
                    ? Vector3.Lerp(_rightHand.position, _rightMid1.position, 0.45f)
                    : rHandPos;
                activeGun.transform.rotation = gunRot;
                activeGun.transform.position = rGrip + gunRot * new Vector3(-0.012f, 0.022f, 0.075f);
            }
            else
            {
                // Pistola Mark 23: postura táctica a dos manos como el jugador, anclada a la palma derecha
                Vector3 rHandPos = shoulderCenter + aimDir * 0.36f + aimRight * 0.04f - Vector3.up * 0.07f;
                Vector3 rUp = (aimUp * 0.96f + aimDir * 0.28f).normalized;
                Vector3 rPalm = -aimRight;

                Vector3 lHandPos = rHandPos + aimDir * 0.020f - aimRight * 0.022f - aimUp * 0.006f;
                Vector3 lUp = (aimUp * 0.92f + aimDir * 0.39f).normalized;
                Vector3 lPalm = (aimRight * 0.90f - aimDir * 0.44f).normalized;

                SolveBotArmIK(_rightArm, _rightForeArm, _rightHand, _rightIdx1, _rightMid1, _rightPnk1,
                    rHandPos, rUp, rPalm, false, -aimUp * 0.85f + aimRight * 0.52f - aimDir * 0.25f);
                SolveBotArmIK(_leftArm, _leftForeArm, _leftHand, _leftIdx1, _leftMid1, _leftPnk1,
                    lHandPos, lUp, lPalm, true, -aimUp * 0.85f - aimRight * 0.52f - aimDir * 0.25f);

                ApplyBotFingerGrip(_rightHand, _rightIdx1, _rightMid1, _rightPnk1, _rightFingers, false, false);
                ApplyBotFingerGrip(_leftHand, _leftIdx1, _leftMid1, _leftPnk1, _leftFingers, true, false);

                Vector3 rGrip = (_rightHand != null && _rightMid1 != null)
                    ? Vector3.Lerp(_rightHand.position, _rightMid1.position, 0.45f)
                    : rHandPos;
                Quaternion gunRot = Quaternion.LookRotation(aimDir, aimUp);
                activeGun.transform.rotation = gunRot;
                activeGun.transform.position = rGrip + gunRot * new Vector3(-0.006f, 0.018f, 0.018f);
            }
        }

        private static void SolveBotArmIK(
            Transform upper,
            Transform lower,
            Transform hand,
            Transform idx1,
            Transform mid1,
            Transform pnk1,
            Vector3 targetPos,
            Vector3 desiredKnuckleUp,
            Vector3 desiredPalmDir,
            bool isLeft,
            Vector3 poleDir)
        {
            if (upper == null || lower == null || hand == null) return;

            float abLen = Vector3.Distance(upper.position, lower.position);
            float bcLen = Vector3.Distance(lower.position, hand.position);
            if (abLen < 0.05f || bcLen < 0.05f) return;

            Vector3 aPos = upper.position;
            Vector3 ac = targetPos - aPos;
            float maxReach = (abLen + bcLen) * 0.985f;
            float minReach = Mathf.Abs(abLen - bcLen) + 0.02f;
            float cDist = Mathf.Clamp(ac.magnitude, minReach, maxReach);
            Vector3 dirAC = ac.sqrMagnitude > 1e-6f ? ac.normalized : poleDir.normalized;

            float cosA = Mathf.Clamp((abLen * abLen + cDist * cDist - bcLen * bcLen) / (2f * abLen * cDist), -1f, 1f);
            float angleA = Mathf.Acos(cosA);

            Vector3 bendNormal = Vector3.Cross(dirAC, poleDir);
            if (bendNormal.sqrMagnitude < 1e-6f) bendNormal = Vector3.Cross(dirAC, Vector3.up);
            bendNormal.Normalize();

            Vector3 perpInPlane = Vector3.Cross(bendNormal, dirAC).normalized;
            if (Vector3.Dot(perpInPlane, poleDir) < 0f) perpInPlane = -perpInPlane;

            Vector3 newBPos = aPos + (dirAC * Mathf.Cos(angleA) + perpInPlane * Mathf.Sin(angleA)) * abLen;

            Vector3 curUpperDir = (lower.position - upper.position).normalized;
            Vector3 desiredUpperDir = (newBPos - upper.position).normalized;
            if (curUpperDir.sqrMagnitude > 1e-6f && desiredUpperDir.sqrMagnitude > 1e-6f)
            {
                upper.rotation = Quaternion.FromToRotation(curUpperDir, desiredUpperDir) * upper.rotation;
            }

            Vector3 curLowerDir = (hand.position - lower.position).normalized;
            Vector3 desiredLowerDir = (targetPos - lower.position).normalized;
            if (curLowerDir.sqrMagnitude > 1e-6f && desiredLowerDir.sqrMagnitude > 1e-6f)
            {
                lower.rotation = Quaternion.FromToRotation(curLowerDir, desiredLowerDir) * lower.rotation;
            }

            if (idx1 != null && mid1 != null && pnk1 != null)
            {
                Vector3 curFwd = (mid1.position - hand.position).normalized;
                Vector3 curUp = (idx1.position - pnk1.position).normalized;
                Vector3 curPalm = isLeft ? -Vector3.Cross(curFwd, curUp) : Vector3.Cross(curFwd, curUp);
                if (curFwd.sqrMagnitude > 1e-5f && curPalm.sqrMagnitude > 1e-5f)
                {
                    Vector3 targetPalmOrtho = desiredPalmDir.normalized;
                    Vector3 targetUpOrtho = Vector3.ProjectOnPlane(desiredKnuckleUp, targetPalmOrtho);
                    if (targetUpOrtho.sqrMagnitude < 1e-5f) targetUpOrtho = desiredKnuckleUp;
                    targetUpOrtho.Normalize();
                    Vector3 targetFwd = isLeft
                        ? Vector3.Cross(targetPalmOrtho, targetUpOrtho).normalized
                        : Vector3.Cross(targetUpOrtho, targetPalmOrtho).normalized;

                    if (targetFwd.sqrMagnitude > 1e-5f)
                    {
                        Quaternion curFrame = Quaternion.LookRotation(curFwd, curPalm.normalized);
                        Quaternion tgtFrame = Quaternion.LookRotation(targetFwd, targetPalmOrtho);
                        Quaternion desiredHandRot = tgtFrame * Quaternion.Inverse(curFrame) * hand.rotation;

                        if (desiredLowerDir.sqrMagnitude > 1e-6f)
                        {
                            Vector3 lowerPerp = Vector3.ProjectOnPlane(lower.up, desiredLowerDir);
                            Vector3 handUpEst = desiredHandRot * Vector3.up;
                            Vector3 handPerp = Vector3.ProjectOnPlane(handUpEst, desiredLowerDir);
                            if (lowerPerp.sqrMagnitude > 1e-5f && handPerp.sqrMagnitude > 1e-5f)
                            {
                                float twist = Mathf.Clamp(Vector3.SignedAngle(lowerPerp.normalized, handPerp.normalized, desiredLowerDir) * 0.55f, -45f, 45f);
                                lower.rotation = Quaternion.AngleAxis(twist, desiredLowerDir) * lower.rotation;
                            }
                        }
                        hand.rotation = desiredHandRot;
                    }
                }
            }
        }

        private static void ApplyBotFingerGrip(
            Transform hand,
            Transform idx1,
            Transform mid1,
            Transform pnk1,
            System.Collections.Generic.List<BotFingerBone> fingers,
            bool isLeft,
            bool hasRifle)
        {
            if (hand == null || idx1 == null || mid1 == null || pnk1 == null || fingers.Count == 0) return;
            Vector3 handFwd = (mid1.position - hand.position).normalized;
            Vector3 knuckleUp = (idx1.position - pnk1.position).normalized;
            Vector3 palmDir = (isLeft ? -Vector3.Cross(handFwd, knuckleUp) : Vector3.Cross(handFwd, knuckleUp)).normalized;

            Vector3 rotAxis = knuckleUp;
            if (Vector3.Dot(Quaternion.AngleAxis(45f, rotAxis) * handFwd - handFwd, palmDir) < 0f)
            {
                rotAxis = -rotAxis;
            }
            Vector3 thumbAxis = (handFwd * 0.55f + rotAxis * 0.83f).normalized;

            for (int i = 0; i < fingers.Count; i++)
            {
                var fp = fingers[i];
                if (fp.bone == null) continue;

                float curlDeg;
                if (!isLeft)
                {
                    if (fp.isThumb) curlDeg = fp.segment == 1 ? 20f : (fp.segment == 2 ? 18f : 12f);
                    else if (fp.isIndex) curlDeg = fp.segment == 1 ? 26f : (fp.segment == 2 ? 44f : 30f);
                    else curlDeg = hasRifle
                        ? (fp.segment == 1 ? 52f : (fp.segment == 2 ? 78f : 56f))
                        : (fp.segment == 1 ? 58f : (fp.segment == 2 ? 84f : 60f));
                }
                else
                {
                    if (fp.isThumb) curlDeg = fp.segment == 1 ? 14f : (fp.segment == 2 ? 14f : 10f);
                    else curlDeg = hasRifle
                        ? (fp.segment == 1 ? 42f : (fp.segment == 2 ? 62f : 44f))
                        : (fp.segment == 1 ? 62f : (fp.segment == 2 ? 84f : 60f));
                }

                if (curlDeg > 0.5f)
                {
                    Vector3 axis = fp.isThumb ? thumbAxis : rotAxis;
                    fp.bone.rotation = Quaternion.AngleAxis(curlDeg, axis) * fp.bone.rotation;
                }
            }
        }

        private void StraightenBotPosture()
        {
            if (_hips != null)
            {
                // Fijar desplazamiento horizontal X/Z de cadera para evitar el bamboleo lateral al caminar
                Vector3 hPos = _hips.localPosition;
                hPos.x = _defaultHipsLocalPos.x;
                hPos.z = _defaultHipsLocalPos.z;
                _hips.localPosition = hPos;
            }
            if (_jaw != null)
            {
                _jaw.localRotation = Quaternion.identity;
            }

            if (_head == null) return;

            if (_seatSwatHead && _neck1 != null)
            {
                // Centrar y erguir la cabeza SWAT sobre los hombros sin hundirla ni adelantarla frente al chaleco
                _neck1.localPosition = _neck1BaseLocalPos + new Vector3(0f, -0.004f, -0.020f);
            }

            Vector3 desiredLook = (_lastSeenEnemy != null && _lastSeenEnemy.IsAlive)
                ? (_lastSeenEnemy.AimOrigin - _head.position)
                : transform.forward;

            float targetPitchDeg = 0f;
            if (_lastSeenEnemy != null && _lastSeenEnemy.IsAlive && desiredLook.sqrMagnitude > 1e-4f)
            {
                targetPitchDeg = Mathf.Clamp(
                    Mathf.Asin(Mathf.Clamp(desiredLook.normalized.y, -1f, 1f)) * Mathf.Rad2Deg,
                    -14f, 14f);
            }

            Vector3 refHoriz = transform.forward;
            refHoriz.y = 0f;
            if (refHoriz.sqrMagnitude < 1e-4f) refHoriz = Vector3.forward;
            refHoriz.Normalize();
            Vector3 pitchRightAxis = Vector3.Cross(Vector3.up, refHoriz).normalized;

            // 1. Enderezar el torso y abrir el pecho superior (corrige la curva hacia delante en SWAT y animaciones de carrera)
            if (_spine != null && _neck != null)
            {
                Vector3 torsoUp = (_neck.position - _spine.position).normalized;
                float fwdLeanDeg = Mathf.Asin(Mathf.Clamp(Vector3.Dot(torsoUp, refHoriz), -1f, 1f)) * Mathf.Rad2Deg;
                if (fwdLeanDeg > 3.0f)
                {
                    float torsoLift = Mathf.Clamp((fwdLeanDeg - 3.0f) * 0.90f, 0f, 22f);
                    _spine.rotation = Quaternion.AngleAxis(-torsoLift, pitchRightAxis) * _spine.rotation;
                }
            }
            if (_seatSwatHead && _spine2 != null)
            {
                Vector3 s2Horiz = new Vector3(_spine2.forward.x, 0f, _spine2.forward.z);
                Vector3 s2Axis = s2Horiz.sqrMagnitude > 1e-4f
                    ? Vector3.Cross(Vector3.up, s2Horiz.normalized).normalized
                    : pitchRightAxis;
                // Abrir ligeramente el pecho superior SWAT para quitar el efecto joroba/cuello adelantado
                _spine2.rotation = Quaternion.AngleAxis(-9f, s2Axis) * _spine2.rotation;
            }

            // 2. Enderezar al 100% la inclinación hacia delante del cuello (_neck y _neck1) que mete la animación de rifle
            if (_neck != null)
            {
                Vector3 neckFwdHoriz = new Vector3(_neck.forward.x, 0f, _neck.forward.z);
                Vector3 neckAxis = neckFwdHoriz.sqrMagnitude > 1e-4f
                    ? Vector3.Cross(Vector3.up, neckFwdHoriz.normalized).normalized
                    : pitchRightAxis;
                float neckCurPitch = Mathf.Asin(Mathf.Clamp(_neck.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
                float targetNeckPitch = _seatSwatHead ? 6f : 0f;
                float neckLift = targetNeckPitch - neckCurPitch;
                if (Mathf.Abs(neckLift) > 0.5f)
                {
                    _neck.rotation = Quaternion.AngleAxis(-neckLift, neckAxis) * _neck.rotation;
                }
            }
            if (_neck1 != null)
            {
                Vector3 n1Horiz = new Vector3(_neck1.forward.x, 0f, _neck1.forward.z);
                Vector3 n1Axis = n1Horiz.sqrMagnitude > 1e-4f
                    ? Vector3.Cross(Vector3.up, n1Horiz.normalized).normalized
                    : pitchRightAxis;
                float n1CurPitch = Mathf.Asin(Mathf.Clamp(_neck1.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
                if (Mathf.Abs(n1CurPitch) > 0.5f)
                {
                    _neck1.rotation = Quaternion.AngleAxis(n1CurPitch, n1Axis) * _neck1.rotation;
                }
            }

            // 3. Repartir suavemente el giro horizontal entre Spine2, Neck y Head
            Vector3 desiredHoriz = new Vector3(desiredLook.x, 0f, desiredLook.z);
            if (desiredHoriz.sqrMagnitude > 1e-4f)
            {
                Vector3 preHoriz = new Vector3(_head.forward.x, 0f, _head.forward.z);
                if (preHoriz.sqrMagnitude > 1e-4f)
                {
                    float signedYaw = Mathf.Clamp(
                        Vector3.SignedAngle(preHoriz.normalized, desiredHoriz.normalized, Vector3.up),
                        -24f, 24f);
                    if (Mathf.Abs(signedYaw) > 0.5f)
                    {
                        if (_spine2 != null)
                            _spine2.rotation = Quaternion.AngleAxis(signedYaw * 0.45f, Vector3.up) * _spine2.rotation;
                        if (_neck != null)
                            _neck.rotation = Quaternion.AngleAxis(signedYaw * 0.30f, Vector3.up) * _neck.rotation;
                        _head.rotation = Quaternion.AngleAxis(signedYaw * 0.25f, Vector3.up) * _head.rotation;
                    }
                }
            }

            // 4. Ajustar únicamente la cabeza hacia el objetivo vertical sin volver a inclinar el cuello hacia delante
            Vector3 headHoriz = new Vector3(_head.forward.x, 0f, _head.forward.z);
            if (headHoriz.sqrMagnitude < 1e-4f) headHoriz = refHoriz;
            pitchRightAxis = Vector3.Cross(Vector3.up, headHoriz.normalized).normalized;
            float curHeadPitch = Mathf.Asin(Mathf.Clamp(_head.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            float headLift = targetPitchDeg - curHeadPitch;
            if (Mathf.Abs(headLift) > 0.2f)
            {
                _head.rotation = Quaternion.AngleAxis(-headLift, pitchRightAxis) * _head.rotation;
            }
        }

        private bool TryPickupTouchingWeapon()
        {
            DroppedWeaponPickup chosen = null;
            float bestDist = 1.65f;
            for (int i = 0; i < DroppedWeaponPickup.ActivePickups.Count; i++)
            {
                var p = DroppedWeaponPickup.ActivePickups[i];
                if (p == null) continue;
                if (!p.CanBePickedUpBy(transform)) continue;

                if (p.slotNumber == 4)
                {
                    if (Team != PlayerTeam.Terrorist || _carriesC4) continue;
                    if (_manager != null && _manager.IsC4CarriedOrPlanted(this)) continue;
                    Vector3 dc = p.transform.position - transform.position;
                    dc.y = 0f;
                    if (dc.magnitude <= 1.65f)
                    {
                        _carriesC4 = true;
                        Destroy(p.gameObject);
                        return true;
                    }
                    continue;
                }

                if (Time.time - p.spawnedTime < 0.35f) continue;
                if (p.clipAmmo + p.reserveAmmo <= 0) continue;

                bool wantsRifle = p.slotNumber == 1 && (!HasRifle || (ClipAmmo + ReserveAmmo) <= 0);
                bool wantsPistol = p.slotNumber == 2 && !HasRifle && (ClipAmmo + ReserveAmmo) <= 0;
                if (!wantsRifle && !wantsPistol) continue;

                Vector3 diff = p.transform.position - transform.position;
                diff.y = 0f;
                float d = diff.magnitude;
                if (d <= bestDist)
                {
                    bestDist = d;
                    chosen = p;
                }
            }

            if (chosen == null) return false;

            if (HasRifle && (ClipAmmo + ReserveAmmo) <= 0 && _manager != null)
            {
                _manager.SpawnDroppedWeapon(1, GetEquippedWeaponDropName(), 0, 0, transform.position + Vector3.up * 0.85f, transform.forward);
            }

            HasRifle = chosen.slotNumber == 1;
            _primaryType = HasRifle ? ParsePrimaryType(chosen.weaponName) : BotPrimaryType.None;
            ClipAmmo = chosen.clipAmmo;
            ReserveAmmo = chosen.reserveAmmo;
            _reloadingUntil = 0f;
            _burstShotsRemaining = GetBurstLength();
            RefreshBotWeaponVisuals();
            Destroy(chosen.gameObject);
            return true;
        }

        private BotPrimaryType ParsePrimaryType(string weaponName)
        {
            if (!string.IsNullOrEmpty(weaponName))
            {
                if (weaponName.IndexOf("AK-47", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    weaponName.IndexOf("AKM", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return _akmVisual != null ? BotPrimaryType.AK47 : BotPrimaryType.M4A1;
                }
                if (weaponName.IndexOf("Remington", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return _shotgunVisual != null ? BotPrimaryType.Remington870 : BotPrimaryType.M4A1;
                }
                if (weaponName.IndexOf("L96", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return _sniperVisual != null ? BotPrimaryType.L96A1 : BotPrimaryType.M4A1;
                }
                return BotPrimaryType.M4A1;
            }
            return (Team == PlayerTeam.Terrorist && _akmVisual != null) ? BotPrimaryType.AK47 : BotPrimaryType.M4A1;
        }

        private string GetEquippedWeaponDropName()
        {
            if (!HasRifle) return "Mark 23";
            switch (_primaryType)
            {
                case BotPrimaryType.AK47: return "AK-47";
                case BotPrimaryType.Remington870: return "Remington 870";
                case BotPrimaryType.L96A1: return "L96A1";
                default: return "M4A1 Carabina";
            }
        }

        private int GetMaxClipAmmo()
        {
            if (!HasRifle) return 12;
            switch (_primaryType)
            {
                case BotPrimaryType.Remington870: return 8;
                case BotPrimaryType.L96A1: return 5;
                default: return 30;
            }
        }

        private int GetDefaultReserveAmmo()
        {
            if (!HasRifle) return 48;
            switch (_primaryType)
            {
                case BotPrimaryType.Remington870: return 32;
                case BotPrimaryType.L96A1: return 25;
                default: return 90;
            }
        }

        private int GetBurstLength()
        {
            if (!HasRifle) return Random.Range(2, 4);
            if (_primaryType == BotPrimaryType.Remington870 || _primaryType == BotPrimaryType.L96A1) return 1;
            return Random.Range(3, 6);
        }

        private Transform GetActiveMuzzleTransform()
        {
            if (!HasRifle) return _pistolMuzzle;
            switch (_primaryType)
            {
                case BotPrimaryType.AK47: return _akmMuzzle != null ? _akmMuzzle : _rifleMuzzle;
                case BotPrimaryType.Remington870: return _shotgunMuzzle != null ? _shotgunMuzzle : _rifleMuzzle;
                case BotPrimaryType.L96A1: return _sniperMuzzle != null ? _sniperMuzzle : _rifleMuzzle;
                default: return _rifleMuzzle;
            }
        }

        private GameObject GetActiveGunVisual()
        {
            if (!HasRifle) return _pistolVisual;
            switch (_primaryType)
            {
                case BotPrimaryType.AK47: return _akmVisual != null ? _akmVisual : _rifleVisual;
                case BotPrimaryType.Remington870: return _shotgunVisual != null ? _shotgunVisual : _rifleVisual;
                case BotPrimaryType.L96A1: return _sniperVisual != null ? _sniperVisual : _rifleVisual;
                default: return _rifleVisual;
            }
        }

        private void RefreshBotWeaponVisuals()
        {
            GameObject activePrimary = GetActiveGunVisual();
            if (_rifleVisual != null) _rifleVisual.SetActive(HasRifle && activePrimary == _rifleVisual);
            if (_akmVisual != null) _akmVisual.SetActive(HasRifle && activePrimary == _akmVisual);
            if (_shotgunVisual != null) _shotgunVisual.SetActive(HasRifle && activePrimary == _shotgunVisual);
            if (_sniperVisual != null) _sniperVisual.SetActive(HasRifle && activePrimary == _sniperVisual);
            if (_pistolVisual != null) _pistolVisual.SetActive(!HasRifle);
        }

        private DroppedWeaponPickup FindDesiredGroundRifle(ICombatant visibleEnemy)
        {
            if (HasRifle || _isPlantingC4 || _isDefusingC4) return null;
            if (visibleEnemy != null && Vector3.Distance(transform.position, visibleEnemy.Transform.position) < 9.5f) return null;

            DroppedWeaponPickup best = null;
            float bestDist = 9.5f;
            for (int i = 0; i < DroppedWeaponPickup.ActivePickups.Count; i++)
            {
                var p = DroppedWeaponPickup.ActivePickups[i];
                if (p == null || p.slotNumber != 1 || Time.time - p.spawnedTime < 0.35f) continue;
                if (p.clipAmmo + p.reserveAmmo <= 0) continue;
                float d = Vector3.Distance(transform.position, p.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = p;
                }
            }
            return best;
        }

        private void UpdateAnimatorLocomotion(Vector3 worldVelocity)
        {
            if (_animator == null) return;
            Vector3 localVel = transform.InverseTransformDirection(worldVelocity);
            float spd = new Vector2(worldVelocity.x, worldVelocity.z).magnitude;
            if (spd < 0.12f)
            {
                spd = 0f;
                localVel = Vector3.zero;
            }
            _animator.SetFloat(_animIDSpeed, spd, 0.08f, Time.deltaTime);
            _animator.SetFloat(_animIDMoveX, Mathf.Clamp(localVel.x / 3.5f, -1f, 1f), 0.08f, Time.deltaTime);
            _animator.SetFloat(_animIDMoveZ, Mathf.Clamp(localVel.z / 3.5f, -1f, 1f), 0.08f, Time.deltaTime);
        }

        private static Transform FindBoneContaining(Transform root, string part)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.EndsWith(":" + part) || t.name == part) return t;
            }
            return null;
        }
    }
}
