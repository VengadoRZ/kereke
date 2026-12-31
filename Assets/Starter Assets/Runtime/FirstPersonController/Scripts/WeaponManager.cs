using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StarterAssets
{
    public enum PlayerTeam
    {
        Terrorist,
        CounterTerrorist
    }

    public struct DamageIndicatorHit
    {
        public Vector3 SourceWorldPos;
        public float Time;
        public float Duration;
    }

    public class WeaponManager : MonoBehaviour, ICombatant
    {
        [System.Serializable]
        public class Weapon
        {
            public string weaponName;
            public int slotNumber; // 1: Primary, 2: Secondary, 3: Knife, 4: C4, 5: HE, 6: Flash
            public GameObject weaponObject;
            public Animator weaponAnimator;
            public Transform muzzleTransform;
            public AudioClip customShootSound;
            public float fireRate = 0.11f;
            public int maxClipAmmo = 30;
            public int currentClipAmmo = 30;
            public int reserveAmmo = 90;
            public bool isAutomatic = true;
            public float damage = 32f;
            public bool isPossessed = true;
            public float recoilKick = 0.65f;
            public float reloadDuration = 2.8f;

            [Header("CS 1.6 Spread")]
            public float baseSpread = 0.008f;
            public float crouchSpread = 0.002f;
            public float moveSpread = 0.035f;
            public float maxSpraySpread = 0.055f;
            public float sprayIncreasePerShot = 0.005f;

            [Header("Weapon Class Extras")]
            public int defaultReserveAmmo = 90;
            public int pelletsPerShot = 1;
            public float customAimFOV = 0f;
            public bool isSniperScope = false;
            public bool skipDrawOnEquip = false;
        }

        [Header("Weapon Slots")]
        public List<Weapon> weapons = new List<Weapon>();
        public int currentWeaponIndex = 0;

        [Header("Team / Role")]
        public PlayerTeam playerTeam = PlayerTeam.Terrorist;

        [Header("Player Stats")]
        public float health = 100f;
        public float armor = 100f; // Chaleco
        public bool hasHelmet = false; // Casco
        public bool hasDefuseKit = false; // Kit de desactivación (solo SWAT)
        public bool IsDead { get; private set; }

        [Header("Default Audio")]
        public AudioSource audioSource;
        public AudioClip shootSound;
        public AudioClip reloadSound;
        public AudioClip drawSound;

        [Header("Camera & Aiming")]
        public Camera playerCamera;
        public float normalFOV = 74f;
        public float aimFOV = 54f;
        public float aimSpeed = 12f;

        [Header("C4 Prefab / Settings")]
        public GameObject c4WorldPrefab;

        private FirstPersonController _fpc;
        private CharacterController _controller;

        private float _nextFireTime = 0f;
        private bool _isReloading = false;
        private bool _isAiming = false;
        private bool _c4PlantEndTriggered = false;
        private float _currentSpray = 0f;
        private float _sprayRecoveryRate = 0.18f;
        private float _lastShotTime = 0f;
        private Coroutine _reloadCoroutine;
        private Coroutine _reloadAudioCoroutine;
        private bool _wasSniperZoomed = false;
        private float _nextC4ClickTime = 0f;
        private float _lastRicochetTime = -10f;
        private float _lastFlashRingTime = -10f;
        private static AudioClip _flashRingClip;

        [Header("Economy & Shop")]
        public int startingMoney = 800;
        public int maxMoney = 16000;
        public const int MaxMoney = 16000;
        public const int PriceM4A1 = 3100;
        public const int PriceAKM = 2700;
        public const int PriceRemington870 = 1850;
        public const int PriceL96A1 = 4750;
        public const int PricePistol = 400;
        public const int PriceArmor = 650;
        public const int PriceHelmetUpgrade = 350;
        public const int PriceArmorHelmet = 1000;
        public const int PriceDefuseKit = 400;
        public const int PriceHE = 300;
        public const int PriceFlash = 200;
        public const int PriceSmoke = 300;

        public static bool IsGameMenuBlockingInput { get; set; }

        public int Money { get; private set; } = 800;
        public float PlantProgress { get; private set; }
        public float DefuseProgress { get; private set; }
        private bool _isDefusingActive;
        private bool _isPlantingActive;
        public bool IsPlanting => _isPlantingActive;
        public bool IsDefusing => _isDefusingActive || DefuseProgress > 0f;
        public float LastHitTime { get; private set; } = -10f;
        public float LastShotTime => _lastShotTime;
        public bool LastHitWasHeadshot { get; private set; }
        public float LastDamageTime { get; private set; } = -10f;
        public DroppedWeaponPickup NearbyPickup { get; private set; }

        public readonly List<DamageIndicatorHit> RecentDamageHits = new List<DamageIndicatorHit>();
        private string _lastHitWeaponName;
        private bool _lastHitWasHeadshot;
        private int _lastHitMetadataFrame = -1;
        private float _flashBlindTimer = 0f;
        private float _flashBlindDuration = 1f;
        private bool _grenadePinPulled = false;
        private bool _grenadeThrowLong = true;
        private bool _grenadeSlotsInitialized = false;

        private struct ShopPurchaseRecord
        {
            public int ItemId; // 1: M4A1, 2: Mark 23, 3: Armor, 4: HE, 5: Flash, 6: Smoke, 7: AK-47, 9: Remington, 10: L96A1, 12: Armor+Helmet, 13: DefuseKit
            public int Price;
            public bool HadBefore;
            public int PrevClip;
            public int PrevReserve;
            public float PrevArmor;
            public bool PrevHelmet;
            public bool PrevDefuseKit;
            public int PrevSelectedSlot;
            public DroppedWeaponPickup SpawnedDrop;
            public float PurchasedAt;
            public string PurchasedWeaponName;
            public string PrevWeaponName;
        }
        private readonly List<ShopPurchaseRecord> _roundPurchases = new List<ShopPurchaseRecord>();

        public float FlashBlindAlpha => (_flashBlindTimer <= 0f || _flashBlindDuration <= 0f)
            ? 0f
            : Mathf.Clamp01(Mathf.Pow(_flashBlindTimer / _flashBlindDuration, 0.65f));

        public bool BoughtHEThisRound => _boughtHEThisRound;
        public bool BoughtFlashThisRound => _boughtFlashThisRound;
        public bool BoughtSmokeThisRound => _boughtSmokeThisRound;
        private bool _boughtHEThisRound;
        private bool _boughtFlashThisRound;
        private bool _boughtSmokeThisRound;

        public const int MaxGrenadesPerType = 2;

        public int GetGrenadeCount(int slotNumber)
        {
            if (slotNumber < 5 || slotNumber > 7) return 0;
            var w = weapons.Find(x => x.slotNumber == slotNumber);
            return (w != null && w.isPossessed) ? Mathf.Max(0, w.currentClipAmmo) : 0;
        }

        public bool CanPickupGrenadeSlot(int slotNumber)
        {
            return slotNumber >= 5 && slotNumber <= 7 && GetGrenadeCount(slotNumber) < MaxGrenadesPerType;
        }

        public bool HasHEGrenade => GetGrenadeCount(5) > 0;
        public bool HasFlashGrenade => GetGrenadeCount(6) > 0;
        public bool HasSmokeGrenade => GetGrenadeCount(7) > 0;

        public bool HasC4
        {
            get
            {
                var w = weapons.Find(x => x.slotNumber == 4);
                return w != null && w.isPossessed;
            }
        }

        public PlayerTeam Team => playerTeam;
        public bool IsAlive => !IsDead;
        public Transform Transform => transform;
        public Vector3 AimOrigin => playerCamera != null ? playerCamera.transform.position : transform.position + Vector3.up * 1.6f;
        public string DisplayName => GameMenuUI.GetSavedPlayerName();
        public int Kills { get; private set; }
        public int Deaths { get; private set; }
        public int Assists { get; private set; }
        public int TotalDamage { get; private set; }
        public int RoundKills { get; private set; }
        public int RoundDamage { get; private set; }
        public int MvpCount { get; private set; }
        public int CurrentMoney => Money;
        public string EquippedWeaponLabel => CurrentWeapon != null ? CurrentWeapon.weaponName : "---";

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

        public float CurrentSpread { get; private set; }
        public float LastSwitchTime { get; private set; }
        public Weapon CurrentWeapon => (weapons != null && currentWeaponIndex >= 0 && currentWeaponIndex < weapons.Count) ? weapons[currentWeaponIndex] : null;

        private void Awake()
        {
            _fpc = GetComponent<FirstPersonController>();
            _controller = GetComponent<CharacterController>();

            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>();
            }

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 0f;
            }
        }

        private void Start()
        {
            if (playerCamera != null)
            {
                playerCamera.fieldOfView = normalFOV;
                playerCamera.nearClipPlane = 0.01f; // Muy cerca para no cortar las manos del viewmodel
            }

            SetupLocalPlayerBodyLayer();
            HideWorldModelForLocalPlayer();
            if (GetComponent<SoldierWeaponArmIK>() == null)
            {
                gameObject.AddComponent<SoldierWeaponArmIK>();
            }
            EnsureGrenadeSlots();
            AssignRealWeaponSounds();
            FindMuzzles();
            EnsureWeaponViewmodelsUpdateWhenOffscreen();
            InitializeMatchEconomy(playerTeam == PlayerTeam.Terrorist);
            SetTeam(playerTeam);
        }

        private void EnsureWeaponViewmodelsUpdateWhenOffscreen()
        {
            for (int i = 0; i < weapons.Count; i++)
            {
                var obj = weapons[i]?.weaponObject;
                if (obj == null) continue;
                foreach (var smr in obj.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smr != null) smr.updateWhenOffscreen = true;
                }
            }
        }

        /// <summary>
        /// Crea (si no existe) el layer "LocalPlayerBody" (layer 8) y excluye ese layer 
        /// del culling mask de la cámara local. Así el modelo del soldado NUNCA tapa la vista,
        /// independientemente de si el jugador se agacha o mira hacia abajo.
        /// Los shadows siguen siendo visibles porque ShadowCastingMode.On los proyecta igual.
        /// </summary>
        private void SetupLocalPlayerBodyLayer()
        {
            // La cámara renderiza todas las capas visibles para que el jugador vea su propio cuerpo y piernas al mirar hacia abajo
            if (playerCamera != null)
            {
                playerCamera.cullingMask = -1; // Render all layers
            }
        }

        public void FindMuzzles()
        {
            foreach (var w in weapons)
            {
                if (w.weaponObject != null && w.muzzleTransform == null)
                {
                    var m = w.weaponObject.transform.Find("M4_Root/Main_j/MuzzlePoint");
                    if (m != null) w.muzzleTransform = m;
                    else
                    {
                        var allT = w.weaponObject.GetComponentsInChildren<Transform>(true);
                        foreach (var t in allT)
                        {
                            if (t.name.ToLower().Contains("muzzle"))
                            {
                                w.muzzleTransform = t;
                                break;
                            }
                        }
                    }
                }
            }
        }

        private void HideWorldModelForLocalPlayer()
        {
            ApplyCharacterLocalVisibility(transform.Find("SOLDADO OBJ TEXTURAS"));
            ApplyCharacterLocalVisibility(transform.Find("SWAT_Character"));
        }

        private void ApplyCharacterLocalVisibility(Transform charRoot)
        {
            if (charRoot == null) return;
            charRoot.localPosition = Vector3.zero;
            charRoot.localRotation = Quaternion.identity;

            var anim = charRoot.GetComponent<Animator>();
            if (anim != null) anim.applyRootMotion = false;

            foreach (var smr in charRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string n = smr.name.ToLower();
                if (n.Contains("mask") || n.Contains("eye") || n.Contains("eyelash") || n.Contains("head"))
                {
                    smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                }
                else
                {
                    smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    smr.updateWhenOffscreen = true;
                    smr.enabled = true;
                }
            }
        }

        private void Update()
        {
            if (_flashBlindTimer > 0f)
            {
                _flashBlindTimer = Mathf.Max(0f, _flashBlindTimer - Time.deltaTime);
            }
            for (int i = RecentDamageHits.Count - 1; i >= 0; i--)
            {
                if (Time.time - RecentDamageHits[i].Time > RecentDamageHits[i].Duration)
                {
                    RecentDamageHits.RemoveAt(i);
                }
            }

            if (IsDead || IsGameMenuBlockingInput)
            {
                NearbyPickup = null;
                _grenadePinPulled = false;
                _isDefusingActive = false;
                DefuseProgress = 0f;
                return;
            }

            bool isBuyFreeze = MatchRoundManager.Instance != null && MatchRoundManager.Instance.IsBuyFreezeActive;

            CalculateSpread();
            HandleWeaponInput();
            if (!isBuyFreeze)
            {
                HandleDefusing();
            }
            else
            {
                _isDefusingActive = false;
                DefuseProgress = 0f;
            }
            HandleAiming();
            if (!isBuyFreeze)
            {
                HandleShootingOrAction();
            }
            HandleReload();
            HandleInspect();
            HandleWeaponPickupAndDrop();
        }

        private void CalculateSpread()
        {
            var weapon = CurrentWeapon;
            if (weapon == null) return;

            if (Time.time - _lastShotTime > 0.1f)
            {
                _currentSpray = Mathf.Max(0f, _currentSpray - _sprayRecoveryRate * Time.deltaTime * 10f);
            }

            bool isMoving = _controller != null && _controller.velocity.magnitude > 0.4f;

            bool isCrouched = KerekeInput.IsHeld(GameAction.Crouch);

            float baseSp = weapon.baseSpread;
            if (isCrouched)
            {
                baseSp = weapon.crouchSpread;
            }
            else if (isMoving)
            {
                baseSp = (_fpc != null && _fpc.IsStealthWalking)
                    ? Mathf.Lerp(weapon.baseSpread, weapon.moveSpread, 0.25f)
                    : weapon.moveSpread;
            }

            if (_isAiming)
            {
                baseSp *= 0.5f;
            }

            float minSpread = (weapon.isSniperScope && _isAiming && !isMoving) ? 0.0001f : 0.0015f;
            CurrentSpread = Mathf.Clamp(baseSp + _currentSpray, minSpread, weapon.maxSpraySpread);
        }

        private static readonly int[] GrenadeSlots = { 5, 6, 7 };

        private void HandleWeaponInput()
        {
            if (KerekeInput.WasPressedThisFrame(GameAction.Slot1)) SelectSlot(1);
            else if (KerekeInput.WasPressedThisFrame(GameAction.Slot2)) SelectSlot(2);
            else if (KerekeInput.WasPressedThisFrame(GameAction.Slot3)) SelectSlot(3);
            else if (KerekeInput.WasPressedThisFrame(GameAction.Slot4)) SelectOrCycleGrenades();
            else if (KerekeInput.WasPressedThisFrame(GameAction.Slot5)) SelectSlot(4); // Bomba C4

#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
            {
                float scroll = Mouse.current.scroll.ReadValue().y;
                if (scroll > 0.1f) CycleWeapon(-1);
                else if (scroll < -0.1f) CycleWeapon(1);
            }
#else
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (scroll > 0.05f) CycleWeapon(-1);
            else if (scroll < -0.05f) CycleWeapon(1);
#endif
        }

        public void SelectOrCycleGrenades()
        {
            if (IsDead) return;
            var owned = new List<int>(3);
            for (int i = 0; i < GrenadeSlots.Length; i++)
            {
                int s = GrenadeSlots[i];
                var w = weapons.Find(x => x.slotNumber == s && x.isPossessed && x.currentClipAmmo > 0);
                if (w != null) owned.Add(s);
            }
            if (owned.Count == 0) return;

            int curSlot = CurrentWeapon != null ? CurrentWeapon.slotNumber : -1;
            int curIdx = owned.IndexOf(curSlot);
            if (curIdx >= 0)
            {
                if (owned.Count == 1) return;
                SelectSlot(owned[(curIdx + 1) % owned.Count]);
            }
            else
            {
                SelectSlot(owned[0]);
            }
        }

        public void SelectSlot(int slotNumber)
        {
            if (MatchRoundManager.Instance != null && MatchRoundManager.Instance.IsTutorialMode && CurrentWeapon != null && CurrentWeapon.slotNumber != slotNumber)
            {
                MatchRoundManager.Instance.NotifyTutorialWeaponSwitch();
            }
            if (IsDead) return;
            for (int i = 0; i < weapons.Count; i++)
            {
                if (weapons[i].slotNumber == slotNumber && weapons[i].isPossessed)
                {
                    SelectWeapon(i);
                    return;
                }
            }
        }

        public void CycleWeapon(int direction)
        {
            if (IsDead || weapons.Count == 0) return;
            int newIndex = currentWeaponIndex;
            for (int i = 0; i < weapons.Count; i++)
            {
                newIndex = (newIndex + direction + weapons.Count) % weapons.Count;
                if (weapons[newIndex].isPossessed)
                {
                    SelectWeapon(newIndex);
                    return;
                }
            }
        }

        public void SelectWeapon(int index)
        {
            if (IsDead) return;
            if (index < 0 || index >= weapons.Count) return;
            if (!weapons[index].isPossessed) return;

            currentWeaponIndex = index;
            StopReload();
            _currentSpray = 0f;
            PlantProgress = 0f;
            _isPlantingActive = false;
            _isDefusingActive = false;
            DefuseProgress = 0f;
            _grenadePinPulled = false;
            LastSwitchTime = Time.time;

            for (int i = 0; i < weapons.Count; i++)
            {
                bool isCurrent = (i == currentWeaponIndex);
                if (weapons[i].weaponObject != null)
                {
                    weapons[i].weaponObject.SetActive(isCurrent);
                    if (isCurrent)
                    {
                        foreach (var smr in weapons[i].weaponObject.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        {
                            if (smr != null)
                            {
                                smr.updateWhenOffscreen = true;
                                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                            }
                        }
                        foreach (var mr in weapons[i].weaponObject.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            if (mr != null)
                            {
                                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                            }
                        }
                    }
                }

                if (isCurrent && weapons[i].weaponAnimator != null)
                {
                    weapons[i].weaponAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    weapons[i].weaponAnimator.Rebind();
                    weapons[i].weaponAnimator.Update(0f);
                    if (HasAnimatorParameter(weapons[i].weaponAnimator, "IsPlanting", AnimatorControllerParameterType.Bool))
                    {
                        weapons[i].weaponAnimator.SetBool("IsPlanting", false);
                    }
                    if (HasAnimatorParameter(weapons[i].weaponAnimator, "PlantEnd", AnimatorControllerParameterType.Trigger))
                    {
                        weapons[i].weaponAnimator.ResetTrigger("PlantEnd");
                    }
                    if (!weapons[i].skipDrawOnEquip &&
                        HasAnimatorParameter(weapons[i].weaponAnimator, "Draw", AnimatorControllerParameterType.Trigger))
                    {
                        weapons[i].weaponAnimator.SetTrigger("Draw");
                    }
                }
            }
            _c4PlantEndTriggered = false;

            var selectedWeapon = CurrentWeapon;
            AudioClip drawClipToPlay = selectedWeapon != null
                ? (TacticalWeaponAudio.GetDrawClip(selectedWeapon.weaponName, selectedWeapon.slotNumber) ?? drawSound)
                : drawSound;
            if (drawClipToPlay != null && audioSource != null)
            {
                audioSource.pitch = 1.0f;
                audioSource.PlayOneShot(drawClipToPlay, 0.6f);
            }
        }

        private void HandleShootingOrAction()
        {
            var weapon = CurrentWeapon;
            if (weapon == null || weapon.weaponObject == null || _isReloading || IsDefusing) return;

            // Slots 5, 6 & 7: Tactical Grenades (HE / Flash / Smoke)
            if (weapon.slotNumber == 5 || weapon.slotNumber == 6 || weapon.slotNumber == 7)
            {
                HandleGrenadeThrow(weapon);
                return;
            }

            // Slot 4: C4 Bomb Planting
            if (weapon.slotNumber == 4)
            {
                HandleC4Planting(weapon);
                return;
            }

            // Slot 3: Knife Attack
            if (weapon.slotNumber == 3)
            {
                HandleKnifeAttack(weapon);
                return;
            }

            // Guns (Slots 1 & 2)
            bool shootInput = weapon.isAutomatic
                ? KerekeInput.IsHeld(GameAction.Fire)
                : KerekeInput.WasPressedThisFrame(GameAction.Fire);

            if (shootInput && Time.time >= _nextFireTime)
            {
                if (weapon.currentClipAmmo > 0)
                {
                    Shoot(weapon);
                }
                else if (weapon.reserveAmmo > 0)
                {
                    Reload();
                }
                else if (KerekeInput.WasPressedThisFrame(GameAction.Fire) && audioSource != null)
                {
                    AudioClip dry = TacticalWeaponAudio.Load(weapon.slotNumber == 2 ? "dryfire_pistol" : "dryfire_rifle");
                    if (dry != null)
                    {
                        _nextFireTime = Time.time + 0.2f;
                        float dryVol = 0.7f * TacticalAudioSettings.ShotsVolume;
                        if (dryVol > 0.001f)
                        {
                            audioSource.pitch = 1.0f;
                            audioSource.PlayOneShot(dry, dryVol);
                        }
                    }
                }
            }
        }

        private void HandleC4Planting(Weapon c4)
        {
            bool inBombSite = MatchRoundManager.Instance == null || MatchRoundManager.Instance.IsPositionInsideBombSite(transform.position, out _);
            bool holdingPlant = KerekeInput.IsHeld(GameAction.Fire);

            Animator anim = c4 != null ? c4.weaponAnimator : null;
            bool hasPlantBool = HasAnimatorParameter(anim, "IsPlanting", AnimatorControllerParameterType.Bool);
            bool hasPlantEnd = HasAnimatorParameter(anim, "PlantEnd", AnimatorControllerParameterType.Trigger);

            if (!inBombSite || (MatchRoundManager.Instance != null && MatchRoundManager.Instance.IsC4PlantedActive()))
            {
                _c4PlantEndTriggered = false;
                _nextC4ClickTime = 0f;
                _isPlantingActive = false;
                if (hasPlantBool) anim.SetBool("IsPlanting", false);
                PlantProgress = 0f;
                return;
            }

            if (holdingPlant)
            {
                _isPlantingActive = true;
                if (anim != null && HasAnimatorParameter(anim, "Inspect", AnimatorControllerParameterType.Trigger))
                {
                    anim.ResetTrigger("Inspect");
                }
                if (hasPlantBool) anim.SetBool("IsPlanting", true);

                if (Time.time >= _nextC4ClickTime)
                {
                    _nextC4ClickTime = Time.time + 0.42f;
                    AudioClip clickClip = TacticalWeaponAudio.Load("c4_click");
                    if (clickClip != null && audioSource != null)
                    {
                        audioSource.PlayOneShot(clickClip, 0.65f);
                    }
                }

                PlantProgress += Time.deltaTime / 3.0f; // 3 seconds to plant
                if (hasPlantEnd && !_c4PlantEndTriggered && PlantProgress >= 0.83f)
                {
                    _c4PlantEndTriggered = true;
                    anim.SetTrigger("PlantEnd");
                }
                if (PlantProgress >= 1f)
                {
                    _nextC4ClickTime = 0f;
                    _isPlantingActive = false;
                    CompletePlanting(c4);
                }
            }
            else
            {
                _c4PlantEndTriggered = false;
                _nextC4ClickTime = 0f;
                _isPlantingActive = false;
                if (hasPlantBool) anim.SetBool("IsPlanting", false);
                PlantProgress = 0f;
            }
        }

        private void CompletePlanting(Weapon c4)
        {
            if (MatchRoundManager.Instance != null)
            {
                if (!MatchRoundManager.Instance.IsPositionInsideBombSite(transform.position, out _) ||
                    MatchRoundManager.Instance.IsC4PlantedActive())
                {
                    PlantProgress = 0f;
                    _c4PlantEndTriggered = false;
                    return;
                }
            }

            PlantProgress = 0f;
            _c4PlantEndTriggered = false;
            if (c4 != null && c4.weaponAnimator != null &&
                HasAnimatorParameter(c4.weaponAnimator, "IsPlanting", AnimatorControllerParameterType.Bool))
            {
                c4.weaponAnimator.SetBool("IsPlanting", false);
            }
            if (c4 != null) c4.isPossessed = false;

            // Calcular punto seguro de plantado: sobre cajas/objetos si el jugador apunta arriba de ellos,
            // o sobre la superficie libre frente al jugador evitando siempre quedar incrustada dentro de colliders.
            ResolveC4PlantTransform(out Vector3 plantPos, out Quaternion plantRot);

            GameObject bombObj;
            if (c4WorldPrefab != null)
            {
                bombObj = Instantiate(c4WorldPrefab, plantPos, plantRot);
                bombObj.name = "Planted_C4";
            }
            else
            {
                bombObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bombObj.name = "Planted_C4";
                bombObj.transform.SetPositionAndRotation(plantPos, plantRot);
                bombObj.transform.localScale = new Vector3(0.35f, 0.15f, 0.25f);
                var bCol = bombObj.GetComponent<Collider>();
                if (bCol != null) bCol.isTrigger = false;
                var bMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                bMat.color = new Color(0.7f, 0.2f, 0.15f);
                bombObj.GetComponent<Renderer>().sharedMaterial = bMat;
            }

            if (bombObj.GetComponent<C4Bomb>() == null)
            {
                bombObj.AddComponent<C4Bomb>();
            }

            DepenetratePlantedC4(bombObj);
            MatchRoundManager.Instance?.NotifyBombPlanted(this);
            var netMgr = KerekeNetworkManager.Instance;
            if (netMgr != null && netMgr.IsMultiplayer && NetworkMatchState.Instance != null && Unity.Netcode.NetworkManager.Singleton != null)
            {
                if (netMgr.IsHostSession)
                {
                    NetworkMatchState.Instance.BroadcastBombPlantedFromServer(bombObj.transform.position, bombObj.transform.rotation);
                }
                else
                {
                    NetworkMatchState.Instance.RequestPlantBombRpc(bombObj.transform.position, bombObj.transform.rotation, Unity.Netcode.NetworkManager.Singleton.LocalClientId);
                }
            }

            Debug.Log("[Kereke] ¡BOMBA PLANTADA! CUENTA REGRESIVA DE 45 SEGUNDOS.");

            // Switch back to best available weapon (Rifle -> Pistol -> Knife)
            if (c4 != null && c4.weaponObject != null) c4.weaponObject.SetActive(false);
            SelectFirstAvailableWeapon();
        }

        private bool TryRaycastIgnoringPlayer(Vector3 origin, Vector3 dir, float maxDist, out RaycastHit bestHit, Transform extraIgnore = null)
        {
            bestHit = default;
            var hits = Physics.RaycastAll(origin, dir, maxDist, ~0, QueryTriggerInteraction.Ignore);
            float minD = float.MaxValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null || col.transform.IsChildOf(transform)) continue;
                if (extraIgnore != null && col.transform.IsChildOf(extraIgnore)) continue;
                if (hits[i].distance < minD)
                {
                    minD = hits[i].distance;
                    bestHit = hits[i];
                    found = true;
                }
            }
            return found;
        }

        private bool TrySphereCastIgnoringPlayer(Vector3 origin, float radius, Vector3 dir, float maxDist, out RaycastHit bestHit)
        {
            bestHit = default;
            var hits = Physics.SphereCastAll(origin, radius, dir, maxDist, ~0, QueryTriggerInteraction.Ignore);
            float minD = float.MaxValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider == null || hits[i].collider.transform.IsChildOf(transform)) continue;
                if (hits[i].distance < minD)
                {
                    minD = hits[i].distance;
                    bestHit = hits[i];
                    found = true;
                }
            }
            return found;
        }

        private void ResolveC4PlantTransform(out Vector3 plantPos, out Quaternion plantRot)
        {
            Vector3 flatFwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (flatFwd.sqrMagnitude < 1e-4f) flatFwd = Vector3.forward;
            flatFwd.Normalize();
            plantRot = Quaternion.LookRotation(flatFwd, Vector3.up);

            Vector3 xzCandidate = transform.position + flatFwd * 0.68f;
            float castTopY = transform.position.y + 1.85f;

            // 1) Si el jugador apunta directamente a la parte superior (o borde superior) de una caja/superficie dentro de alcance, plantar ahi arriba
            if (playerCamera != null)
            {
                Ray aimRay = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                if (TryRaycastIgnoringPlayer(aimRay.origin, aimRay.direction, 2.6f, out RaycastHit aimHit))
                {
                    Vector2 hDelta = new Vector2(aimHit.point.x - transform.position.x, aimHit.point.z - transform.position.z);
                    float dy = aimHit.point.y - transform.position.y;
                    if (aimHit.normal.y >= 0.70f && hDelta.magnitude <= 2.0f && dy >= -1.2f && dy <= 1.55f)
                    {
                        plantPos = aimHit.point;
                        return;
                    }

                    // Borde superior de caja alcanzable (e.g. hasta altura del pecho del jugador)
                    Bounds cb = aimHit.collider.bounds;
                    if (aimHit.normal.y < 0.70f && hDelta.magnitude <= 1.85f &&
                        cb.max.y <= transform.position.y + 1.35f &&
                        aimHit.point.y >= cb.max.y - 0.35f)
                    {
                        Vector3 inward = new Vector3(-aimHit.normal.x, 0f, -aimHit.normal.z);
                        if (inward.sqrMagnitude > 1e-4f) inward.Normalize();
                        Vector3 topProbe = new Vector3(aimHit.point.x, cb.max.y + 0.35f, aimHit.point.z) + inward * 0.20f;
                        if (TryRaycastIgnoringPlayer(topProbe, Vector3.down, 1.0f, out RaycastHit lipTopHit) && lipTopHit.normal.y >= 0.70f)
                        {
                            plantPos = lipTopHit.point;
                            return;
                        }
                    }
                }
            }

            // 2) Barrido horizontal a altura de cintura para no meter el punto dentro de cajas/paredes frontales
            Vector3 sweepOrigin = transform.position + Vector3.up * 0.45f;
            if (TrySphereCastIgnoringPlayer(sweepOrigin, 0.16f, flatFwd, 0.68f, out RaycastHit wallHit))
            {
                float safeDist = Mathf.Max(0.18f, wallHit.distance - 0.03f);
                xzCandidate = transform.position + flatFwd * safeDist;
            }

            // 3) Raycast vertical desde arriba de la cabeza del jugador para apoyar sobre objetos y nunca nacer dentro de un collider
            Vector3 downOrigin = new Vector3(xzCandidate.x, castTopY, xzCandidate.z);
            if (TryRaycastIgnoringPlayer(downOrigin, Vector3.down, 4.5f, out RaycastHit topHit))
            {
                plantPos = topHit.point;
            }
            else
            {
                plantPos = new Vector3(xzCandidate.x, transform.position.y, xzCandidate.z);
            }
        }

        private void DepenetratePlantedC4(GameObject bombObj)
        {
            if (bombObj == null) return;
            Collider bombCol = bombObj.GetComponent<Collider>();
            if (bombCol == null) return;

            var overlapBuf = new Collider[16];
            for (int iter = 0; iter < 6; iter++)
            {
                Vector3 boxCenter = bombObj.transform.TransformPoint(bombCol is BoxCollider bc ? bc.center : new Vector3(0f, 0.045f, 0f));
                Vector3 halfExt = (bombCol is BoxCollider bc2 ? bc2.size * 0.5f : new Vector3(0.11f, 0.045f, 0.145f)) + new Vector3(0.01f, 0.005f, 0.01f);
                int count = Physics.OverlapBoxNonAlloc(boxCenter, halfExt, overlapBuf, bombObj.transform.rotation, ~0, QueryTriggerInteraction.Ignore);

                bool pushed = false;
                for (int i = 0; i < count; i++)
                {
                    Collider other = overlapBuf[i];
                    if (other == null || other == bombCol || other.transform.IsChildOf(transform) || other.transform.IsChildOf(bombObj.transform)) continue;

                    if (Physics.ComputePenetration(
                        bombCol, bombObj.transform.position, bombObj.transform.rotation,
                        other, other.transform.position, other.transform.rotation,
                        out Vector3 penDir, out float penDist))
                    {
                        if (penDist > 0.002f)
                        {
                            // Si casi todo el solapamiento es vertical hacia abajo contra un objeto, subir sobre su cara superior si es baja,
                            // o empujar lateralmente para nunca quedar escondida adentro
                            bombObj.transform.position += penDir * (penDist + 0.008f);
                            pushed = true;
                        }
                    }
                }
                if (!pushed) break;
            }

            // Re-apoyar al suelo/caja debajo ignorando la propia bomba para que nunca quede flotando ni hundida
            Vector3 snapOrigin = bombObj.transform.position + Vector3.up * 0.30f;
            if (TryRaycastIgnoringPlayer(snapOrigin, Vector3.down, 2.5f, out RaycastHit supportHit, bombObj.transform))
            {
                bombObj.transform.position = supportHit.point;
                var renderers = bombObj.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length > 0)
                {
                    Bounds b = renderers[0].bounds;
                    for (int r = 1; r < renderers.Length; r++)
                    {
                        if (renderers[r] != null) b.Encapsulate(renderers[r].bounds);
                    }
                    if (b.min.y < supportHit.point.y + 0.005f)
                    {
                        bombObj.transform.position += Vector3.up * ((supportHit.point.y + 0.005f) - b.min.y);
                    }
                }
            }
        }

        private void HandleDefusing()
        {
            if (playerTeam != PlayerTeam.CounterTerrorist)
            {
                _isDefusingActive = false;
                DefuseProgress = 0f;
                return;
            }

            var bomb = C4Bomb.Instance;
            if (bomb == null || !bomb.isPlanted || bomb.isDefused || bomb.isExploded)
            {
                _isDefusingActive = false;
                DefuseProgress = 0f;
                return;
            }

            float dist = Vector3.Distance(transform.position, bomb.transform.position);
            bool holdingE = KerekeInput.IsHeld(GameAction.Use);

            if (dist < 2.8f && holdingE)
            {
                bool justStarted = !_isDefusingActive;
                _isDefusingActive = true;
                _isAiming = false;
                _grenadePinPulled = false;
                StopReload();
                if (justStarted)
                {
                    bomb.PlayDefuseStartSound();
                }

                // Ensure defusing always takes noticeably longer than planting (3.0s); Defuse Kit halves defuse time (4.0s vs 8.0s)
                float dur = bomb.GetDefuseDuration(hasDefuseKit);
                DefuseProgress += Time.deltaTime / dur;
                if (DefuseProgress >= 1f)
                {
                    _isDefusingActive = false;
                    DefuseProgress = 0f;
                    MatchRoundManager.Instance?.NotifyBombDefused(this);
                    bomb.Defuse();
                    if (KerekeNetworkManager.Instance != null && KerekeNetworkManager.Instance.IsMultiplayer && NetworkMatchState.Instance != null && Unity.Netcode.NetworkManager.Singleton != null)
                    {
                        NetworkMatchState.Instance.RequestDefuseBombRpc(Unity.Netcode.NetworkManager.Singleton.LocalClientId);
                    }
                }
            }
            else
            {
                // Cancelling defuse (releasing key or moving away) resets progress immediately so player must restart defusal after fighting
                _isDefusingActive = false;
                DefuseProgress = 0f;
            }
        }

        private void HandleKnifeAttack(Weapon knife)
        {
            bool slash = KerekeInput.WasPressedThisFrame(GameAction.Fire);
            bool stab = KerekeInput.WasPressedThisFrame(GameAction.Aim);

            if ((slash || stab) && Time.time >= _nextFireTime)
            {
                _nextFireTime = Time.time + (stab ? 0.8f : 0.4f);
                float damage = stab ? 90f : 45f;

                if (knife.weaponAnimator != null)
                {
                    if (HasAnimatorParameter(knife.weaponAnimator, "Inspect", AnimatorControllerParameterType.Trigger))
                        knife.weaponAnimator.ResetTrigger("Inspect");
                    string trig = stab ? "Stab" : "Slash";
                    if (HasAnimatorParameter(knife.weaponAnimator, trig, AnimatorControllerParameterType.Trigger))
                        knife.weaponAnimator.SetTrigger(trig);
                }

                Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                MatchRoundManager.Instance?.BroadcastNoise(transform.position, 6.0f, playerTeam, this);
                if (TryRaycastIgnoringPlayer(ray.origin, ray.direction, 2.2f, out RaycastHit hit))
                {
                    var hitbox = hit.collider.GetComponent<DamageHitbox>();
                    var target = hitbox != null ? hitbox.Owner : hit.collider.GetComponentInParent<ICombatant>();
                    bool hitBody = target != null && target.IsAlive && target.Team != playerTeam;
                    if (audioSource != null)
                    {
                        string hitClipName = stab
                            ? "knife_stab"
                            : new[] { "knife_hit1", "knife_hit2", "knife_hit3", "knife_hit4" }[Random.Range(0, 4)];
                        AudioClip kClip = hitBody
                            ? TacticalWeaponAudio.Load(hitClipName)
                            : TacticalWeaponAudio.Load("knife_hitwall1");
                        if (kClip != null)
                        {
                            audioSource.pitch = Random.Range(0.96f, 1.04f);
                            audioSource.PlayOneShot(kClip, hitBody ? 0.85f : 0.75f);
                        }
                    }
                    ApplyPlayerHit(hit, damage, true);
                    Debug.Log($"[Kereke Knife] {(stab ? "PUÑALADA" : "CUCHILLAZO")} en {hit.collider.name} (-{damage} HP)");
                }
                else if (audioSource != null)
                {
                    AudioClip slashClip = TacticalWeaponAudio.Load(Random.value < 0.5f ? "knife_slash1" : "knife_slash2");
                    if (slashClip != null)
                    {
                        audioSource.pitch = stab ? 0.88f : Random.Range(0.97f, 1.04f);
                        audioSource.PlayOneShot(slashClip, 0.72f);
                    }
                }
            }
        }

        private void Shoot(Weapon weapon)
        {
            _nextFireTime = Time.time + weapon.fireRate;
            _lastShotTime = Time.time;
            weapon.currentClipAmmo--;
            MatchRoundManager.Instance?.NotifyTutorialShot();
            _currentSpray = Mathf.Min(weapon.maxSpraySpread, _currentSpray + weapon.sprayIncreasePerShot);

            // 1. Fire Animation (omitir clip Fire roto en AK-47 y L96A1 que lanza el arma hacia la cara; usar retroceso procedimental limpio)
            if (weapon.weaponAnimator != null && weapon.weaponName != "AK-47" && weapon.weaponName != "L96A1")
            {
                if (weapon.skipDrawOnEquip)
                {
                    weapon.weaponAnimator.Play("Fire", 0, 0f);
                }
                else
                {
                    weapon.weaponAnimator.SetTrigger("Fire");
                }
            }

            // 2. Sound Effect + alerta acústica a bots enemigos
            AudioClip clipToPlay = TacticalWeaponAudio.GetShootClip(weapon.weaponName, weapon.slotNumber)
                ?? (weapon.customShootSound != null ? weapon.customShootSound : shootSound);
            if (clipToPlay != null && audioSource != null)
            {
                float shootVol = 0.88f * TacticalAudioSettings.ShotsVolume;
                if (shootVol > 0.001f)
                {
                    audioSource.pitch = Random.Range(0.97f, 1.03f);
                    audioSource.PlayOneShot(clipToPlay, shootVol);
                }
                AudioClip cycleClip = TacticalWeaponAudio.GetPostShotCycleClip(weapon.weaponName, out float cycleDelay);
                if (cycleClip != null)
                {
                    StartCoroutine(PlayDelayedClipRoutine(cycleClip, cycleDelay, 0.55f * TacticalAudioSettings.ShotsVolume));
                }
            }
            MatchRoundManager.Instance?.BroadcastNoise(transform.position, 28f, playerTeam, this);

            // 3. Spread and Trajectory BEFORE recoil kick so the bullet fires at the exact aimed point
            Vector3 camOrigin = playerCamera.transform.position;
            Vector3 aimRight = playerCamera.transform.right;
            Vector3 aimUp = playerCamera.transform.up;
            Vector3 aimFwd = playerCamera.transform.forward;
            int pellets = Mathf.Max(1, weapon.pelletsPerShot);
            Vector3 muzzlePos = (weapon.muzzleTransform != null)
                ? weapon.muzzleTransform.position
                : (camOrigin + aimFwd * 0.55f + aimRight * 0.12f - aimUp * 0.10f);
            Vector3 firstDir = aimFwd;

            for (int p = 0; p < pellets; p++)
            {
                Vector3 spreadOffset = (aimRight * Random.Range(-1f, 1f) + aimUp * Random.Range(-1f, 1f)) * CurrentSpread;
                Vector3 shootDirection = (aimFwd + spreadOffset).normalized;
                if (p == 0) firstDir = shootDirection;

                Vector3 endPoint = camOrigin + shootDirection * 150f;
                if (TryRaycastIgnoringPlayer(camOrigin, shootDirection, 150f, out RaycastHit hit))
                {
                    endPoint = hit.point;
                    ApplyPlayerHit(hit, weapon.damage, false);
                }

                Vector3 tracerStart = muzzlePos + shootDirection * 0.035f;
                StartCoroutine(TacticalCombatFX.SpawnBulletTracer(tracerStart, endPoint, false));
            }

            StartCoroutine(TacticalCombatFX.SpawnMuzzleFlash(muzzlePos + firstDir * 0.035f, Quaternion.LookRotation(firstDir), 0.075f));
            if (KerekeNetworkManager.Instance != null && KerekeNetworkManager.Instance.IsMultiplayer && NetworkMatchState.Instance != null && Unity.Netcode.NetworkManager.Singleton != null)
            {
                NetworkMatchState.Instance.BroadcastShotRpc(Unity.Netcode.NetworkManager.Singleton.LocalClientId, muzzlePos, firstDir, weapon.weaponName);
            }

            // 4. Camera Recoil Kick AFTER the bullet is fired
            if (_fpc != null && weapon.recoilKick > 0f)
            {
                _fpc.AddRecoil(weapon.recoilKick);
            }
        }

        private void ApplyPlayerHit(RaycastHit hit, float baseDamage, bool isKnife)
        {
            var hitbox = hit.collider != null ? hit.collider.GetComponent<DamageHitbox>() : null;
            ICombatant target = hitbox != null ? hitbox.Owner : hit.collider?.GetComponentInParent<ICombatant>();
            if (target != null && target.IsAlive && target.Team != playerTeam)
            {
                bool isHead = !isKnife && hitbox != null && hitbox.isHead;
                float mult = !isKnife && hitbox != null ? hitbox.damageMultiplier : 1f;
                if (target is BotAgent botTarget && CurrentWeapon != null)
                {
                    botTarget.SetPendingDamageWeapon(CurrentWeapon.weaponName);
                }
                target.ReceiveDamage(baseDamage * mult, hit.point, hit.normal, isHead, this);
                LastHitTime = Time.time;
                LastHitWasHeadshot = isHead;
                TacticalCombatFX.SpawnBodyImpact(hit.point, hit.normal, isHead);

                if (audioSource != null)
                {
                    if (isHead)
                    {
                        audioSource.pitch = Random.Range(0.97f, 1.04f);
                        audioSource.PlayOneShot(TacticalWeaponAudio.Load("headshot2") ?? TacticalCombatFX.GetHeadshotDinkClip(), 0.78f);
                    }
                    else
                    {
                        audioSource.pitch = Random.Range(0.95f, 1.05f);
                        audioSource.PlayOneShot(TacticalCombatFX.GetBodyHitConfirmClip(), 0.38f);
                    }
                }
            }
            else
            {
                TacticalCombatFX.SpawnWorldImpact(hit.point, hit.normal);
                if (!isKnife && Time.time - _lastRicochetTime >= 0.06f)
                {
                    _lastRicochetTime = Time.time;
                    string[] ricPool = { "ric_conc-1", "ric_conc-2", "ric_metal-1", "ric_metal-2" };
                    AudioClip ricClip = TacticalWeaponAudio.Load(ricPool[Random.Range(0, ricPool.Length)]);
                    if (ricClip != null)
                    {
                        AudioSource.PlayClipAtPoint(ricClip, hit.point, 0.22f);
                    }
                }
            }
        }

        private void HandleReload()
        {
            var weapon = CurrentWeapon;
            if (weapon == null || _isReloading || IsDefusing || weapon.slotNumber >= 3) return;

            bool reloadKey = KerekeInput.WasPressedThisFrame(GameAction.Reload);

            if (reloadKey && weapon.currentClipAmmo < weapon.maxClipAmmo && weapon.reserveAmmo > 0)
            {
                Reload();
            }
        }

        public void Reload()
        {
            if (_isReloading) return;
            var weapon = CurrentWeapon;
            if (weapon == null || weapon.reserveAmmo <= 0 || weapon.currentClipAmmo == weapon.maxClipAmmo || weapon.slotNumber >= 3) return;

            _reloadCoroutine = StartCoroutine(ReloadRoutine(weapon));
        }

        private IEnumerator ReloadRoutine(Weapon weapon)
        {
            _isReloading = true;
            if (weapon.weaponAnimator != null)
            {
                weapon.weaponAnimator.ResetTrigger("Reload");
                weapon.weaponAnimator.SetTrigger("Reload");
            }

            StopReloadAudio();
            _reloadAudioCoroutine = StartCoroutine(PlayReloadStepsRoutine(weapon));

            float duration = weapon.reloadDuration > 0.1f ? weapon.reloadDuration : 2.8f;
            if (weapon.weaponName == "Remington 870" && weapon.weaponAnimator != null)
            {
                float elapsed = 0f;
                bool enteredReload = false;
                while (elapsed < duration)
                {
                    elapsed += Time.deltaTime;
                    var st = weapon.weaponAnimator.GetCurrentAnimatorStateInfo(0);
                    bool inTrans = weapon.weaponAnimator.IsInTransition(0);
                    bool isReloadState = st.IsName("Reload") || (inTrans && weapon.weaponAnimator.GetNextAnimatorStateInfo(0).IsName("Reload"));
                    if (isReloadState)
                    {
                        enteredReload = true;
                        // Cuando la animacion de Reload ya termino su ciclo y esta saliendo a Idle, completar recarga sin espera muerta
                        if (st.IsName("Reload") && !inTrans && st.normalizedTime >= 0.94f)
                            break;
                    }
                    else if (enteredReload)
                    {
                        break;
                    }
                    yield return null;
                }
            }
            else
            {
                yield return new WaitForSeconds(duration);
            }

            if (weapon.weaponAnimator != null)
            {
                weapon.weaponAnimator.ResetTrigger("Reload");
            }

            int needed = weapon.maxClipAmmo - weapon.currentClipAmmo;
            int toLoad = Mathf.Min(needed, weapon.reserveAmmo);
            weapon.currentClipAmmo += toLoad;
            weapon.reserveAmmo -= toLoad;

            _isReloading = false;
            _reloadCoroutine = null;
        }

        private void HandleInspect()
        {
            var weapon = CurrentWeapon;
            if (weapon == null || _isReloading || IsPlanting || IsDefusing) return;

            bool inspectPressed = KerekeInput.WasPressedThisFrame(GameAction.Inspect);

            if (inspectPressed)
            {
                InspectWeapon();
            }
        }

        public void InspectWeapon()
        {
            if (IsDead) return;
            var weapon = CurrentWeapon;
            if (weapon == null || weapon.weaponAnimator == null || _isReloading) return;
            if (weapon.weaponName == "AK-47" || weapon.weaponName == "AKM" || weapon.weaponName == "L96A1") return;

            if (HasAnimatorParameter(weapon.weaponAnimator, "Inspect", AnimatorControllerParameterType.Trigger))
            {
                weapon.weaponAnimator.ResetTrigger("Inspect");
                weapon.weaponAnimator.SetTrigger("Inspect");
            }
        }

        public void SetTeam(PlayerTeam newTeam, bool restartRound = false)
        {
            playerTeam = newTeam;
            if (newTeam == PlayerTeam.Terrorist)
            {
                hasDefuseKit = false;
            }
            if (newTeam == PlayerTeam.CounterTerrorist)
            {
                for (int i = 0; i < weapons.Count; i++)
                {
                    if (weapons[i].slotNumber == 4) weapons[i].isPossessed = false;
                }
                if (CurrentWeapon != null && CurrentWeapon.slotNumber == 4)
                {
                    SelectSlot(1);
                }
            }
            else if (MatchRoundManager.Instance == null)
            {
                for (int i = 0; i < weapons.Count; i++)
                {
                    if (weapons[i].slotNumber == 4)
                    {
                        weapons[i].isPossessed = (C4Bomb.Instance == null || !C4Bomb.Instance.isPlanted);
                    }
                }
            }
            if (_fpc != null) _fpc.OnTeamChanged(newTeam);
            var armIk = GetComponent<SoldierWeaponArmIK>();
            if (armIk != null) armIk.RefreshCharacterSkin();
            Debug.Log($"[Kereke] Rol cambiado a: {(newTeam == PlayerTeam.Terrorist ? "TERRORISTA" : "POLICÍA (CT)")}");

            if (restartRound && MatchRoundManager.Instance != null)
            {
                MatchRoundManager.Instance.StartNewRound();
            }
        }

        public void SetLastHitMetadata(string weaponName, bool wasHeadshot, Vector3 sourcePos)
        {
            _lastHitWeaponName = weaponName;
            _lastHitWasHeadshot = wasHeadshot;
            _lastHitMetadataFrame = Time.frameCount;
            if (sourcePos != Vector3.zero)
            {
                AddDamageIndicatorHit(sourcePos, 1.9f);
            }
        }

        public void TriggerFlashBlind(float duration)
        {
            if (IsDead || duration <= 0.05f) return;
            if (duration > _flashBlindTimer)
            {
                _flashBlindTimer = duration;
                _flashBlindDuration = duration;
            }
            if (audioSource != null && Time.time - _lastFlashRingTime >= 1.05f)
            {
                _lastFlashRingTime = Time.time;
                var clip = GetOrCreateFlashRingClip();
                if (clip != null)
                {
                    float intensity = Mathf.Clamp01(duration / 3.8f);
                    audioSource.PlayOneShot(clip, Mathf.Lerp(0.08f, 0.22f, intensity));
                }
            }
        }

        private static AudioClip GetOrCreateFlashRingClip()
        {
            if (_flashRingClip != null) return _flashRingClip;
            const int sr = 44100;
            const float dur = 1.35f;
            int len = Mathf.RoundToInt(sr * dur);
            var clip = AudioClip.Create("Kereke_FlashRing_Mild", len, 1, sr, false);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float fadeIn = Mathf.Clamp01(t / 0.07f);
                float decay = Mathf.Exp(-t * 2.5f);
                float tailFade = Mathf.Clamp01((dur - t) / 0.15f);
                float tone = Mathf.Sin(2f * Mathf.PI * 1620f * t) * 0.55f +
                             Mathf.Sin(2f * Mathf.PI * 2040f * t) * 0.35f;
                data[i] = tone * fadeIn * decay * tailFade * 0.26f;
            }
            clip.SetData(data, 0);
            _flashRingClip = clip;
            return _flashRingClip;
        }

        private void AddDamageIndicatorHit(Vector3 sourcePos, float duration)
        {
            RecentDamageHits.Add(new DamageIndicatorHit
            {
                SourceWorldPos = sourcePos,
                Time = Time.time,
                Duration = duration
            });
            while (RecentDamageHits.Count > 6)
            {
                RecentDamageHits.RemoveAt(0);
            }
        }

        public void ReceiveDamage(float rawDamage, Vector3 hitPoint, Vector3 hitNormal, bool isHeadshot, ICombatant attacker)
        {
            if (IsDead || rawDamage <= 0f) return;

            if (_lastHitMetadataFrame != Time.frameCount)
            {
                _lastHitWeaponName = attacker != null && !string.IsNullOrEmpty(attacker.EquippedWeaponLabel)
                    ? attacker.EquippedWeaponLabel
                    : null;
                _lastHitWasHeadshot = isHeadshot;
            }
            if (attacker != null && attacker.Transform != null)
            {
                AddDamageIndicatorHit(attacker.Transform.position, 1.9f);
            }
            else if (hitPoint != Vector3.zero)
            {
                AddDamageIndicatorHit(hitPoint, 1.9f);
            }

            float prevHp = health;
            float hpLoss;
            if (isHeadshot)
            {
                if (hasHelmet && armor > 0f)
                {
                    float mitigated = rawDamage >= 200f ? rawDamage * 0.85f : rawDamage * 0.62f;
                    float armorAbsorb = Mathf.Min(armor, mitigated * 0.45f);
                    armor = Mathf.Max(0f, armor - armorAbsorb);
                    hpLoss = Mathf.Max(0f, mitigated - armorAbsorb * 0.5f);
                    if (audioSource != null)
                    {
                        AudioClip helmClip = TacticalWeaponAudio.Load("headshot2") ?? TacticalCombatFX.GetHeadshotDinkClip();
                        if (helmClip != null) audioSource.PlayOneShot(helmClip, 0.65f);
                    }
                }
                else
                {
                    // Sin casco, el impacto en la cabeza ignora la protección del chaleco
                    hpLoss = rawDamage;
                }
            }
            else
            {
                float armorAbsorb = Mathf.Min(armor, rawDamage * 0.45f);
                armor = Mathf.Max(0f, armor - armorAbsorb);
                hpLoss = Mathf.Max(0f, rawDamage - armorAbsorb * 0.5f);
            }
            health = Mathf.Max(0f, health - hpLoss);
            float actualLoss = Mathf.Max(0f, prevHp - health);
            if (attacker != null && actualLoss > 0f)
            {
                MatchRoundManager.Instance?.RecordCombatDamage(attacker, this, actualLoss);
            }
            LastDamageTime = Time.time;

            if (health <= 0f)
            {
                Die(attacker);
            }
        }

        public void ReceiveExplosionDamage(float rawDamage, float distance)
        {
            ApplyExplosionDamage(rawDamage, distance);
        }

        public void ApplyExplosionDamage(float rawDamage, float distance)
        {
            if (IsDead || rawDamage <= 0f) return;

            if (_lastHitMetadataFrame != Time.frameCount)
            {
                _lastHitWeaponName = "C4";
                _lastHitWasHeadshot = false;
                if (C4Bomb.Instance != null)
                {
                    AddDamageIndicatorHit(C4Bomb.Instance.transform.position, 2.0f);
                }
            }

            float armorAbsorb = Mathf.Min(armor, rawDamage * 0.45f);
            armor = Mathf.Max(0f, armor - armorAbsorb);
            float hpLoss = Mathf.Max(0f, rawDamage - armorAbsorb * 0.5f);
            health = Mathf.Max(0f, health - hpLoss);
            LastDamageTime = Time.time;

            Debug.Log($"[Kereke C4] Daño por explosion a {distance:F1}m: -{hpLoss:F1} HP | Vida={health:F0} Chaleco={armor:F0}");
            if (health <= 0f)
            {
                Die(null);
            }
        }

        public void Die(ICombatant attacker = null)
        {
            if (IsDead) return;
            IsDead = true;
            health = 0f;
            _isReloading = false;
            _isAiming = false;
            _grenadePinPulled = false;
            _flashBlindTimer = 0f;
            _isPlantingActive = false;
            PlantProgress = 0f;
            _isDefusingActive = false;
            DefuseProgress = 0f;
            if (_reloadCoroutine != null)
            {
                StopCoroutine(_reloadCoroutine);
                _reloadCoroutine = null;
            }
            // Soltar arma principal si tenía, si no la pistola equipada
            var primaryOwned = weapons.Find(x => x.slotNumber == 1 && x.isPossessed);
            var dropFirearm = primaryOwned ?? ((CurrentWeapon != null && (CurrentWeapon.slotNumber == 1 || CurrentWeapon.slotNumber == 2) && CurrentWeapon.isPossessed) ? CurrentWeapon : null);
            if (dropFirearm != null)
            {
                MatchRoundManager.Instance?.SpawnDroppedWeapon(
                    dropFirearm.slotNumber, dropFirearm.weaponName, dropFirearm.currentClipAmmo, dropFirearm.reserveAmmo,
                    transform.position + Vector3.up * 0.85f, transform.forward);
                dropFirearm.isPossessed = false;
            }
            // Si el jugador terrorista cargaba la C4 al morir, la suelta en el suelo
            if (playerTeam == PlayerTeam.Terrorist)
            {
                var c4Slot = weapons.Find(x => x.slotNumber == 4 && x.isPossessed);
                if (c4Slot != null)
                {
                    c4Slot.isPossessed = false;
                    MatchRoundManager.Instance?.SpawnDroppedWeapon(
                        4, "C4", 1, 0,
                        transform.position + Vector3.up * 0.85f, transform.right * 0.35f + transform.forward * 0.3f);
                }
            }
            // Soltar granadas que llevara el jugador al morir (1 pickup por unidad)
            for (int gIdx = 5; gIdx <= 7; gIdx++)
            {
                var gw = weapons.Find(x => x.slotNumber == gIdx && x.isPossessed && x.currentClipAmmo > 0);
                if (gw != null)
                {
                    int dropCount = Mathf.Clamp(gw.currentClipAmmo, 1, MaxGrenadesPerType);
                    gw.isPossessed = false;
                    gw.currentClipAmmo = 0;
                    string gName = gIdx == 5 ? "Granada HE" : (gIdx == 6 ? "Granada Flash" : "Granada de Humo");
                    for (int c = 0; c < dropCount; c++)
                    {
                        Vector3 sideToss = transform.right * ((gIdx - 6) * 0.32f + c * 0.18f) + transform.forward * (0.25f + c * 0.15f);
                        MatchRoundManager.Instance?.SpawnDroppedWeapon(gIdx, gName, 1, 0, transform.position + Vector3.up * 0.85f, sideToss);
                    }
                }
            }
            // Soltar Kit de desactivación si era CT y lo tenía
            if (playerTeam == PlayerTeam.CounterTerrorist && hasDefuseKit)
            {
                hasDefuseKit = false;
                MatchRoundManager.Instance?.SpawnDroppedWeapon(
                    8, "Kit de Desactivación", 1, 0,
                    transform.position + Vector3.up * 0.85f, -transform.right * 0.35f + transform.forward * 0.25f);
            }
            for (int i = 0; i < weapons.Count; i++)
            {
                if (weapons[i].weaponObject != null)
                {
                    weapons[i].weaponObject.SetActive(false);
                }
            }
            var ik = GetComponent<SoldierWeaponArmIK>();
            if (ik != null) ik.enabled = false;
            if (_fpc != null) _fpc.OnPlayerDied();
            if (MatchRoundManager.Instance != null)
            {
                MatchRoundManager.Instance.NotifyCombatantDied(this, attacker, _lastHitWeaponName, _lastHitWasHeadshot);
            }
            _lastHitWeaponName = null;
            _lastHitWasHeadshot = false;

            Debug.Log("[Kereke] JUGADOR ELIMINADO.");
        }

        public void ResetAllWeaponAmmoForNewRound(bool giveC4)
        {
            for (int i = 0; i < weapons.Count; i++)
            {
                var w = weapons[i];
                if (w.slotNumber <= 2)
                {
                    w.currentClipAmmo = w.maxClipAmmo;
                    w.reserveAmmo = w.defaultReserveAmmo > 0 ? w.defaultReserveAmmo : (w.slotNumber == 1 ? 90 : 48);
                }
                else if (w.slotNumber == 4)
                {
                    w.isPossessed = giveC4;
                }
            }
            if (!giveC4 && CurrentWeapon != null && CurrentWeapon.slotNumber == 4)
            {
                SelectSlot(2);
            }
        }

        public void InitializeMatchEconomy(bool giveC4)
        {
            ResetMatchStats();
            ResetEconomyForHalf(giveC4);
        }

        public void InitializeTutorialLoadout()
        {
            ResetMatchStats();
            EnsureGrenadeSlots();
            _roundPurchases.Clear();
            _boughtHEThisRound = false;
            _boughtFlashThisRound = false;
            _boughtSmokeThisRound = false;
            StopReload();
            _grenadePinPulled = false;
            Money = maxMoney;
            health = 100f;
            armor = 100f;
            hasHelmet = true;
            hasDefuseKit = false;

            var m4 = FindPrimaryWeaponByKeyword("M4");
            for (int i = 0; i < weapons.Count; i++)
            {
                var w = weapons[i];
                if (w.slotNumber == 1)
                {
                    bool isM4 = (w == m4);
                    w.isPossessed = isM4;
                    w.currentClipAmmo = isM4 ? w.maxClipAmmo : 0;
                    w.reserveAmmo = isM4 ? (w.defaultReserveAmmo > 0 ? w.defaultReserveAmmo : 90) : 0;
                }
                else if (w.slotNumber == 2)
                {
                    w.isPossessed = true;
                    w.currentClipAmmo = w.maxClipAmmo;
                    w.reserveAmmo = 48;
                }
                else if (w.slotNumber == 3)
                {
                    w.isPossessed = true;
                }
                else if (w.slotNumber == 4)
                {
                    w.isPossessed = false;
                }
                else if (w.slotNumber == 5 || w.slotNumber == 6 || w.slotNumber == 7)
                {
                    w.isPossessed = true;
                    w.currentClipAmmo = 1;
                    w.reserveAmmo = 0;
                }
            }
            SelectSlot(1);
        }

        public void RefillTutorialResources(bool refillGrenades)
        {
            Money = Mathf.Max(Money, maxMoney);
            health = 100f;
            armor = 100f;
            for (int i = 0; i < weapons.Count; i++)
            {
                var w = weapons[i];
                if ((w.slotNumber == 1 || w.slotNumber == 2) && w.isPossessed && w.reserveAmmo <= 0 && w.currentClipAmmo <= 0)
                {
                    w.currentClipAmmo = w.maxClipAmmo;
                    w.reserveAmmo = w.defaultReserveAmmo > 0 ? w.defaultReserveAmmo : (w.slotNumber == 1 ? 90 : 48);
                }
                else if (refillGrenades && (w.slotNumber == 5 || w.slotNumber == 6 || w.slotNumber == 7))
                {
                    w.isPossessed = true;
                    if (w.currentClipAmmo < 1) w.currentClipAmmo = 1;
                }
            }
        }

        public void ResetEconomyForHalf(bool giveC4)
        {
            EnsureGrenadeSlots();
            _roundPurchases.Clear();
            _boughtHEThisRound = false;
            _boughtFlashThisRound = false;
            _boughtSmokeThisRound = false;
            StopReload();
            _grenadePinPulled = false;
            Money = startingMoney;
            armor = 0f;
            hasHelmet = false;
            hasDefuseKit = false;
            for (int i = 0; i < weapons.Count; i++)
            {
                var w = weapons[i];
                if (w.slotNumber == 1)
                {
                    w.isPossessed = false;
                    w.currentClipAmmo = 0;
                    w.reserveAmmo = 0;
                }
                else if (w.slotNumber == 2)
                {
                    w.isPossessed = true;
                    w.currentClipAmmo = w.maxClipAmmo;
                    w.reserveAmmo = 48;
                }
                else if (w.slotNumber == 3)
                {
                    w.isPossessed = true;
                }
                else if (w.slotNumber == 4)
                {
                    w.isPossessed = giveC4;
                }
                else if (w.slotNumber == 5 || w.slotNumber == 6 || w.slotNumber == 7)
                {
                    w.isPossessed = false;
                    w.currentClipAmmo = 0;
                    w.reserveAmmo = 0;
                }
            }
            SelectFirstAvailableWeapon();
        }

        public void PrepareLoadoutForRound(bool survivedPreviousRound, bool giveC4)
        {
            EnsureGrenadeSlots();
            _roundPurchases.Clear();
            _boughtHEThisRound = false;
            _boughtFlashThisRound = false;
            _boughtSmokeThisRound = false;
            StopReload();
            if (!survivedPreviousRound)
            {
                armor = 0f;
                hasHelmet = false;
                hasDefuseKit = false;
                for (int i = 0; i < weapons.Count; i++)
                {
                    var w = weapons[i];
                    if (w.slotNumber == 1)
                    {
                        w.isPossessed = false;
                        w.currentClipAmmo = 0;
                        w.reserveAmmo = 0;
                    }
                    else if (w.slotNumber == 2)
                    {
                        w.isPossessed = true;
                        w.currentClipAmmo = w.maxClipAmmo;
                        w.reserveAmmo = 48;
                    }
                    else if (w.slotNumber == 3)
                    {
                        w.isPossessed = true;
                    }
                    else if (w.slotNumber == 5 || w.slotNumber == 6 || w.slotNumber == 7)
                    {
                        w.isPossessed = false;
                        w.currentClipAmmo = 0;
                        w.reserveAmmo = 0;
                        if (w.weaponObject != null) w.weaponObject.SetActive(false);
                    }
                }
            }
            else
            {
                for (int i = 0; i < weapons.Count; i++)
                {
                    var w = weapons[i];
                    if ((w.slotNumber == 1 || w.slotNumber == 2) && w.isPossessed)
                    {
                        w.currentClipAmmo = w.maxClipAmmo;
                        w.reserveAmmo = w.defaultReserveAmmo > 0 ? w.defaultReserveAmmo : (w.slotNumber == 1 ? 90 : 48);
                    }
                }
            }
            for (int i = 0; i < weapons.Count; i++)
            {
                if (weapons[i].slotNumber == 4) weapons[i].isPossessed = giveC4;
            }
            SelectFirstAvailableWeapon();
        }

        public void AddMoney(int amount)
        {
            Money = Mathf.Clamp(Money + amount, 0, maxMoney);
        }

        public bool TryBuyM4A1() => TryBuyPrimaryWeapon(1, "M4", PriceM4A1);
        public bool TryBuyAKM() => TryBuyPrimaryWeapon(7, "AK-47", PriceAKM);
        public bool TryBuyRemington870() => TryBuyPrimaryWeapon(9, "Remington 870", PriceRemington870);
        public bool TryBuyL96A1() => TryBuyPrimaryWeapon(10, "L96A1", PriceL96A1);

        private Weapon FindPrimaryWeaponByKeyword(string keyword)
        {
            for (int i = 0; i < weapons.Count; i++)
            {
                if (weapons[i].slotNumber == 1 && !string.IsNullOrEmpty(weapons[i].weaponName) &&
                    weapons[i].weaponName.IndexOf(keyword, System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return weapons[i];
                }
            }
            return keyword == "M4" ? weapons.Find(x => x.slotNumber == 1) : null;
        }

        private bool TryBuyPrimaryWeapon(int itemId, string weaponKeyword, int price)
        {
            EnsureGrenadeSlots();
            if (IsDead || Money < price) return false;
            var w = FindPrimaryWeaponByKeyword(weaponKeyword);
            if (w == null) return false;

            var prevPrimary = weapons.Find(x => x.slotNumber == 1 && x.isPossessed);
            bool hadBefore = prevPrimary != null;
            int prevClip = prevPrimary != null ? prevPrimary.currentClipAmmo : 0;
            int prevReserve = prevPrimary != null ? prevPrimary.reserveAmmo : 0;
            string prevName = prevPrimary != null ? prevPrimary.weaponName : string.Empty;
            int prevSlot = CurrentWeapon != null ? CurrentWeapon.slotNumber : 2;
            DroppedWeaponPickup drop = null;
            if (prevPrimary != null)
            {
                if (MatchRoundManager.Instance != null)
                {
                    drop = MatchRoundManager.Instance.SpawnDroppedWeapon(
                        prevPrimary.slotNumber, prevPrimary.weaponName, prevPrimary.currentClipAmmo, prevPrimary.reserveAmmo,
                        transform.position + Vector3.up * 0.9f, transform.forward);
                }
                prevPrimary.isPossessed = false;
                if (prevPrimary.weaponObject != null) prevPrimary.weaponObject.SetActive(false);
            }
            Money -= price;
            w.isPossessed = true;
            w.currentClipAmmo = w.maxClipAmmo;
            w.reserveAmmo = w.defaultReserveAmmo > 0 ? w.defaultReserveAmmo : 90;
            _roundPurchases.Add(new ShopPurchaseRecord
            {
                ItemId = itemId,
                Price = price,
                HadBefore = hadBefore,
                PrevClip = prevClip,
                PrevReserve = prevReserve,
                PrevSelectedSlot = prevSlot,
                SpawnedDrop = drop,
                PurchasedAt = Time.time,
                PurchasedWeaponName = w.weaponName,
                PrevWeaponName = prevName
            });
            SelectSlot(1);
            return true;
        }

        public bool TryBuyPistol()
        {
            if (IsDead || Money < PricePistol) return false;
            var w = weapons.Find(x => x.slotNumber == 2);
            if (w == null) return false;
            bool hadBefore = w.isPossessed;
            int prevClip = w.currentClipAmmo;
            int prevReserve = w.reserveAmmo;
            int prevSlot = CurrentWeapon != null ? CurrentWeapon.slotNumber : 3;
            DroppedWeaponPickup drop = null;
            if (hadBefore && MatchRoundManager.Instance != null)
            {
                drop = MatchRoundManager.Instance.SpawnDroppedWeapon(
                    w.slotNumber, w.weaponName, w.currentClipAmmo, w.reserveAmmo,
                    transform.position + Vector3.up * 0.9f, transform.forward);
            }
            Money -= PricePistol;
            w.isPossessed = true;
            w.currentClipAmmo = w.maxClipAmmo;
            w.reserveAmmo = 48;
            _roundPurchases.Add(new ShopPurchaseRecord
            {
                ItemId = 2,
                Price = PricePistol,
                HadBefore = hadBefore,
                PrevClip = prevClip,
                PrevReserve = prevReserve,
                PrevSelectedSlot = prevSlot,
                SpawnedDrop = drop,
                PurchasedAt = Time.time
            });
            SelectSlot(2);
            return true;
        }

        public bool TryBuyArmor()
        {
            if (IsDead || Money < PriceArmor || armor >= 99.5f) return false;
            float prevArmor = armor;
            bool prevHelmet = hasHelmet;
            Money -= PriceArmor;
            armor = 100f;
            _roundPurchases.Add(new ShopPurchaseRecord
            {
                ItemId = 3,
                Price = PriceArmor,
                PrevArmor = prevArmor,
                PrevHelmet = prevHelmet,
                PurchasedAt = Time.time
            });
            return true;
        }

        public int GetArmorHelmetBuyCost()
        {
            return (armor >= 99.5f && !hasHelmet) ? PriceHelmetUpgrade : PriceArmorHelmet;
        }

        public bool TryBuyArmorHelmet()
        {
            if (IsDead || (armor >= 99.5f && hasHelmet)) return false;
            int cost = GetArmorHelmetBuyCost();
            if (Money < cost) return false;
            float prevArmor = armor;
            bool prevHelmet = hasHelmet;
            Money -= cost;
            armor = 100f;
            hasHelmet = true;
            _roundPurchases.Add(new ShopPurchaseRecord
            {
                ItemId = 12,
                Price = cost,
                PrevArmor = prevArmor,
                PrevHelmet = prevHelmet,
                PurchasedAt = Time.time
            });
            return true;
        }

        public bool TryBuyDefuseKit()
        {
            if (IsDead || playerTeam != PlayerTeam.CounterTerrorist || hasDefuseKit || Money < PriceDefuseKit) return false;
            Money -= PriceDefuseKit;
            hasDefuseKit = true;
            _roundPurchases.Add(new ShopPurchaseRecord
            {
                ItemId = 13,
                Price = PriceDefuseKit,
                PrevDefuseKit = false,
                PurchasedAt = Time.time
            });
            return true;
        }

        public bool TryBuyHE()
        {
            EnsureGrenadeSlots();
            bool tutorial = MatchRoundManager.Instance != null && MatchRoundManager.Instance.IsTutorialMode;
            if (IsDead || Money < PriceHE || (!tutorial && _boughtHEThisRound)) return false;
            var w = weapons.Find(x => x.slotNumber == 5);
            if (w == null || (w.isPossessed && w.currentClipAmmo > 0)) return false;
            int prevSlot = CurrentWeapon != null ? CurrentWeapon.slotNumber : 2;
            Money -= PriceHE;
            _boughtHEThisRound = true;
            w.isPossessed = true;
            w.currentClipAmmo = 1;
            w.reserveAmmo = 0;
            _roundPurchases.Add(new ShopPurchaseRecord
            {
                ItemId = 4,
                Price = PriceHE,
                PrevSelectedSlot = prevSlot,
                PurchasedAt = Time.time
            });
            SelectSlot(5);
            return true;
        }

        public bool TryBuyFlash()
        {
            EnsureGrenadeSlots();
            bool tutorial = MatchRoundManager.Instance != null && MatchRoundManager.Instance.IsTutorialMode;
            if (IsDead || Money < PriceFlash || (!tutorial && _boughtFlashThisRound)) return false;
            var w = weapons.Find(x => x.slotNumber == 6);
            if (w == null || (w.isPossessed && w.currentClipAmmo > 0)) return false;
            int prevSlot = CurrentWeapon != null ? CurrentWeapon.slotNumber : 2;
            Money -= PriceFlash;
            _boughtFlashThisRound = true;
            w.isPossessed = true;
            w.currentClipAmmo = 1;
            w.reserveAmmo = 0;
            _roundPurchases.Add(new ShopPurchaseRecord
            {
                ItemId = 5,
                Price = PriceFlash,
                PrevSelectedSlot = prevSlot,
                PurchasedAt = Time.time
            });
            SelectSlot(6);
            return true;
        }

        public bool TryBuySmoke()
        {
            EnsureGrenadeSlots();
            bool tutorial = MatchRoundManager.Instance != null && MatchRoundManager.Instance.IsTutorialMode;
            if (IsDead || Money < PriceSmoke || (!tutorial && _boughtSmokeThisRound)) return false;
            var w = weapons.Find(x => x.slotNumber == 7);
            if (w == null || (w.isPossessed && w.currentClipAmmo > 0)) return false;
            int prevSlot = CurrentWeapon != null ? CurrentWeapon.slotNumber : 2;
            Money -= PriceSmoke;
            _boughtSmokeThisRound = true;
            w.isPossessed = true;
            w.currentClipAmmo = 1;
            w.reserveAmmo = 0;
            _roundPurchases.Add(new ShopPurchaseRecord
            {
                ItemId = 6,
                Price = PriceSmoke,
                PrevSelectedSlot = prevSlot,
                PurchasedAt = Time.time
            });
            SelectSlot(7);
            return true;
        }

        public bool HasRefundablePurchase(int itemId) => CanRefundItem(itemId, out _);

        public int GetLatestRefundableItemId()
        {
            for (int i = _roundPurchases.Count - 1; i >= 0; i--)
            {
                if (CanRefundItem(_roundPurchases[i].ItemId, out _))
                {
                    return _roundPurchases[i].ItemId;
                }
            }
            return -1;
        }

        public int GetLatestRefundablePrice()
        {
            for (int i = _roundPurchases.Count - 1; i >= 0; i--)
            {
                if (CanRefundItem(_roundPurchases[i].ItemId, out _))
                {
                    return _roundPurchases[i].Price;
                }
            }
            return 0;
        }

        public bool CanRefundItem(int itemId, out string blockReason)
        {
            blockReason = string.Empty;
            if (IsDead)
            {
                blockReason = "No disponible";
                return false;
            }
            var mm = MatchRoundManager.Instance;
            if (mm != null && mm.BuyWindowRemaining <= 0f)
            {
                blockReason = "El tiempo de compra ya terminó";
                return false;
            }

            int recIdx = FindLatestPurchaseIndex(itemId);
            if (recIdx < 0)
            {
                blockReason = "No comprado en esta ronda";
                return false;
            }

            var rec = _roundPurchases[recIdx];
            if (itemId == 1 || itemId == 2 || (itemId >= 7 && itemId <= 11))
            {
                int slot = itemId == 2 ? 2 : 1;
                var w = !string.IsNullOrEmpty(rec.PurchasedWeaponName)
                    ? weapons.Find(x => x.slotNumber == slot && x.weaponName == rec.PurchasedWeaponName)
                    : weapons.Find(x => x.slotNumber == slot && x.isPossessed);
                if (w == null || !w.isPossessed)
                {
                    blockReason = "Ya soltaste este arma";
                    return false;
                }
                int expectedRes = w.defaultReserveAmmo > 0 ? w.defaultReserveAmmo : (slot == 1 ? 90 : 48);
                if (w.currentClipAmmo < w.maxClipAmmo || w.reserveAmmo < expectedRes)
                {
                    blockReason = "No reembolsable tras gastar munición";
                    return false;
                }
                if (rec.HadBefore && rec.SpawnedDrop == null)
                {
                    blockReason = "El arma anterior ya fue recogida";
                    return false;
                }
            }
            else if (itemId == 3)
            {
                if (armor < 99.5f || LastDamageTime >= rec.PurchasedAt)
                {
                    blockReason = "Chaleco dañado no reembolsable";
                    return false;
                }
            }
            else if (itemId == 12)
            {
                if (armor < 99.5f || !hasHelmet || LastDamageTime >= rec.PurchasedAt)
                {
                    blockReason = "Chaleco y casco dañados no reembolsables";
                    return false;
                }
            }
            else if (itemId == 13)
            {
                if (!hasDefuseKit)
                {
                    blockReason = "No tienes kit";
                    return false;
                }
            }
            else if (itemId == 4 && !HasHEGrenade)
            {
                blockReason = "Ya lanzaste esta granada";
                return false;
            }
            else if (itemId == 5 && !HasFlashGrenade)
            {
                blockReason = "Ya lanzaste esta granada";
                return false;
            }
            else if (itemId == 6 && !HasSmokeGrenade)
            {
                blockReason = "Ya lanzaste esta granada";
                return false;
            }

            return true;
        }

        public bool TryRefundLastPurchase(out string message)
        {
            int latest = GetLatestRefundableItemId();
            if (latest < 0)
            {
                message = "No hay compras recientes para devolver";
                return false;
            }
            return TryRefundItem(latest, out message);
        }

        public bool TryRefundItem(int itemId, out string message)
        {
            if (!CanRefundItem(itemId, out string reason))
            {
                message = reason;
                return false;
            }

            int idx = FindLatestPurchaseIndex(itemId);
            if (idx < 0)
            {
                message = "No comprado en esta ronda";
                return false;
            }

            var rec = _roundPurchases[idx];
            _roundPurchases.RemoveAt(idx);
            _grenadePinPulled = false;

            if (itemId == 1 || itemId == 2 || (itemId >= 7 && itemId <= 11))
            {
                int slot = itemId == 2 ? 2 : 1;
                var w = !string.IsNullOrEmpty(rec.PurchasedWeaponName)
                    ? weapons.Find(x => x.slotNumber == slot && x.weaponName == rec.PurchasedWeaponName)
                    : weapons.Find(x => x.slotNumber == slot && x.isPossessed);
                if (w != null)
                {
                    w.isPossessed = false;
                    w.currentClipAmmo = 0;
                    w.reserveAmmo = 0;
                    if (w.weaponObject != null) w.weaponObject.SetActive(false);

                    if (rec.HadBefore)
                    {
                        if (rec.SpawnedDrop != null) Destroy(rec.SpawnedDrop.gameObject);
                        var prevW = !string.IsNullOrEmpty(rec.PrevWeaponName)
                            ? weapons.Find(x => x.slotNumber == slot && x.weaponName == rec.PrevWeaponName)
                            : w;
                        if (prevW != null)
                        {
                            prevW.isPossessed = true;
                            prevW.currentClipAmmo = rec.PrevClip;
                            prevW.reserveAmmo = rec.PrevReserve;
                        }
                    }

                    if (CurrentWeapon == w)
                    {
                        var prevSel = weapons.Find(x => x.slotNumber == rec.PrevSelectedSlot && x.isPossessed);
                        if (prevSel != null) SelectSlot(prevSel.slotNumber);
                        else SelectFirstAvailableWeapon();
                    }
                }
            }
            else if (itemId == 3)
            {
                armor = rec.PrevArmor;
                hasHelmet = rec.PrevHelmet;
            }
            else if (itemId == 12)
            {
                armor = rec.PrevArmor;
                hasHelmet = rec.PrevHelmet;
            }
            else if (itemId == 13)
            {
                hasDefuseKit = rec.PrevDefuseKit;
            }
            else if (itemId == 4 || itemId == 5 || itemId == 6)
            {
                if (itemId == 4) _boughtHEThisRound = false;
                else if (itemId == 5) _boughtFlashThisRound = false;
                else _boughtSmokeThisRound = false;

                int slot = itemId == 4 ? 5 : (itemId == 5 ? 6 : 7);
                var w = weapons.Find(x => x.slotNumber == slot);
                if (w != null)
                {
                    w.currentClipAmmo = Mathf.Max(0, w.currentClipAmmo - 1);
                    if (w.currentClipAmmo <= 0)
                    {
                        w.isPossessed = false;
                        w.reserveAmmo = 0;
                        if (w.weaponObject != null) w.weaponObject.SetActive(false);
                        if (CurrentWeapon == w)
                        {
                            var prevW = weapons.Find(x => x.slotNumber == rec.PrevSelectedSlot && x.isPossessed);
                            if (prevW != null) SelectSlot(prevW.slotNumber);
                            else SelectFirstAvailableWeapon();
                        }
                    }
                }
            }

            AddMoney(rec.Price);
            message = $"Compra devuelta: +${rec.Price}";
            return true;
        }

        private void RemoveLatestPurchaseRecord(int itemId)
        {
            int idx = FindLatestPurchaseIndex(itemId);
            if (idx >= 0) _roundPurchases.RemoveAt(idx);
        }

        private int FindLatestPurchaseIndex(int itemId)
        {
            for (int i = _roundPurchases.Count - 1; i >= 0; i--)
            {
                if (_roundPurchases[i].ItemId == itemId) return i;
            }
            return -1;
        }

        public void EnsureGrenadeSlots()
        {
            if (_grenadeSlotsInitialized) return;
            _grenadeSlotsInitialized = true;

            Transform vmParent = playerCamera != null ? playerCamera.transform : transform;
            for (int i = 0; i < weapons.Count; i++)
            {
                if (weapons[i].weaponObject != null && weapons[i].weaponObject.transform.parent != null)
                {
                    vmParent = weapons[i].weaponObject.transform.parent;
                    break;
                }
            }

            if (weapons.Find(x => x.slotNumber == 5) == null)
            {
                weapons.Add(new Weapon
                {
                    weaponName = "Granada HE",
                    slotNumber = 5,
                    weaponObject = CreateGrenadeViewmodel("Granada_HE_VM", GrenadeType.HE, vmParent),
                    fireRate = 0.6f,
                    maxClipAmmo = 1,
                    currentClipAmmo = 0,
                    reserveAmmo = 0,
                    isAutomatic = false,
                    damage = 98f,
                    isPossessed = false,
                    recoilKick = 0f,
                    reloadDuration = 0.5f
                });
            }

            if (weapons.Find(x => x.slotNumber == 6) == null)
            {
                weapons.Add(new Weapon
                {
                    weaponName = "Granada Flash",
                    slotNumber = 6,
                    weaponObject = CreateGrenadeViewmodel("Granada_Flash_VM", GrenadeType.Flash, vmParent),
                    fireRate = 0.6f,
                    maxClipAmmo = 1,
                    currentClipAmmo = 0,
                    reserveAmmo = 0,
                    isAutomatic = false,
                    damage = 0f,
                    isPossessed = false,
                    recoilKick = 0f,
                    reloadDuration = 0.5f
                });
            }

            if (weapons.Find(x => x.slotNumber == 7) == null)
            {
                weapons.Add(new Weapon
                {
                    weaponName = "Granada Humo",
                    slotNumber = 7,
                    weaponObject = CreateGrenadeViewmodel("Granada_Smoke_VM", GrenadeType.Smoke, vmParent),
                    fireRate = 0.6f,
                    maxClipAmmo = 1,
                    currentClipAmmo = 0,
                    reserveAmmo = 0,
                    isAutomatic = false,
                    damage = 0f,
                    isPossessed = false,
                    recoilKick = 0f,
                    reloadDuration = 0.5f
                });
            }

            EnsureShopPrimaryWeapons(vmParent);
        }

        private void EnsureShopPrimaryWeapons(Transform vmParent)
        {
            var m4 = weapons.Find(x => x.slotNumber == 1);
            Vector3 refLocalPos = m4 != null && m4.weaponObject != null ? m4.weaponObject.transform.localPosition : new Vector3(0f, -0.02f, 0f);
            Quaternion refLocalRot = m4 != null && m4.weaponObject != null ? m4.weaponObject.transform.localRotation : Quaternion.identity;

            RegisterShopPrimary(vmParent, refLocalPos, refLocalRot,
                "AK-47", "Weapons/AKM/source/AKM_Animated", "Weapons/AKM/AKM_Controller", "Weapons/AKM/textures",
                0.108f, 30, 90, true, 34f, 0.85f, 2.7f, 0.010f, 0.003f, 0.042f, 0.068f, 0.006f, 1, 0f, false, 130f);

            RegisterShopPrimary(vmParent, refLocalPos, refLocalRot,
                "Remington 870", "Weapons/Remington870/source/Remington 870 - Animated", "Weapons/Remington870/Remington870_Controller", "Weapons/Remington870/textures",
                0.82f, 8, 32, false, 18f, 1.45f, 1.55f, 0.048f, 0.035f, 0.068f, 0.085f, 0.012f, 8, 0f, false, 95f);

            RegisterShopPrimary(vmParent, refLocalPos, refLocalRot,
                "L96A1", "Weapons/L96A1/source/l96a1_Animated", "Weapons/L96A1/L96A1_Controller", "Weapons/L96A1/textures",
                1.25f, 5, 25, false, 115f, 1.65f, 3.1f, 0.001f, 0.0004f, 0.045f, 0.065f, 0.010f, 1, 22f, true, 85f);
        }

        private void RegisterShopPrimary(
            Transform vmParent, Vector3 refPos, Quaternion refRot,
            string weaponName, string modelResPath, string controllerResPath, string texturesResPath,
            float fireRate, int clip, int reserve, bool isAuto, float dmg, float recoil, float reloadDur,
            float baseSp, float crouchSp, float moveSp, float maxSp, float sprayInc,
            int pellets, float customFov, bool sniperScope, float audioToneHz)
        {
            if (weapons.Exists(x => x.slotNumber == 1 && x.weaponName == weaponName)) return;
            GameObject prefab = Resources.Load<GameObject>(modelResPath);
            if (prefab == null) return;

            GameObject go = Instantiate(prefab, vmParent, false);
            go.name = weaponName.Replace(" ", "_") + "_FPS";
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            Animator anim = go.GetComponentInChildren<Animator>(true);
            if (anim == null) anim = go.AddComponent<Animator>();
            var ctrl = Resources.Load<RuntimeAnimatorController>(controllerResPath);
            if (ctrl != null) anim.runtimeAnimatorController = ctrl;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.Rebind();
            anim.Update(0f);

            ApplyWeaponTexturesFromResources(go, texturesResPath);

            // Asegurar visibilidad de las mallas del arma (excluyendo brazos del viewmodel)
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr != null)
                {
                    smr.updateWhenOffscreen = true;
                    smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }
            }

            // Orientar hacia adelante usando el eje largo real del cañón (para rifles/escopeta/sniper)
            // o el promedio brazo->muñeca (para Dual MAC-10)
            Transform rArm = FindChildRecursive(go.transform, "R_arm") ?? FindChildRecursive(go.transform, "RightArm") ?? FindChildRecursive(go.transform, "arm_r");
            Transform rHand = FindChildRecursive(go.transform, "R_wrist") ?? FindChildRecursive(go.transform, "RightHand") ?? FindChildRecursive(go.transform, "hand_r");
            Transform lArm = FindChildRecursive(go.transform, "L_arm") ?? FindChildRecursive(go.transform, "LeftArm") ?? FindChildRecursive(go.transform, "arm_l");
            Transform lHand = FindChildRecursive(go.transform, "L_wrist") ?? FindChildRecursive(go.transform, "LeftHand") ?? FindChildRecursive(go.transform, "hand_l");

            bool isAkm = weaponName == "AK-47" || weaponName == "AKM";
            Transform akmBase = isAkm ? FindChildRecursive(go.transform, "akm_base") : null;
            Transform akmTrigger = isAkm ? FindChildRecursive(go.transform, "akm_trigger") : null;

            bool isDual = weaponName.Contains("MAC-10");
            if (isAkm && akmBase != null)
            {
                // En akm_base: forward = cañón, up = eje superior (opuesto al cargador)
                Quaternion rawGunBasis = Quaternion.LookRotation(akmBase.forward.normalized, akmBase.up.normalized);
                Quaternion desiredGunBasis = vmParent.rotation * Quaternion.Euler(1.5f, -3.5f, 0f);
                go.transform.rotation = desiredGunBasis * Quaternion.Inverse(rawGunBasis) * go.transform.rotation;
            }
            else if (isDual)
            {
                // En Dual MAC-10, rHand - lHand es el eje lateral derecha->izquierda; su perpendicular horizontal apunta recto hacia adelante
                Vector3 fwdRef = Vector3.forward;
                if (lHand != null && rHand != null)
                {
                    Vector3 across = rHand.position - lHand.position;
                    across.y = 0f;
                    if (across.sqrMagnitude > 1e-4f)
                    {
                        fwdRef = Vector3.Cross(across.normalized, Vector3.up);
                    }
                }
                else
                {
                    Transform supT = FindChildRecursive(go.transform, "r_suppressor") ?? FindChildRecursive(go.transform, "suppressor");
                    Transform baseT = FindChildRecursive(go.transform, "r_stock") ?? FindChildRecursive(go.transform, "r_base");
                    if (supT != null && baseT != null) fwdRef = supT.position - baseT.position;
                }
                fwdRef.y = 0f;
                if (fwdRef.sqrMagnitude > 1e-4f)
                {
                    float yaw = Vector3.SignedAngle(fwdRef.normalized, vmParent.forward, Vector3.up);
                    float snappedYaw = Mathf.Round(yaw / 90f) * 90f;
                    go.transform.localRotation = Quaternion.Euler(0f, snappedYaw, 0f);
                }
            }
            else if (TryGetWeaponGunBounds(go, out Bounds rawBounds))
            {
                Vector3 sizeLocal = vmParent.InverseTransformVector(rawBounds.size);
                Vector3 barrelAxis = Mathf.Abs(sizeLocal.x) >= Mathf.Abs(sizeLocal.z) ? vmParent.right : vmParent.forward;
                if (lHand != null && rHand != null)
                {
                    Vector3 handSpan = lHand.position - rHand.position;
                    handSpan.y = 0f;
                    if (handSpan.sqrMagnitude > 1e-4f && Vector3.Dot(handSpan, barrelAxis) < 0f)
                    {
                        barrelAxis = -barrelAxis;
                    }
                }
                else if (rArm != null && rHand != null)
                {
                    Vector3 armSpan = rHand.position - rArm.position;
                    armSpan.y = 0f;
                    if (armSpan.sqrMagnitude > 1e-4f && Vector3.Dot(armSpan, barrelAxis) < 0f)
                    {
                        barrelAxis = -barrelAxis;
                    }
                }
                float yaw = Vector3.SignedAngle(barrelAxis, vmParent.forward, Vector3.up);
                float snappedYaw = Mathf.Round(yaw / 90f) * 90f;
                go.transform.localRotation = Quaternion.Euler(0f, snappedYaw, 0f);
            }
            else if (rArm != null && rHand != null)
            {
                Vector3 fwdRef = (lArm != null && lHand != null)
                    ? ((lHand.position + rHand.position) * 0.5f - (lArm.position + rArm.position) * 0.5f)
                    : (rHand.position - rArm.position);
                fwdRef.y = 0f;
                if (fwdRef.sqrMagnitude > 1e-4f)
                {
                    float yaw = Vector3.SignedAngle(fwdRef.normalized, vmParent.forward, Vector3.up);
                    float snappedYaw = Mathf.Round(yaw / 90f) * 90f;
                    go.transform.localRotation = Quaternion.Euler(0f, snappedYaw, 0f);
                }
            }

            // Auto-escalar y centrar el modelo del arma exactamente frente a la cámara dentro de WeaponHolder
            if (TryGetWeaponGunBounds(go, out Bounds gunBounds))
            {
                float maxDim = Mathf.Max(gunBounds.size.x, Mathf.Max(gunBounds.size.y, gunBounds.size.z));
                float desiredMax = isDual ? 0.55f : (isAkm ? 0.78f : 0.85f);
                if (maxDim > 1e-4f && (isAkm || maxDim > 1.6f || maxDim < 0.25f))
                {
                    go.transform.localScale *= (desiredMax / maxDim);
                }

                if (isAkm && akmTrigger != null)
                {
                    // Colocar el centro real del gatillo/empuñadura del AKM en la posicion FPS estandar
                    var trigR = akmTrigger.GetComponent<Renderer>();
                    Vector3 trigWorld = trigR != null ? trigR.bounds.center : akmTrigger.position;
                    Vector3 trigLocal = vmParent.InverseTransformPoint(trigWorld);
                    Vector3 desiredTrigLocal = new Vector3(0.115f, -0.115f, 0.225f);
                    go.transform.localPosition += (desiredTrigLocal - trigLocal);
                }
                else if (TryGetWeaponGunBounds(go, out Bounds scaledBounds))
                {
                    Vector3 localCenter = vmParent.InverseTransformPoint(scaledBounds.center);
                    Vector3 desiredLocalCenter = isDual
                        ? new Vector3(0.0f, -0.11f, 0.34f)
                        : new Vector3(0.11f, -0.10f, 0.35f);
                    go.transform.localPosition += (desiredLocalCenter - localCenter);
                }
            }
            else
            {
                go.transform.localPosition = refPos;
                go.transform.localRotation = refRot;
            }

            Transform muzzle = EnsureWeaponMuzzlePoint(go, vmParent);

            go.SetActive(false);

            weapons.Add(new Weapon
            {
                weaponName = weaponName,
                slotNumber = 1,
                weaponObject = go,
                weaponAnimator = anim,
                muzzleTransform = muzzle,
                customShootSound = TacticalWeaponAudio.GetShootClip(weaponName, 1) ?? CreateProceduralGunshotClip(weaponName, audioToneHz, pellets > 1),
                fireRate = fireRate,
                maxClipAmmo = clip,
                currentClipAmmo = 0,
                reserveAmmo = 0,
                defaultReserveAmmo = reserve,
                isAutomatic = isAuto,
                damage = dmg,
                isPossessed = false,
                recoilKick = recoil,
                reloadDuration = reloadDur,
                baseSpread = baseSp,
                crouchSpread = crouchSp,
                moveSpread = moveSp,
                maxSpraySpread = maxSp,
                sprayIncreasePerShot = sprayInc,
                pelletsPerShot = pellets,
                customAimFOV = customFov,
                isSniperScope = sniperScope,
                skipDrawOnEquip = true
            });
        }

        private static bool TryGetWeaponGunBounds(GameObject weaponGo, out Bounds combined)
        {
            combined = default;
            bool has = false;
            foreach (var r in weaponGo.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                string rn = r.name.ToLowerInvariant();
                bool looksLikeGun = rn.Contains("akm") || rn.Contains("m16") || rn.Contains("remington") || rn.Contains("shotgun") ||
                    rn.Contains("l96") || rn.Contains("scope") || rn.Contains("mac") || rn.Contains("suppressor") ||
                    rn.Contains("mag") || rn.Contains("bullet") || rn.Contains("gun") || rn.Contains("rifle") ||
                    rn.Contains("body") || rn.Contains("furniture") || rn.Contains("receiver") || rn.Contains("barrel");
                if (!looksLikeGun && (rn.Contains("arm") || rn.Contains("hand") || rn.Contains("sleeve") || rn.Contains("glove")))
                {
                    continue;
                }
                if (!has)
                {
                    combined = r.bounds;
                    has = true;
                }
                else
                {
                    combined.Encapsulate(r.bounds);
                }
            }
            return has;
        }

        private static Transform FindChildRecursive(Transform root, string exactOrPartial)
        {
            if (root == null) return null;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.IndexOf(exactOrPartial, System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return t;
                }
            }
            return null;
        }

        private static Transform EnsureWeaponMuzzlePoint(GameObject weaponGo, Transform vmParent)
        {
            Transform existing = FindChildRecursive(weaponGo.transform, "Muzzle");
            if (existing != null) return existing;

            Vector3 tipWorld = weaponGo.transform.position + vmParent.forward * 0.52f + vmParent.up * 0.04f;
            var renderers = weaponGo.GetComponentsInChildren<Renderer>(true);
            float maxProj = float.MinValue;
            Vector3 avgCenter = weaponGo.transform.position;
            int cnt = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                string rn = r.name.ToLowerInvariant();
                if (rn.Contains("arm") || rn.Contains("hand") || rn.Contains("sleeve")) continue;
                avgCenter += r.bounds.center;
                cnt++;
                float proj = Vector3.Dot(r.bounds.max - weaponGo.transform.position, vmParent.forward);
                if (proj > maxProj)
                {
                    maxProj = proj;
                    tipWorld = r.bounds.center + vmParent.forward * (Vector3.Dot(r.bounds.extents, new Vector3(Mathf.Abs(vmParent.forward.x), Mathf.Abs(vmParent.forward.y), Mathf.Abs(vmParent.forward.z))));
                }
            }
            var m = new GameObject("MuzzlePoint");
            m.transform.SetParent(weaponGo.transform, false);
            m.transform.position = tipWorld;
            return m.transform;
        }

        private static void ApplyWeaponTexturesFromResources(GameObject weaponGo, string texturesResPath)
        {
            Texture2D[] textures = Resources.LoadAll<Texture2D>(texturesResPath);
            if (textures == null || textures.Length == 0) return;

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            foreach (var r in weaponGo.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                string rn = r.name.ToLowerInvariant();
                if (rn.Contains("arm") || rn.Contains("hand") || rn.Contains("sleeve")) continue;

                var mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    string matName = mats[m] != null ? mats[m].name.ToLowerInvariant() : rn;
                    if (matName.Contains("arm") || matName.Contains("hand") || matName.Contains("sleeve")) continue;

                    Texture2D albedo = FindMatchingTexture(textures, matName, rn, "albedo", "basecolor", "base_color", "color");
                    Texture2D normal = FindMatchingTexture(textures, matName, rn, "normal");
                    Texture2D metallic = FindMatchingTexture(textures, matName, rn, "metallic", "metalness");
                    if (albedo == null) continue;

                    var newMat = new Material(lit);
                    newMat.mainTexture = albedo;
                    if (newMat.HasProperty("_BaseMap")) newMat.SetTexture("_BaseMap", albedo);
                    if (normal != null && newMat.HasProperty("_BumpMap"))
                    {
                        newMat.SetTexture("_BumpMap", normal);
                        newMat.EnableKeyword("_NORMALMAP");
                    }
                    if (metallic != null && newMat.HasProperty("_MetallicGlossMap"))
                    {
                        newMat.SetTexture("_MetallicGlossMap", metallic);
                        newMat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    }
                    newMat.SetFloat("_Smoothness", 0.48f);
                    mats[m] = newMat;
                }
                r.sharedMaterials = mats;
            }
        }

        private static Texture2D FindMatchingTexture(Texture2D[] textures, string matName, string rendName, params string[] typeKeywords)
        {
            Texture2D fallback = null;
            for (int i = 0; i < textures.Length; i++)
            {
                var tex = textures[i];
                if (tex == null) continue;
                string tn = tex.name.ToLowerInvariant();
                if (tn.Contains("arm")) continue;

                bool typeMatch = false;
                for (int k = 0; k < typeKeywords.Length; k++)
                {
                    if (tn.Contains(typeKeywords[k])) { typeMatch = true; break; }
                }
                if (!typeMatch) continue;

                if (fallback == null) fallback = tex;
                if ((matName.Contains("scope") && tn.Contains("scope")) ||
                    (matName.Contains("mag") && tn.Contains("mag")) ||
                    (matName.Contains("furniture") && tn.Contains("furniture")) ||
                    (matName.Contains("suppressor") && tn.Contains("suppressor")) ||
                    (matName.Contains("bullet") && tn.Contains("bullet")) ||
                    (matName.Contains("body") && tn.Contains("body")) ||
                    (rendName.Contains("scope") && tn.Contains("scope")) ||
                    (rendName.Contains("mag") && tn.Contains("mag")) ||
                    (rendName.Contains("suppressor") && tn.Contains("suppressor")))
                {
                    return tex;
                }
            }
            return fallback;
        }

        private static AudioClip CreateProceduralGunshotClip(string name, float baseHz, bool isShotgun)
        {
            int sr = 44100;
            float dur = isShotgun ? 0.42f : 0.28f;
            int len = Mathf.RoundToInt(sr * dur);
            var clip = AudioClip.Create($"SFX_{name}", len, 1, sr, false);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * (isShotgun ? 9.5f : 15f));
                float punch = Mathf.Sin(2f * Mathf.PI * baseHz * t * Mathf.Exp(-t * 8f)) * 0.55f;
                float crack = Random.Range(-1f, 1f) * (isShotgun ? 0.75f : 0.6f);
                data[i] = Mathf.Clamp((punch + crack) * env, -1f, 1f);
            }
            clip.SetData(data, 0);
            return clip;
        }

        private GameObject CreateGrenadeViewmodel(string vmName, GrenadeType type, Transform parent)
        {
            bool isHE = type == GrenadeType.HE;
            var root = new GameObject(vmName);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0.115f, -0.068f, 0.42f);
            root.transform.localRotation = Quaternion.Euler(6f, -12f, 4f);

            var main = new GameObject("Grenade_Main");
            main.transform.SetParent(root.transform, false);

            var rightAnchor = new GameObject("Grenade_RightHand");
            rightAnchor.transform.SetParent(main.transform, false);
            rightAnchor.transform.localPosition = new Vector3(0.056f, -0.094f, -0.048f);

            if (ThrownGrenade.TryBuildGrenadeSkinVisual(
                type,
                main.transform,
                0.158f,
                new Vector3(-0.006f, 0.012f, 0.006f)))
            {
                root.SetActive(false);
                return root;
            }

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Color bodyColor = isHE ? new Color(0.22f, 0.31f, 0.16f) : new Color(0.24f, 0.28f, 0.34f);
            Color bandColor = isHE ? new Color(0.78f, 0.20f, 0.14f) : new Color(0.20f, 0.72f, 0.96f);
            Color metalColor = new Color(0.55f, 0.58f, 0.62f);

            Material bodyMat = new Material(lit) { color = bodyColor };
            bodyMat.SetFloat("_Smoothness", 0.35f);
            Material bandMat = new Material(lit) { color = bandColor };
            bandMat.SetFloat("_Smoothness", 0.45f);
            Material metalMat = new Material(lit) { color = metalColor };
            metalMat.SetFloat("_Metallic", 0.75f);
            metalMat.SetFloat("_Smoothness", 0.65f);

            GameObject body = GameObject.CreatePrimitive(isHE ? PrimitiveType.Sphere : PrimitiveType.Cylinder);
            body.name = "BodyMesh";
            var col = body.GetComponent<Collider>();
            if (col != null) Destroy(col);
            body.transform.SetParent(main.transform, false);
            body.transform.localScale = isHE ? new Vector3(0.098f, 0.118f, 0.098f) : new Vector3(0.076f, 0.072f, 0.076f);
            body.GetComponent<Renderer>().sharedMaterial = bodyMat;

            GameObject band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            band.name = "AccentBand";
            var bCol = band.GetComponent<Collider>();
            if (bCol != null) Destroy(bCol);
            band.transform.SetParent(main.transform, false);
            band.transform.localPosition = new Vector3(0f, isHE ? 0.005f : 0.018f, 0f);
            band.transform.localScale = isHE ? new Vector3(0.100f, 0.011f, 0.100f) : new Vector3(0.080f, 0.015f, 0.080f);
            band.GetComponent<Renderer>().sharedMaterial = bandMat;

            GameObject fuse = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            fuse.name = "FuseCap";
            var fCol = fuse.GetComponent<Collider>();
            if (fCol != null) Destroy(fCol);
            fuse.transform.SetParent(main.transform, false);
            fuse.transform.localPosition = new Vector3(0f, 0.072f, 0f);
            fuse.transform.localScale = new Vector3(0.032f, 0.020f, 0.032f);
            fuse.GetComponent<Renderer>().sharedMaterial = metalMat;

            GameObject spoon = GameObject.CreatePrimitive(PrimitiveType.Cube);
            spoon.name = "LeverSpoon";
            var sCol = spoon.GetComponent<Collider>();
            if (sCol != null) Destroy(sCol);
            spoon.transform.SetParent(main.transform, false);
            spoon.transform.localPosition = new Vector3(0.034f, 0.032f, -0.020f);
            spoon.transform.localRotation = Quaternion.Euler(0f, 0f, -14f);
            spoon.transform.localScale = new Vector3(0.014f, 0.078f, 0.022f);
            spoon.GetComponent<Renderer>().sharedMaterial = metalMat;

            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "PinRing";
            var rCol = ring.GetComponent<Collider>();
            if (rCol != null) Destroy(rCol);
            ring.transform.SetParent(main.transform, false);
            ring.transform.localPosition = new Vector3(-0.030f, 0.075f, 0.007f);
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ring.transform.localScale = new Vector3(0.032f, 0.004f, 0.032f);
            ring.GetComponent<Renderer>().sharedMaterial = metalMat;

            root.SetActive(false);
            return root;
        }

        private void HandleGrenadeThrow(Weapon grenade)
        {
            bool lmbHeld = KerekeInput.IsHeld(GameAction.Fire);
            bool rmbHeld = KerekeInput.IsHeld(GameAction.Aim);
            bool lmbPressed = KerekeInput.WasPressedThisFrame(GameAction.Fire);
            bool rmbPressed = KerekeInput.WasPressedThisFrame(GameAction.Aim);

            if (!_grenadePinPulled)
            {
                if ((lmbPressed || rmbPressed) && grenade.currentClipAmmo > 0 && Time.time >= _nextFireTime)
                {
                    _grenadePinPulled = true;
                    _grenadeThrowLong = lmbPressed || lmbHeld;
                    if (audioSource != null)
                    {
                        AudioClip pinClip = TacticalWeaponAudio.Load("pinpull");
                        if (pinClip != null)
                        {
                            audioSource.pitch = 1.0f;
                            audioSource.PlayOneShot(pinClip, 0.75f);
                        }
                    }
                }
            }

            if (_grenadePinPulled)
            {
                Transform mainT = grenade.weaponObject != null ? grenade.weaponObject.transform.Find("Grenade_Main") : null;
                if (mainT != null)
                {
                    mainT.localPosition = Vector3.Lerp(mainT.localPosition, new Vector3(-0.02f, 0.045f, -0.065f), Time.deltaTime * 16f);
                }

                bool stillHeld = _grenadeThrowLong ? lmbHeld : rmbHeld;
                if (!stillHeld)
                {
                    _grenadePinPulled = false;
                    if (mainT != null) mainT.localPosition = Vector3.zero;
                    ThrowEquippedGrenade(_grenadeThrowLong);
                }
            }
            else if (grenade.weaponObject != null)
            {
                Transform mainT = grenade.weaponObject.transform.Find("Grenade_Main");
                if (mainT != null && mainT.localPosition.sqrMagnitude > 1e-6f)
                {
                    mainT.localPosition = Vector3.Lerp(mainT.localPosition, Vector3.zero, Time.deltaTime * 16f);
                }
            }
        }

        public bool ThrowEquippedGrenade(bool longThrow = true)
        {
            var cur = CurrentWeapon;
            if (IsDead || cur == null || (cur.slotNumber != 5 && cur.slotNumber != 6 && cur.slotNumber != 7) || cur.currentClipAmmo <= 0)
            {
                return false;
            }

            _nextFireTime = Time.time + 0.55f;
            var type = cur.slotNumber == 5 ? GrenadeType.HE : (cur.slotNumber == 6 ? GrenadeType.Flash : GrenadeType.Smoke);
            Vector3 aimDir = playerCamera != null ? playerCamera.transform.forward : transform.forward;
            Vector3 origin = (playerCamera != null ? playerCamera.transform.position : AimOrigin) + aimDir * 0.45f + Vector3.up * 0.06f;
            float speed = longThrow ? 19.5f : 10.5f;
            Vector3 velocity = aimDir * speed + Vector3.up * (longThrow ? 3.8f : 2.6f);

            ThrownGrenade.Spawn(type, origin, velocity, this, transform);
            if (type == GrenadeType.Smoke)
            {
                MatchRoundManager.Instance?.NotifyTutorialSmoke();
            }
            TacticalWeaponAudio.PlayRadio("fireinhole", 0.72f);
            if (KerekeNetworkManager.Instance != null && KerekeNetworkManager.Instance.IsMultiplayer && NetworkMatchState.Instance != null && Unity.Netcode.NetworkManager.Singleton != null)
            {
                NetworkMatchState.Instance.RequestThrowGrenadeRpc((int)type, origin, velocity, Unity.Netcode.NetworkManager.Singleton.LocalClientId);
            }

            if (audioSource != null)
            {
                AudioClip throwClip = TacticalWeaponAudio.Load("pinpull") ?? drawSound;
                if (throwClip != null)
                {
                    audioSource.pitch = 1.05f;
                    audioSource.PlayOneShot(throwClip, 0.6f);
                }
            }

            cur.currentClipAmmo = Mathf.Max(0, cur.currentClipAmmo - 1);
            if (cur.currentClipAmmo <= 0)
            {
                cur.isPossessed = false;
                if (cur.weaponObject != null) cur.weaponObject.SetActive(false);
                SelectFirstAvailableWeapon();
            }
            return true;
        }

        public void SelectFirstAvailableWeapon()
        {
            foreach (int slot in new[] { 1, 2, 3, 4, 5, 6, 7 })
            {
                var w = weapons.Find(x => x.slotNumber == slot && x.isPossessed);
                if (w != null)
                {
                    SelectSlot(slot);
                    return;
                }
            }
        }

        private void HandleWeaponPickupAndDrop()
        {
            // Recogida automatica al caminar sobre una C4 caida si somos Terroristas y nadie mas la tiene
            if (playerTeam == PlayerTeam.Terrorist && !HasC4)
            {
                var droppedC4 = DroppedWeaponPickup.FindActiveDroppedC4();
                if (droppedC4 != null && droppedC4.CanBePickedUpBy(transform) &&
                    (MatchRoundManager.Instance == null || !MatchRoundManager.Instance.IsC4CarriedOrPlanted(this)))
                {
                    float distC4 = Vector3.Distance(transform.position + Vector3.up * 0.8f, droppedC4.transform.position);
                    if (distC4 <= 1.65f)
                    {
                        PickupOrSwapWeapon(droppedC4);
                        if (drawSound != null && audioSource != null)
                        {
                            audioSource.pitch = 1.15f;
                            audioSource.PlayOneShot(drawSound, 0.55f);
                        }
                    }
                }
            }

            NearbyPickup = FindNearestPickup();

            bool dropPressed = KerekeInput.WasPressedThisFrame(GameAction.Drop);
            bool pickupPressed = KerekeInput.WasPressedThisFrame(GameAction.Use);

            if (dropPressed)
            {
                DropCurrentFirearm();
            }

            if (pickupPressed && NearbyPickup != null)
            {
                // Si eres policia junto a una bomba plantada activa, la E prioriza desactivar la bomba
                var bomb = C4Bomb.Instance;
                bool nearBombToDefuse = playerTeam == PlayerTeam.CounterTerrorist &&
                    bomb != null && bomb.isPlanted && !bomb.isDefused && !bomb.isExploded &&
                    Vector3.Distance(transform.position, bomb.transform.position) < 2.8f;
                if (!nearBombToDefuse)
                {
                    PickupOrSwapWeapon(NearbyPickup);
                }
            }
        }

        private DroppedWeaponPickup FindNearestPickup()
        {
            DroppedWeaponPickup best = null;
            float bestDist = 2.25f;
            for (int i = 0; i < DroppedWeaponPickup.ActivePickups.Count; i++)
            {
                var p = DroppedWeaponPickup.ActivePickups[i];
                if (p == null || p.consumed) continue;
                if (p.slotNumber == 4)
                {
                    if (playerTeam != PlayerTeam.Terrorist || HasC4 || !p.CanBePickedUpBy(transform)) continue;
                    if (MatchRoundManager.Instance != null && MatchRoundManager.Instance.IsC4CarriedOrPlanted(this)) continue;
                }
                else if (p.slotNumber >= 5 && p.slotNumber <= 7 && !CanPickupGrenadeSlot(p.slotNumber)) continue;
                else if (p.slotNumber == 8 && (playerTeam != PlayerTeam.CounterTerrorist || hasDefuseKit)) continue;
                float d = Vector3.Distance(transform.position + Vector3.up * 0.8f, p.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = p;
                }
            }
            return best;
        }

        public void DropCurrentFirearm()
        {
            var cur = CurrentWeapon;
            if (cur == null || !cur.isPossessed) return;
            bool isGun = (cur.slotNumber == 1 || cur.slotNumber == 2);
            bool isDroppableC4 = (cur.slotNumber == 4 && playerTeam == PlayerTeam.Terrorist);
            bool isGrenade = (cur.slotNumber >= 5 && cur.slotNumber <= 7 && cur.currentClipAmmo > 0);
            if (!isGun && !isDroppableC4 && !isGrenade) return;

            if (isGrenade)
            {
                _grenadePinPulled = false;
                string dropName = cur.slotNumber == 5 ? "Granada HE" : (cur.slotNumber == 6 ? "Granada Flash" : "Granada de Humo");
                MatchRoundManager.Instance?.SpawnDroppedWeapon(
                    cur.slotNumber, dropName, 1, 0,
                    transform.position + Vector3.up * 0.9f, transform.forward, transform, 0.9f);

                cur.currentClipAmmo = Mathf.Max(0, cur.currentClipAmmo - 1);
                if (cur.currentClipAmmo <= 0)
                {
                    int itemId = cur.slotNumber == 5 ? 4 : (cur.slotNumber == 6 ? 5 : 6);
                    RemoveLatestPurchaseRecord(itemId);
                    cur.isPossessed = false;
                    if (cur.weaponObject != null) cur.weaponObject.SetActive(false);
                    SelectFirstAvailableWeapon();
                }
                return;
            }

            MatchRoundManager.Instance?.SpawnDroppedWeapon(
                cur.slotNumber, cur.weaponName, cur.currentClipAmmo, cur.reserveAmmo,
                transform.position + Vector3.up * 0.9f, transform.forward, transform, 0.9f);

            cur.isPossessed = false;
            if (isGun)
            {
                cur.currentClipAmmo = 0;
                cur.reserveAmmo = 0;
            }
            if (cur.weaponObject != null) cur.weaponObject.SetActive(false);
            PlantProgress = 0f;
            SelectFirstAvailableWeapon();
        }

        public void PickupOrSwapWeapon(DroppedWeaponPickup pickup)
        {
            if (pickup == null || pickup.consumed) return;
            if (pickup.slotNumber == 4)
            {
                if (playerTeam != PlayerTeam.Terrorist || HasC4) return;
                if (MatchRoundManager.Instance != null && MatchRoundManager.Instance.IsC4CarriedOrPlanted(this)) return;
            }
            else if (pickup.slotNumber >= 5 && pickup.slotNumber <= 7 && !CanPickupGrenadeSlot(pickup.slotNumber)) return;
            else if (pickup.slotNumber == 8 && (playerTeam != PlayerTeam.CounterTerrorist || hasDefuseKit)) return;

            var currentlyHeld = (pickup.slotNumber == 1)
                ? weapons.Find(x => x.slotNumber == 1 && x.isPossessed)
                : (pickup.slotNumber == 2 ? weapons.Find(x => x.slotNumber == 2 && x.isPossessed) : null);

            if (KerekeNetworkManager.Instance != null && KerekeNetworkManager.Instance.IsClientOnly && NetworkMatchState.Instance != null && pickup.networkPickupId > 0)
            {
                pickup.consumed = true;
                int swapSlot = currentlyHeld != null ? currentlyHeld.slotNumber : -1;
                string swapName = currentlyHeld != null ? (currentlyHeld.weaponName ?? string.Empty) : string.Empty;
                int swapClip = currentlyHeld != null ? currentlyHeld.currentClipAmmo : 0;
                int swapReserve = currentlyHeld != null ? currentlyHeld.reserveAmmo : 0;
                if (currentlyHeld != null)
                {
                    currentlyHeld.isPossessed = false;
                    if (currentlyHeld.weaponObject != null) currentlyHeld.weaponObject.SetActive(false);
                }
                NearbyPickup = null;
                NetworkMatchState.Instance.RequestClaimDroppedPickupRpc(
                    pickup.networkPickupId, swapSlot, swapName, swapClip, swapReserve,
                    pickup.transform.position, transform.forward * 0.25f);
                return;
            }

            if (currentlyHeld != null)
            {
                // Cambiar arma actual por la del suelo conservando sus balas restantes
                MatchRoundManager.Instance?.SpawnDroppedWeapon(
                    currentlyHeld.slotNumber, currentlyHeld.weaponName,
                    currentlyHeld.currentClipAmmo, currentlyHeld.reserveAmmo,
                    pickup.transform.position, transform.forward * 0.25f);
                currentlyHeld.isPossessed = false;
                if (currentlyHeld.weaponObject != null) currentlyHeld.weaponObject.SetActive(false);
            }

            int claimedSlot = pickup.slotNumber;
            string claimedName = pickup.weaponName;
            int claimedClip = pickup.clipAmmo;
            int claimedReserve = pickup.reserveAmmo;

            if (MatchRoundManager.Instance != null) MatchRoundManager.Instance.ConsumeDroppedPickup(pickup);
            else Destroy(pickup.gameObject);
            NearbyPickup = null;

            ApplyClaimedPickupFromServer(claimedSlot, claimedName, claimedClip, claimedReserve);
        }

        public void ApplyClaimedPickupFromServer(int slotNumber, string weaponName, int clipAmmo, int reserveAmmo)
        {
            if (slotNumber == 8)
            {
                if (playerTeam == PlayerTeam.CounterTerrorist)
                {
                    hasDefuseKit = true;
                    if (drawSound != null && audioSource != null) audioSource.PlayOneShot(drawSound, 0.5f);
                }
                return;
            }

            EnsureGrenadeSlots();
            var slotWeapon = slotNumber == 1
                ? (weapons.Find(x => x.slotNumber == 1 && !string.IsNullOrEmpty(weaponName) && x.weaponName == weaponName)
                    ?? weapons.Find(x => x.slotNumber == 1))
                : weapons.Find(x => x.slotNumber == slotNumber);
            if (slotWeapon == null) return;

            slotWeapon.isPossessed = true;
            if (slotNumber >= 5 && slotNumber <= 7)
            {
                int currentCount = slotWeapon.isPossessed ? Mathf.Max(0, slotWeapon.currentClipAmmo) : 0;
                slotWeapon.isPossessed = true;
                slotWeapon.currentClipAmmo = Mathf.Min(MaxGrenadesPerType, currentCount + Mathf.Max(1, clipAmmo));
                slotWeapon.reserveAmmo = 0;
                if (drawSound != null && audioSource != null) audioSource.PlayOneShot(drawSound, 0.45f);
                return;
            }

            if (slotNumber == 1 || slotNumber == 2)
            {
                slotWeapon.currentClipAmmo = clipAmmo;
                slotWeapon.reserveAmmo = reserveAmmo;
            }
            SelectSlot(slotWeapon.slotNumber);
        }

        public void RespawnForNewRound(Vector3 spawnPos, Quaternion spawnRot, bool giveC4 = true, bool survivedPrevious = true)
        {
            bool wasAlive = !IsDead;
            IsDead = false;
            health = 100f;
            _isReloading = false;
            _isAiming = false;
            _grenadePinPulled = false;
            _flashBlindTimer = 0f;
            RecentDamageHits.Clear();
            PlantProgress = 0f;
            DefuseProgress = 0f;
            SetTeam(playerTeam);
            if (_fpc != null) _fpc.OnPlayerRespawned(spawnPos, spawnRot);
            PrepareLoadoutForRound(wasAlive && survivedPrevious, giveC4);
            var ik = GetComponent<SoldierWeaponArmIK>();
            if (ik != null)
            {
                ik.enabled = true;
                ik.RefreshCharacterSkin();
            }
        }

        private static bool HasAnimatorParameter(Animator anim, string paramName, AnimatorControllerParameterType paramType)
        {
            if (anim == null || anim.runtimeAnimatorController == null) return false;
            var parameters = anim.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].type == paramType && parameters[i].name == paramName)
                {
                    return true;
                }
            }
            return false;
        }

        public bool IsSniperZoomed => _isAiming && !IsDead && CurrentWeapon != null && CurrentWeapon.isSniperScope;

        private void HandleAiming()
        {
            var cur = CurrentWeapon;
            bool canAim = !IsDefusing && (cur == null || cur.slotNumber <= 2);
            bool aimInput = canAim && KerekeInput.IsHeld(GameAction.Aim);

            _isAiming = aimInput;
            bool nowSniperZoomed = IsSniperZoomed;
            if (nowSniperZoomed && !_wasSniperZoomed && audioSource != null)
            {
                AudioClip zoomClip = TacticalWeaponAudio.Load("zoom");
                if (zoomClip != null)
                {
                    audioSource.pitch = 1.0f;
                    audioSource.PlayOneShot(zoomClip, 0.8f);
                }
            }
            _wasSniperZoomed = nowSniperZoomed;
            float zoomFov = (cur != null && cur.customAimFOV > 0f) ? cur.customAimFOV : aimFOV;
            float targetFOV = _isAiming ? zoomFov : normalFOV;

            if (playerCamera != null)
            {
                playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFOV, Time.deltaTime * aimSpeed);
            }

            if (cur != null && cur.weaponObject != null && cur.isSniperScope)
            {
                bool showModel = !_isAiming;
                foreach (var r in cur.weaponObject.GetComponentsInChildren<Renderer>(true))
                {
                    if (r != null && !r.name.ToLowerInvariant().Contains("hand") && !r.name.ToLowerInvariant().Contains("arm"))
                    {
                        r.enabled = showModel;
                    }
                }
            }

            if (cur != null && cur.weaponAnimator != null &&
                HasAnimatorParameter(cur.weaponAnimator, "IsAiming", AnimatorControllerParameterType.Bool))
            {
                cur.weaponAnimator.SetBool("IsAiming", _isAiming);
            }
        }

        private void AssignRealWeaponSounds()
        {
            for (int i = 0; i < weapons.Count; i++)
            {
                var w = weapons[i];
                if (w == null || w.slotNumber > 2) continue;
                AudioClip real = TacticalWeaponAudio.GetShootClip(w.weaponName, w.slotNumber);
                if (real != null)
                {
                    w.customShootSound = real;
                }
            }
        }

        private void StopReload()
        {
            if (_reloadCoroutine != null)
            {
                StopCoroutine(_reloadCoroutine);
                _reloadCoroutine = null;
            }
            StopReloadAudio();
            _isReloading = false;
        }

        private void StopReloadAudio()
        {
            if (_reloadAudioCoroutine != null)
            {
                StopCoroutine(_reloadAudioCoroutine);
                _reloadAudioCoroutine = null;
            }
        }

        private IEnumerator PlayDelayedClipRoutine(AudioClip clip, float delay, float volume)
        {
            if (clip == null || audioSource == null) yield break;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (!IsDead && audioSource != null)
            {
                audioSource.pitch = Random.Range(0.97f, 1.03f);
                audioSource.PlayOneShot(clip, volume);
            }
        }

        private IEnumerator PlayReloadStepsRoutine(Weapon weapon)
        {
            if (weapon == null || audioSource == null) yield break;
            var steps = TacticalWeaponAudio.GetReloadSteps(weapon.weaponName, weapon.slotNumber);
            if (steps == null || steps.Length == 0)
            {
                if (reloadSound != null)
                {
                    audioSource.pitch = 1.0f;
                    audioSource.PlayOneShot(reloadSound, 0.8f);
                }
                yield break;
            }

            float prevDelay = 0f;
            bool playedAny = false;
            for (int i = 0; i < steps.Length; i++)
            {
                float wait = Mathf.Max(0f, steps[i].delay - prevDelay);
                prevDelay = steps[i].delay;
                if (wait > 0f) yield return new WaitForSeconds(wait);
                if (!_isReloading || IsDead || CurrentWeapon != weapon) yield break;

                AudioClip c = TacticalWeaponAudio.Load(steps[i].clipName);
                if (c != null && audioSource != null)
                {
                    audioSource.pitch = 1.0f;
                    audioSource.PlayOneShot(c, 0.78f);
                    playedAny = true;
                }
            }

            if (!playedAny && reloadSound != null && audioSource != null)
            {
                audioSource.pitch = 1.0f;
                audioSource.PlayOneShot(reloadSound, 0.8f);
            }
            _reloadAudioCoroutine = null;
        }

        private static Texture2D _scopeBlackTex;
        private static Texture2D _scopeCircleTex;

        private static Texture2D GetScopeCircleTexture()
        {
            if (_scopeCircleTex != null) return _scopeCircleTex;

            const int sz = 512;
            float c = (sz - 1) * 0.5f;
            float outerR = sz * 0.482f;
            float innerVignette = sz * 0.435f;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            for (int y = 0; y < sz; y++)
            {
                float dy = y - c;
                float ady = Mathf.Abs(dy);
                for (int x = 0; x < sz; x++)
                {
                    float dx = x - c;
                    float adx = Mathf.Abs(dx);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    // Borde circular nítido y suave hacia el centro totalmente transparente
                    float edgeT = Mathf.Clamp01((dist - (outerR - 3.0f)) / 4.5f);
                    float edgeAlpha = edgeT * edgeT * (3f - 2f * edgeT);
                    float vigT = Mathf.Clamp01((dist - innerVignette) / Mathf.Max(1f, (outerR - 2.0f) - innerVignette));
                    float vignette = (vigT * vigT * (3f - 2f * vigT)) * 0.42f;
                    float alpha = Mathf.Clamp01(Mathf.Max(edgeAlpha, vignette));
                    Color px = new Color(0f, 0f, 0f, alpha);

                    if (dist <= outerR + 1f)
                    {
                        bool hLine = ady <= 0.85f;
                        bool vLine = adx <= 0.85f;
                        bool hPost = ady <= 2.2f && adx >= sz * 0.28f;
                        bool vPost = adx <= 2.2f && ady >= sz * 0.28f;

                        bool tick = false;
                        for (int k = 1; k <= 4 && !tick; k++)
                        {
                            float tp = k * 28f;
                            float tickHalf = (k % 2 == 0) ? 5.0f : 3.2f;
                            if ((Mathf.Abs(adx - tp) <= 0.85f && ady <= tickHalf) ||
                                (Mathf.Abs(ady - tp) <= 0.85f && adx <= tickHalf))
                            {
                                tick = true;
                            }
                        }

                        if (hLine || vLine || hPost || vPost || tick)
                        {
                            float lineA = (hPost || vPost) ? 0.96f : 0.88f;
                            if (lineA > px.a) px = new Color(0.02f, 0.02f, 0.02f, lineA);
                        }

                        if (dist <= 2.0f)
                        {
                            float dotA = Mathf.Clamp01(1f - Mathf.Max(0f, dist - 1.0f));
                            px = Color.Lerp(px, new Color(0.95f, 0.14f, 0.12f, 1f), dotA);
                        }
                    }

                    tex.SetPixel(x, y, px);
                }
            }
            tex.Apply();
            _scopeCircleTex = tex;
            return _scopeCircleTex;
        }

        private void OnGUI()
        {
            if (!IsSniperZoomed || IsGameMenuBlockingInput) return;
            if (_scopeBlackTex == null)
            {
                _scopeBlackTex = new Texture2D(1, 1);
                _scopeBlackTex.SetPixel(0, 0, Color.black);
                _scopeBlackTex.Apply();
            }

            Texture2D circleTex = GetScopeCircleTexture();
            float w = Screen.width;
            float h = Screen.height;
            float d = Mathf.Min(w, h) * 0.88f;
            float x0 = (w - d) * 0.5f;
            float y0 = (h - d) * 0.5f;

            // Dibujar apertura circular centrada y bandas negras exteriores con solapamiento para evitar grietas de 1px
            GUI.DrawTexture(new Rect(x0, y0, d, d), circleTex);
            GUI.DrawTexture(new Rect(-2f, -2f, x0 + 6f, h + 4f), _scopeBlackTex);
            GUI.DrawTexture(new Rect(x0 + d - 4f, -2f, w - (x0 + d - 4f) + 6f, h + 4f), _scopeBlackTex);
            GUI.DrawTexture(new Rect(x0 - 4f, -2f, d + 8f, y0 + 6f), _scopeBlackTex);
            GUI.DrawTexture(new Rect(x0 - 4f, y0 + d - 4f, d + 8f, h - (y0 + d - 4f) + 6f), _scopeBlackTex);
        }
    }
}
