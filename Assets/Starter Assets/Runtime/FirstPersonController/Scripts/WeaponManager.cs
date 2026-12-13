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

    public class WeaponManager : MonoBehaviour
    {
        [System.Serializable]
        public class Weapon
        {
            public string weaponName;
            public int slotNumber; // 1: Primary, 2: Secondary, 3: Knife, 4: C4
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
        }

        [Header("Weapon Slots")]
        public List<Weapon> weapons = new List<Weapon>();
        public int currentWeaponIndex = 0;

        [Header("Team / Role")]
        public PlayerTeam playerTeam = PlayerTeam.Terrorist;

        [Header("Player Stats")]
        public float health = 100f;
        public float armor = 100f; // Chaleco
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

        // C4 Planting & Defusing
        public float PlantProgress { get; private set; }
        public float DefuseProgress { get; private set; }
        public bool IsPlanting => PlantProgress > 0f;
        public bool IsDefusing => DefuseProgress > 0f;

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
            FindMuzzles();
            SelectSlot(1);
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
            var soldado = transform.Find("SOLDADO OBJ TEXTURAS");
            if (soldado != null)
            {
                soldado.localPosition = Vector3.zero;
                soldado.localRotation = Quaternion.identity;

                var anim = soldado.GetComponent<Animator>();
                if (anim != null) anim.applyRootMotion = false;

                // En primera persona queremos ver el torso, pantalones y botas al mirar hacia abajo,
                // pero la cabeza, ojos, máscara y la piel desnuda del cuello/cuerpo ("Body") deben ocultarse
                // para que no se vea el cráter o hueco del cuello cortado.
                foreach (var smr in soldado.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    string n = smr.name.ToLower();
                    if (n.Contains("mask") || n.Contains("eye") || n.Contains("eyelash") || n.Contains("head"))
                    {
                        smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                    }
                    else if (n == "body")
                    {
                        // Body contiene las manos del soldado; SoldierWeaponArmIK filtra el mesh para dejar solo antebrazos y manos.
                        smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                        smr.enabled = true;
                    }
                    else
                    {
                        // Tops (chaleco/camisa táctica), Bottoms (pantalones), Shoes (botas) visibles en primera persona
                        smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                        smr.enabled = true;
                    }
                }

                Debug.Log("[Kereke] Soldado configurado: Cabeza y Body en ShadowsOnly; Tops, Bottoms y Shoes visibles.");
            }
        }

        private void Update()
        {
            if (IsDead) return;

            CalculateSpread();
            HandleWeaponInput();
            HandleAiming();
            HandleShootingOrAction();
            HandleReload();
            HandleInspect();
            HandleDefusing();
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

            bool isCrouched = false;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                isCrouched = Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.cKey.isPressed;
            }
#else
            isCrouched = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);
#endif

            float baseSp = weapon.baseSpread;
            if (isCrouched)
            {
                baseSp = weapon.crouchSpread;
            }
            else if (isMoving)
            {
                baseSp = weapon.moveSpread;
            }

            if (_isAiming)
            {
                baseSp *= 0.5f;
            }

            CurrentSpread = Mathf.Clamp(baseSp + _currentSpray, 0.0015f, weapon.maxSpraySpread);
        }

        private void HandleWeaponInput()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                if (Keyboard.current.digit1Key.wasPressedThisFrame || Keyboard.current.numpad1Key.wasPressedThisFrame) SelectSlot(1);
                else if (Keyboard.current.digit2Key.wasPressedThisFrame || Keyboard.current.numpad2Key.wasPressedThisFrame) SelectSlot(2);
                else if (Keyboard.current.digit3Key.wasPressedThisFrame || Keyboard.current.numpad3Key.wasPressedThisFrame) SelectSlot(3);
                else if (Keyboard.current.digit4Key.wasPressedThisFrame || Keyboard.current.numpad4Key.wasPressedThisFrame) SelectSlot(4);
                else if (Keyboard.current.mKey.wasPressedThisFrame)
                {
                    SetTeam(playerTeam == PlayerTeam.Terrorist ? PlayerTeam.CounterTerrorist : PlayerTeam.Terrorist);
                }

                if (Mouse.current != null)
                {
                    float scroll = Mouse.current.scroll.ReadValue().y;
                    if (scroll > 0.1f) CycleWeapon(-1);
                    else if (scroll < -0.1f) CycleWeapon(1);
                }
            }
#else
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) SelectSlot(1);
            else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) SelectSlot(2);
            else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) SelectSlot(3);
            else if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) SelectSlot(4);
            else if (Input.GetKeyDown(KeyCode.M))
            {
                SetTeam(playerTeam == PlayerTeam.Terrorist ? PlayerTeam.CounterTerrorist : PlayerTeam.Terrorist);
            }

            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (scroll > 0.05f) CycleWeapon(-1);
            else if (scroll < -0.05f) CycleWeapon(1);
#endif
        }

        public void SelectSlot(int slotNumber)
        {
            if (IsDead) return;
            for (int i = 0; i < weapons.Count; i++)
            {
                if (weapons[i].slotNumber == slotNumber)
                {
                    if (weapons[i].isPossessed) SelectWeapon(i);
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
            if (_reloadCoroutine != null)
            {
                StopCoroutine(_reloadCoroutine);
                _reloadCoroutine = null;
            }
            _isReloading = false;
            _currentSpray = 0f;
            PlantProgress = 0f;
            LastSwitchTime = Time.time;

            for (int i = 0; i < weapons.Count; i++)
            {
                bool isCurrent = (i == currentWeaponIndex);
                if (weapons[i].weaponObject != null)
                {
                    weapons[i].weaponObject.SetActive(isCurrent);
                }

                if (isCurrent && weapons[i].weaponAnimator != null)
                {
                    if (HasAnimatorParameter(weapons[i].weaponAnimator, "IsPlanting", AnimatorControllerParameterType.Bool))
                    {
                        weapons[i].weaponAnimator.SetBool("IsPlanting", false);
                    }
                    if (HasAnimatorParameter(weapons[i].weaponAnimator, "PlantEnd", AnimatorControllerParameterType.Trigger))
                    {
                        weapons[i].weaponAnimator.ResetTrigger("PlantEnd");
                    }
                    weapons[i].weaponAnimator.SetTrigger("Draw");
                }
            }
            _c4PlantEndTriggered = false;

            if (drawSound != null && audioSource != null)
            {
                audioSource.pitch = 1.0f;
                audioSource.PlayOneShot(drawSound, 0.6f);
            }
        }

        private void HandleShootingOrAction()
        {
            var weapon = CurrentWeapon;
            if (weapon == null || weapon.weaponObject == null || _isReloading) return;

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
            bool shootInput = false;
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
            {
                shootInput = weapon.isAutomatic ? Mouse.current.leftButton.isPressed : Mouse.current.leftButton.wasPressedThisFrame;
            }
#else
            shootInput = weapon.isAutomatic ? Input.GetMouseButton(0) : Input.GetMouseButtonDown(0);
#endif

            if (shootInput && Time.time >= _nextFireTime)
            {
                if (weapon.currentClipAmmo > 0)
                {
                    Shoot(weapon);
                }
                else
                {
                    Reload();
                }
            }
        }

        private void HandleC4Planting(Weapon c4)
        {
            bool holdingPlant = false;
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null) holdingPlant = Mouse.current.leftButton.isPressed;
#else
            holdingPlant = Input.GetMouseButton(0);
#endif

            Animator anim = c4 != null ? c4.weaponAnimator : null;
            bool hasPlantBool = HasAnimatorParameter(anim, "IsPlanting", AnimatorControllerParameterType.Bool);
            bool hasPlantEnd = HasAnimatorParameter(anim, "PlantEnd", AnimatorControllerParameterType.Trigger);

            if (holdingPlant)
            {
                if (anim != null && HasAnimatorParameter(anim, "Inspect", AnimatorControllerParameterType.Trigger))
                {
                    anim.ResetTrigger("Inspect");
                }
                if (hasPlantBool) anim.SetBool("IsPlanting", true);

                PlantProgress += Time.deltaTime / 3.0f; // 3 seconds to plant
                if (hasPlantEnd && !_c4PlantEndTriggered && PlantProgress >= 0.83f)
                {
                    _c4PlantEndTriggered = true;
                    anim.SetTrigger("PlantEnd");
                }
                if (PlantProgress >= 1f)
                {
                    CompletePlanting(c4);
                }
            }
            else
            {
                _c4PlantEndTriggered = false;
                if (hasPlantBool) anim.SetBool("IsPlanting", false);
                PlantProgress = Mathf.Max(0f, PlantProgress - Time.deltaTime * 2f);
            }
        }

        private void CompletePlanting(Weapon c4)
        {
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

            Debug.Log("[Kereke] ¡BOMBA PLANTADA! CUENTA REGRESIVA DE 45 SEGUNDOS.");

            // Switch back to primary weapon
            SelectSlot(1);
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
            Vector3 snapOrigin = bombObj.transform.position + Vector3.up * 0.14f;
            if (TryRaycastIgnoringPlayer(snapOrigin, Vector3.down, 2.5f, out RaycastHit supportHit, bombObj.transform))
            {
                bombObj.transform.position = supportHit.point;
            }
        }

        private void HandleDefusing()
        {
            if (playerTeam != PlayerTeam.CounterTerrorist)
            {
                DefuseProgress = 0f;
                return;
            }

            var bomb = C4Bomb.Instance;
            if (bomb == null || !bomb.isPlanted || bomb.isDefused || bomb.isExploded)
            {
                DefuseProgress = 0f;
                return;
            }

            float dist = Vector3.Distance(transform.position, bomb.transform.position);
            bool holdingE = false;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null) holdingE = Keyboard.current.eKey.isPressed;
#else
            holdingE = Input.GetKey(KeyCode.E);
#endif

            if (dist < 2.8f && holdingE)
            {
                DefuseProgress += Time.deltaTime / bomb.defuseDuration;
                if (DefuseProgress >= 1f)
                {
                    DefuseProgress = 0f;
                    bomb.Defuse();
                }
            }
            else
            {
                DefuseProgress = Mathf.Max(0f, DefuseProgress - Time.deltaTime * 2f);
            }
        }

        private void HandleKnifeAttack(Weapon knife)
        {
            bool slash = false;
            bool stab = false;
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
            {
                slash = Mouse.current.leftButton.wasPressedThisFrame;
                stab = Mouse.current.rightButton.wasPressedThisFrame;
            }
#else
            slash = Input.GetMouseButtonDown(0);
            stab = Input.GetMouseButtonDown(1);
#endif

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
                if (Physics.Raycast(ray, out RaycastHit hit, 2.2f))
                {
                    CreateHitImpact(hit);
                    Debug.Log($"[Kereke Knife] {(stab ? "PUÑALADA" : "CUCHILLAZO")} en {hit.collider.name} (-{damage} HP)");
                }
            }
        }

        private void Shoot(Weapon weapon)
        {
            _nextFireTime = Time.time + weapon.fireRate;
            _lastShotTime = Time.time;
            weapon.currentClipAmmo--;
            _currentSpray = Mathf.Min(weapon.maxSpraySpread, _currentSpray + weapon.sprayIncreasePerShot);

            // 1. Fire Animation
            if (weapon.weaponAnimator != null)
            {
                weapon.weaponAnimator.SetTrigger("Fire");
            }

            // 2. Sound Effect
            AudioClip clipToPlay = weapon.customShootSound != null ? weapon.customShootSound : shootSound;
            if (clipToPlay != null && audioSource != null)
            {
                audioSource.pitch = Random.Range(0.96f, 1.04f);
                audioSource.PlayOneShot(clipToPlay, 0.9f);
            }

            // 3. Camera Recoil Kick
            if (_fpc != null && weapon.recoilKick > 0f)
            {
                _fpc.AddRecoil(weapon.recoilKick);
            }

            // 4. Spread and Trajectory
            Vector3 camOrigin = playerCamera.transform.position;
            Vector3 spreadOffset = (playerCamera.transform.right * Random.Range(-1f, 1f) + playerCamera.transform.up * Random.Range(-1f, 1f)) * CurrentSpread;
            Vector3 shootDirection = (playerCamera.transform.forward + spreadOffset).normalized;

            Vector3 endPoint = camOrigin + shootDirection * 150f;

            if (Physics.Raycast(camOrigin, shootDirection, out RaycastHit hit, 150f))
            {
                endPoint = hit.point;
                CreateHitImpact(hit);
            }

            // 5. Muzzle Origin
            Vector3 muzzlePos = (weapon.muzzleTransform != null) ? weapon.muzzleTransform.position : (camOrigin + playerCamera.transform.forward * 0.55f + playerCamera.transform.right * 0.12f - playerCamera.transform.up * 0.10f);
            
            // Sale limpia desde la punta del cañón hacia adelante
            Vector3 tracerStart = muzzlePos + shootDirection * 0.035f;

            // 6. Spawn Flash and Tracer
            StartCoroutine(SpawnMuzzleFlash(tracerStart));
            StartCoroutine(SpawnBulletTracer(tracerStart, endPoint));
        }

        private IEnumerator SpawnMuzzleFlash(Vector3 pos)
        {
            var flashObj = new GameObject("MuzzleFlashLight");
            flashObj.transform.position = pos;

            var light = flashObj.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.85f, 0.4f);
            light.range = 3.5f;
            light.intensity = 2.0f;

            // Flash quad star
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "FlashMesh";
            quad.transform.SetParent(flashObj.transform, false);
            quad.transform.localPosition = Vector3.forward * 0.015f;
            quad.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
            quad.transform.localScale = Vector3.one * 0.065f;

            var col = quad.GetComponent<Collider>();
            if (col != null) Destroy(col);

            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
            mat.color = new Color(1f, 0.95f, 0.6f, 0.95f);
            quad.GetComponent<Renderer>().sharedMaterial = mat;

            yield return new WaitForSeconds(0.025f);
            Destroy(flashObj);
        }

        private void CreateHitImpact(RaycastHit hit)
        {
            var impactObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            impactObj.name = "BulletHole";
            impactObj.transform.position = hit.point + hit.normal * 0.002f;
            impactObj.transform.rotation = Quaternion.LookRotation(-hit.normal);
            impactObj.transform.localScale = Vector3.one * 0.045f;

            var col = impactObj.GetComponent<Collider>();
            if (col != null) Destroy(col);

            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
            mat.color = new Color(0.12f, 0.12f, 0.12f, 0.92f);
            impactObj.GetComponent<Renderer>().sharedMaterial = mat;

            if (hit.collider != null) impactObj.transform.SetParent(hit.collider.transform, true);

            Destroy(impactObj, 8f);
        }

        private IEnumerator SpawnBulletTracer(Vector3 start, Vector3 end)
        {
            var tracerObj = new GameObject("BulletTracer");
            var lr = tracerObj.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.SetPosition(0, start);
            lr.SetPosition(1, start);
            lr.startWidth = 0.0022f; // CS 1.6 Fina y nítida
            lr.endWidth = 0.0007f;

            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
            mat.color = new Color(1f, 0.92f, 0.5f, 0.95f);
            lr.sharedMaterial = mat;

            float totalDist = Vector3.Distance(start, end);
            Vector3 dir = (end - start).normalized;
            float speed = 350f; // Alta velocidad balística
            float traveled = 0f;
            float tracerLength = Mathf.Min(1.4f, totalDist * 0.5f);

            while (traveled < totalDist)
            {
                traveled += speed * Time.deltaTime;
                Vector3 head = start + dir * Mathf.Min(traveled, totalDist);
                Vector3 tail = start + dir * Mathf.Max(0f, traveled - tracerLength);

                if (lr != null)
                {
                    lr.SetPosition(0, tail);
                    lr.SetPosition(1, head);
                }

                if (traveled >= totalDist) break;
                yield return null;
            }

            Destroy(tracerObj, 0.01f);
        }

        private void HandleReload()
        {
            var weapon = CurrentWeapon;
            if (weapon == null || _isReloading || weapon.slotNumber >= 3) return;

            bool reloadKey = false;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                reloadKey = Keyboard.current.rKey.wasPressedThisFrame;
            }
#else
            reloadKey = Input.GetKeyDown(KeyCode.R);
#endif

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
                weapon.weaponAnimator.SetTrigger("Reload");
            }

            if (reloadSound != null && audioSource != null)
            {
                audioSource.pitch = 1.0f;
                audioSource.PlayOneShot(reloadSound, 0.8f);
            }

            yield return new WaitForSeconds(weapon.reloadDuration > 0.1f ? weapon.reloadDuration : 2.8f);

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

            bool inspectPressed = false;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                inspectPressed = Keyboard.current.hKey.wasPressedThisFrame;
            }
#else
            inspectPressed = Input.GetKeyDown(KeyCode.H);
#endif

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

            if (HasAnimatorParameter(weapon.weaponAnimator, "Inspect", AnimatorControllerParameterType.Trigger))
            {
                weapon.weaponAnimator.ResetTrigger("Inspect");
                weapon.weaponAnimator.SetTrigger("Inspect");
            }
        }

        public void SetTeam(PlayerTeam newTeam)
        {
            playerTeam = newTeam;
            for (int i = 0; i < weapons.Count; i++)
            {
                if (weapons[i].slotNumber == 4)
                {
                    weapons[i].isPossessed = (newTeam == PlayerTeam.Terrorist && (C4Bomb.Instance == null || !C4Bomb.Instance.isPlanted));
                }
            }
            if (newTeam == PlayerTeam.CounterTerrorist && CurrentWeapon != null && CurrentWeapon.slotNumber == 4)
            {
                SelectSlot(1);
            }
            Debug.Log($"[Kereke] Rol cambiado a: {(newTeam == PlayerTeam.Terrorist ? "TERRORISTA" : "POLICÍA (CT)")}");
        }

        public void ApplyExplosionDamage(float rawDamage, float distance)
        {
            if (IsDead || rawDamage <= 0f) return;

            float armorAbsorb = Mathf.Min(armor, rawDamage * 0.45f);
            armor = Mathf.Max(0f, armor - armorAbsorb);
            float hpLoss = Mathf.Max(0f, rawDamage - armorAbsorb * 0.5f);
            health = Mathf.Max(0f, health - hpLoss);

            Debug.Log($"[Kereke C4] Daño por explosion a {distance:F1}m: -{hpLoss:F1} HP | Vida={health:F0} Chaleco={armor:F0}");
            if (health <= 0f)
            {
                Die();
            }
        }

        public void Die()
        {
            if (IsDead) return;
            IsDead = true;
            health = 0f;
            _isReloading = false;
            _isAiming = false;
            PlantProgress = 0f;
            DefuseProgress = 0f;
            if (_reloadCoroutine != null)
            {
                StopCoroutine(_reloadCoroutine);
                _reloadCoroutine = null;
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

            Debug.Log("[Kereke] JUGADOR ELIMINADO POR LA EXPLOSIÓN DE LA C4.");
        }

        public void RespawnForNewRound(Vector3 spawnPos, Quaternion spawnRot)
        {
            IsDead = false;
            health = 100f;
            armor = 100f;
            _isReloading = false;
            _isAiming = false;
            PlantProgress = 0f;
            DefuseProgress = 0f;
            SetTeam(playerTeam);
            var ik = GetComponent<SoldierWeaponArmIK>();
            if (ik != null) ik.enabled = true;
            SelectSlot(1);
            if (_fpc != null) _fpc.OnPlayerRespawned(spawnPos, spawnRot);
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

        private void HandleAiming()
        {
            bool aimInput = false;
            bool canAim = CurrentWeapon == null || CurrentWeapon.slotNumber <= 2;
#if ENABLE_INPUT_SYSTEM
            if (canAim && Mouse.current != null)
            {
                aimInput = Mouse.current.rightButton.isPressed;
            }
#else
            if (canAim)
            {
                aimInput = Input.GetMouseButton(1);
            }
#endif

            _isAiming = aimInput;
            float targetFOV = _isAiming ? aimFOV : normalFOV;

            if (playerCamera != null)
            {
                playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFOV, Time.deltaTime * aimSpeed);
            }

            var cur = CurrentWeapon;
            if (cur != null && cur.weaponAnimator != null &&
                HasAnimatorParameter(cur.weaponAnimator, "IsAiming", AnimatorControllerParameterType.Bool))
            {
                cur.weaponAnimator.SetBool("IsAiming", _isAiming);
            }
        }
    }
}
