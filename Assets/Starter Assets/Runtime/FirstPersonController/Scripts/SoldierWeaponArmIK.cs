using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Conduce los brazos y dedos reales del soldado (SOLDADO OBJ TEXTURAS) mediante Two-Bone IK
    /// hacia los huesos animados del arma activa (M4_FPS), ocultando las manos propias del viewmodel (Hand_Mesh)
    /// y filtrando la malla Body para mostrar unicamente las manos/antebrazos sin el cuello ni torso desnudo.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class SoldierWeaponArmIK : MonoBehaviour
    {
        private struct FingerPair
        {
            public Transform soldierBone;
            public Transform soldierChild;
            public Transform weaponBone;
            public Transform weaponChild;
            public int segment; // 1, 2 or 3
            public int fingerOrder; // 0=Index, 1=Middle, 2=Ring, 3=Pinky
            public bool isThumb;
            public bool isIndex;
        }

        private class ArmChain
        {
            public bool isLeft;
            public Transform shoulder;
            public Transform upper;
            public Transform lower;
            public Transform hand;
            public Transform targetUpper;
            public Transform targetLower;
            public Transform targetHand;
            public Transform sIdx1;
            public Transform sPnk1;
            public Transform sMid1;
            public Transform wMid1;
            public Quaternion soldierHandLocalFrame;
            public Quaternion weaponHandLocalFrame;
            public bool hasHandFrame;
            public List<FingerPair> fingers = new List<FingerPair>();
        }

        private Transform _soldadoRoot;
        private Transform _spine;
        private Transform _spine1;
        private Transform _spine2;
        private Transform _cameraTarget;
        private Transform _cameraTransform;
        private Transform _weaponHolder;
        private Transform _weaponMainBone;
        private Vector3 _defaultWeaponHolderLocalPos;
        private Quaternion _defaultWeaponHolderLocalRot = Quaternion.identity;
        private float _wallPullBack = 0f;
        private readonly RaycastHit[] _wallCheckHits = new RaycastHit[12];
        private WeaponManager _weaponManager;
        private Animator _soldierAnimator;
        private GameObject _currentWeaponObj;
        private ArmChain _leftArm;
        private ArmChain _rightArm;
        private string _bonePrefix = "mixamorig:";
        private readonly HashSet<SkinnedMeshRenderer> _filteredRenderers = new HashSet<SkinnedMeshRenderer>();
        private readonly List<SkinnedMeshRenderer> _hiddenViewmodelRenderers = new List<SkinnedMeshRenderer>();
        private int _weaponSlot = 1;
        private bool _isLegacyM4Fps;
        private bool _isAkmFps;
        private bool _isL96Fps;
        private Renderer _akmBaseRend;
        private Renderer _akmTriggerRend;
        private Renderer _akmMagRend;
        private float _knifeGripWeight = 1f;
        private float _rifleReloadLift = 0f;

        private void Start()
        {
            _weaponManager = GetComponent<WeaponManager>();
            var fpc = GetComponent<FirstPersonController>();
            if (fpc != null && fpc.CinemachineCameraTarget != null)
            {
                _cameraTarget = fpc.CinemachineCameraTarget.transform;
            }
            var mainCam = GetComponentInChildren<Camera>(true);
            if (mainCam != null) _cameraTransform = mainCam.transform;

            RefreshCharacterSkin();
            if (_currentWeaponObj != null && _currentWeaponObj.transform.parent != null)
            {
                _weaponHolder = _currentWeaponObj.transform.parent;
                _defaultWeaponHolderLocalPos = _weaponHolder.localPosition;
                _defaultWeaponHolderLocalRot = _weaponHolder.localRotation;
            }
        }

        public void RefreshCharacterSkin()
        {
            if (_weaponManager == null) _weaponManager = GetComponent<WeaponManager>();
            Transform candidate = null;
            var swat = transform.Find("SWAT_Character");
            var sol = transform.Find("SOLDADO OBJ TEXTURAS");
            if (swat != null && swat.gameObject.activeInHierarchy) candidate = swat;
            else if (sol != null && sol.gameObject.activeInHierarchy) candidate = sol;
            else
            {
                foreach (var anim in GetComponentsInChildren<Animator>(true))
                {
                    string n = anim.gameObject.name.ToLower();
                    if ((n.Contains("soldado") || n.Contains("swat")) && anim.gameObject.activeInHierarchy)
                    {
                        candidate = anim.transform;
                        break;
                    }
                }
            }
            if (candidate == null) candidate = sol ?? swat;

            _soldadoRoot = candidate;
            _spine = _spine1 = _spine2 = null;
            _soldierAnimator = null;
            if (_soldadoRoot != null)
            {
                _bonePrefix = _soldadoRoot.Find("swat:Hips") != null ? "swat:" : "mixamorig:";
                _soldierAnimator = _soldadoRoot.GetComponent<Animator>();
                if (_soldierAnimator != null)
                {
                    _soldierAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                }
                _spine = _soldadoRoot.Find($"{_bonePrefix}Hips/{_bonePrefix}Spine");
                if (_spine != null) _spine1 = _spine.Find($"{_bonePrefix}Spine1");
                if (_spine1 != null) _spine2 = _spine1.Find($"{_bonePrefix}Spine2");
                FilterSoldierBodyMeshToHandsOnly();
            }

            RefreshWeaponBindings();
        }

        private void LateUpdate()
        {
            if (_soldadoRoot == null || !_soldadoRoot.gameObject.activeInHierarchy)
            {
                RefreshCharacterSkin();
            }

            GameObject activeWeapon = (_weaponManager != null && _weaponManager.CurrentWeapon != null)
                ? _weaponManager.CurrentWeapon.weaponObject
                : null;

            if (activeWeapon != _currentWeaponObj)
            {
                RefreshWeaponBindings();
            }

            for (int i = 0; i < _hiddenViewmodelRenderers.Count; i++)
            {
                if (_hiddenViewmodelRenderers[i] != null && _hiddenViewmodelRenderers[i].enabled)
                {
                    _hiddenViewmodelRenderers[i].enabled = false;
                }
            }

            if (_soldadoRoot == null || _currentWeaponObj == null || !_currentWeaponObj.activeInHierarchy)
                return;

            AlignUpperTorsoToAim();
            UpdateKnifeGripWeight();
            if (_weaponSlot == 3 && _weaponHolder != null && _knifeGripWeight < 0.999f)
            {
                Vector3 inspectLiftDir = _cameraTransform != null ? _cameraTransform.up : transform.up;
                _weaponHolder.position += inspectLiftDir * (0.035f * (1f - _knifeGripWeight));
            }
            EnsureWeaponWithinArmReach();
            Vector3 chestLow = _spine1 != null ? _spine1.position + transform.forward * 0.06f : transform.position + Vector3.up * 1.0f;
            Vector3 chestHigh = _spine2 != null ? _spine2.position + transform.forward * 0.08f : transform.position + Vector3.up * 1.3f;
            bool isReloadingNow = false;
            bool isInspectingNow = false;
            Animator curWAnim = (_weaponManager != null && _weaponManager.CurrentWeapon != null)
                ? _weaponManager.CurrentWeapon.weaponAnimator
                : null;
            if (curWAnim != null)
            {
                AnimatorStateInfo st = curWAnim.GetCurrentAnimatorStateInfo(0);
                isReloadingNow = st.IsName("Reload") || (curWAnim.IsInTransition(0) && curWAnim.GetNextAnimatorStateInfo(0).IsName("Reload"));
                isInspectingNow = st.IsName("Inspect") || (curWAnim.IsInTransition(0) && curWAnim.GetNextAnimatorStateInfo(0).IsName("Inspect"));
            }
            bool akmSteadyGrip = _isAkmFps && !isReloadingNow && !isInspectingNow;
            bool akmReloadOrInspect = _isAkmFps && (isReloadingNow || isInspectingNow);
            ApplyArmIK(_leftArm, transform.right, transform.forward, chestLow, chestHigh, _weaponMainBone, _weaponSlot, _cameraTransform, _knifeGripWeight, _isLegacyM4Fps && !isReloadingNow, akmSteadyGrip, akmReloadOrInspect, _akmBaseRend, _akmTriggerRend, _akmMagRend);
            if (_leftArm == null && (_weaponSlot == 5 || _weaponSlot == 6 || _weaponSlot == 7))
            {
                LowerLeftArmOutOfView();
            }
            ApplyArmIK(_rightArm, transform.right, transform.forward, chestLow, chestHigh, _weaponMainBone, _weaponSlot, _cameraTransform, _knifeGripWeight, _isLegacyM4Fps && !isReloadingNow, akmSteadyGrip, akmReloadOrInspect, _akmBaseRend, _akmTriggerRend, _akmMagRend);
        }

        private void LowerLeftArmOutOfView()
        {
            if (_soldadoRoot == null) return;
            Transform sLeftArm = _soldadoRoot.Find($"{_bonePrefix}Hips/{_bonePrefix}Spine/{_bonePrefix}Spine1/{_bonePrefix}Spine2/{_bonePrefix}LeftShoulder/{_bonePrefix}LeftArm");
            if (sLeftArm == null) return;
            Transform sLeftForeArm = sLeftArm.Find($"{_bonePrefix}LeftForeArm");
            if (sLeftForeArm == null) return;
            Transform sLeftHand = sLeftForeArm.Find($"{_bonePrefix}LeftHand");

            Vector3 desiredRestDir = (-transform.up * 0.92f - transform.right * 0.24f - transform.forward * 0.20f).normalized;
            Vector3 curUpperDir = (sLeftForeArm.position - sLeftArm.position).normalized;
            if (curUpperDir.sqrMagnitude > 1e-6f && desiredRestDir.sqrMagnitude > 1e-6f)
            {
                sLeftArm.rotation = Quaternion.FromToRotation(curUpperDir, desiredRestDir) * sLeftArm.rotation;
            }
            if (sLeftHand != null)
            {
                Vector3 curForeDir = (sLeftHand.position - sLeftForeArm.position).normalized;
                if (curForeDir.sqrMagnitude > 1e-6f)
                {
                    sLeftForeArm.rotation = Quaternion.FromToRotation(curForeDir, desiredRestDir) * sLeftForeArm.rotation;
                }
            }
        }

        private void UpdateKnifeGripWeight()
        {
            if (_weaponSlot != 3 || _weaponManager == null || _weaponManager.CurrentWeapon == null)
            {
                _knifeGripWeight = 1f;
                return;
            }

            Animator wAnim = _weaponManager.CurrentWeapon.weaponAnimator;
            float target = 1f;
            if (wAnim != null)
            {
                AnimatorStateInfo st = wAnim.GetCurrentAnimatorStateInfo(0);
                if (wAnim.IsInTransition(0))
                {
                    AnimatorStateInfo next = wAnim.GetNextAnimatorStateInfo(0);
                    float tr = wAnim.GetAnimatorTransitionInfo(0).normalizedTime;
                    if (st.IsName("Inspect") && !next.IsName("Inspect"))
                    {
                        target = tr;
                    }
                    else if (!st.IsName("Inspect") && next.IsName("Inspect"))
                    {
                        target = 1f - tr;
                    }
                    else if (next.IsName("Inspect"))
                    {
                        target = 0f;
                    }
                }
                else if (st.IsName("Inspect"))
                {
                    float nt = st.normalizedTime;
                    if (nt < 0.08f)
                    {
                        target = Mathf.InverseLerp(0.08f, 0f, nt);
                    }
                    else if (nt > 0.88f)
                    {
                        target = Mathf.InverseLerp(0.88f, 1f, nt);
                    }
                    else
                    {
                        target = 0f;
                    }
                }
            }

            _knifeGripWeight = Mathf.MoveTowards(_knifeGripWeight, target, Time.deltaTime * 10f);
        }

        private void EnsureWeaponWithinArmReach()
        {
            ArmChain reachChain = (_weaponSlot == 3 || _weaponSlot == 5 || _weaponSlot == 6 || _weaponSlot == 7) ? _rightArm : _leftArm;
            if (_weaponHolder == null || reachChain == null || reachChain.targetHand == null) return;

            float ab = Vector3.Distance(reachChain.upper.position, reachChain.lower.position);
            float bc = Vector3.Distance(reachChain.lower.position, reachChain.hand.position);
            float reachRatio = _weaponSlot == 2 ? 0.92f : 0.88f;
            float maxComfortReach = (ab + bc) * reachRatio;
            if (maxComfortReach <= 0.1f) return;

            float currentDist = Vector3.Distance(reachChain.upper.position, reachChain.targetHand.position);
            if (currentDist > maxComfortReach)
            {
                float pullBack = Mathf.Min(currentDist - maxComfortReach, 0.11f);
                if (_weaponSlot == 1)
                {
                    pullBack *= (1f - _rifleReloadLift);
                }
                Transform parent = _weaponHolder.parent;
                if (parent != null && pullBack > 1e-4f)
                {
                    Vector3 pullDirWorld = -transform.forward;
                    _weaponHolder.position += pullDirWorld * pullBack;
                }
            }
        }

        /// <summary>
        /// Alinea el torso superior (Spine/Spine1/Spine2) usando la linea real de los hombros (LeftArm -> RightArm)
        /// para centrar ambos hombros respecto a la camara, eliminar el ladeo lateral y evitar que el brazo izquierdo cruce el centro.
        /// </summary>
        private void AlignUpperTorsoToAim()
        {
            if (_spine2 == null) return;

            bool isCrouched = _soldierAnimator != null && _soldierAnimator.GetBool("IsCrouched");

            // 1. Alinear la linea real de los hombros (LeftArm -> RightArm) cerca de transform.right sin deformar el cuello del chaleco
            if (_leftArm != null && _rightArm != null)
            {
                Vector3 shoulderAxis = _rightArm.upper.position - _leftArm.upper.position;
                Vector3 shoulderXZ = new Vector3(shoulderAxis.x, 0f, shoulderAxis.z);
                if (shoulderXZ.sqrMagnitude > 1e-4f)
                {
                    Vector3 desiredRight = Quaternion.AngleAxis(8f, Vector3.up) * transform.right;
                    desiredRight.y = 0f;
                    float yawDelta = Vector3.SignedAngle(shoulderXZ.normalized, desiredRight.normalized, Vector3.up);
                    if (_spine != null) _spine.rotation = Quaternion.AngleAxis(yawDelta * 0.35f, Vector3.up) * _spine.rotation;
                    if (_spine1 != null) _spine1.rotation = Quaternion.AngleAxis(yawDelta * 0.65f, Vector3.up) * _spine1.rotation;
                    _spine2.rotation = Quaternion.AngleAxis(yawDelta, Vector3.up) * _spine2.rotation;
                }
            }

            // 2. Ajustar WeaponHolder: ligeramente mas abajo/cerca en vista normal para que el codo pueda doblarse por debajo de la camara,
            // y adelantado al mirar hacia abajo para que los brazos no atraviesen el pecho.
            if (_cameraTarget != null)
            {
                float pitch = _cameraTarget.localEulerAngles.x;
                if (pitch > 180f) pitch -= 360f;
                pitch = Mathf.Clamp(pitch, -65f, 85f);

                if (_weaponHolder != null)
                {
                    float downFactor = Mathf.Clamp01((pitch - 5f) / 70f);
                    float upFactor = Mathf.Clamp01((-pitch - 5f) / 60f);
                    float crouchZ = isCrouched ? (_weaponSlot == 2 ? -0.015f : -0.035f) : 0f;
                    float crouchY = isCrouched ? -0.015f : 0f;
                    // Base FPS ergonomica: ligeramente abajo (-0.035) y atras (-0.06) para dar angulo natural al codo izquierdo;
                    // al mirar arriba adelantamos y bajamos el arma para que el antebrazo y hombro queden despejados por debajo de la camara.
                    Vector3 baseOffset = new Vector3(0.015f, -0.035f + crouchY, -0.06f + crouchZ);
                    if (_weaponSlot == 1)
                    {
                        Animator wAnim = (_weaponManager != null && _weaponManager.CurrentWeapon != null)
                            ? _weaponManager.CurrentWeapon.weaponAnimator
                            : null;
                        bool reloading = false;
                        if (wAnim != null)
                        {
                            AnimatorStateInfo st = wAnim.GetCurrentAnimatorStateInfo(0);
                            reloading = st.IsName("Reload") || (wAnim.IsInTransition(0) && wAnim.GetNextAnimatorStateInfo(0).IsName("Reload"));
                        }
                        _rifleReloadLift = Mathf.MoveTowards(_rifleReloadLift, reloading ? 1f : 0f, Time.deltaTime * 6f);
                        float rifleZOffset = Mathf.Lerp(0.045f, -0.040f, _rifleReloadLift);
                        baseOffset += new Vector3(0f, 0.020f + 0.025f * _rifleReloadLift, rifleZOffset);
                    }
                    else if (_weaponSlot == 2)
                    {
                        // Pistola (Mark 23): adelantar suavemente respecto a la camara para que ambas manos se vean limpias sin cruzar el nearClipPlane ni subir las mangas
                        _rifleReloadLift = 0f;
                        baseOffset += new Vector3(-0.005f, 0.008f, 0.090f);
                    }
                    else if (_weaponSlot == 5 || _weaponSlot == 6 || _weaponSlot == 7)
                    {
                        _rifleReloadLift = 0f;
                        baseOffset += new Vector3(-0.015f, 0.032f, 0.075f);
                    }
                    else
                    {
                        _rifleReloadLift = 0f;
                    }
                    Vector3 pitchOffset = new Vector3(0f, -0.02f * downFactor - 0.05f * upFactor, 0.24f * downFactor + 0.06f * upFactor);
                    Vector3 fireKickOffset = Vector3.zero;
                    if ((_isAkmFps || _isL96Fps) && _weaponManager != null)
                    {
                        float dtShot = Time.time - _weaponManager.LastShotTime;
                        float kickDur = _isL96Fps ? 0.18f : 0.12f;
                        if (dtShot >= 0f && dtShot < kickDur)
                        {
                            float k = 1f - (dtShot / kickDur);
                            k *= k;
                            fireKickOffset = _isL96Fps
                                ? new Vector3(0f, 0.008f * k, -0.042f * k)
                                : new Vector3(0f, 0.004f * k, -0.026f * k);
                        }
                    }
                    float targetPull = 0f;
                    if (_cameraTransform != null)
                    {
                        float maxReach = _weaponSlot == 1 ? (_isL96Fps ? 1.06f : 0.92f) : (_weaponSlot == 2 ? 0.64f : 0.56f);
                        int hitCount = Physics.SphereCastNonAlloc(
                            _cameraTransform.position,
                            0.08f,
                            _cameraTransform.forward,
                            _wallCheckHits,
                            maxReach,
                            ~0,
                            QueryTriggerInteraction.Ignore);
                        float closestHit = maxReach;
                        for (int h = 0; h < hitCount; h++)
                        {
                            var col = _wallCheckHits[h].collider;
                            if (col == null || _wallCheckHits[h].distance <= 0.02f) continue;
                            if (col.transform.IsChildOf(transform)) continue;
                            if (col.GetComponentInParent<BotAgent>() != null ||
                                col.GetComponentInParent<NetworkPlayerAvatar>() != null ||
                                col.GetComponentInParent<DroppedWeaponPickup>() != null ||
                                col.GetComponentInParent<ThrownGrenade>() != null) continue;
                            if (_wallCheckHits[h].distance < closestHit) closestHit = _wallCheckHits[h].distance;
                        }
                        targetPull = Mathf.Clamp(maxReach - closestHit, 0f, 0.44f);
                    }
                    _wallPullBack = Mathf.MoveTowards(_wallPullBack, targetPull, Time.deltaTime * 4.8f);
                    float pullRatio = Mathf.Clamp01(_wallPullBack / 0.44f);
                    Vector3 wallPullOffset = new Vector3(-0.08f * pullRatio, -0.09f * pullRatio, -_wallPullBack);

                    _weaponHolder.localPosition = _defaultWeaponHolderLocalPos + baseOffset + pitchOffset + fireKickOffset + wallPullOffset;
                    _weaponHolder.localRotation = _defaultWeaponHolderLocalRot * Quaternion.Euler(18f * pullRatio, -28f * pullRatio, 8f * pullRatio);
                }

                float crouchPitchOffset = isCrouched ? 4f : 0f;
                float pitchGain = pitch >= 0f ? 0.14f : 0f;
                float effectivePitch = pitch * pitchGain + crouchPitchOffset;
                if (_spine1 != null)
                {
                    _spine1.rotation = Quaternion.AngleAxis(effectivePitch * 0.45f, transform.right) * _spine1.rotation;
                }
                _spine2.rotation = Quaternion.AngleAxis(effectivePitch * 0.55f, transform.right) * _spine2.rotation;
            }
        }

        /// <summary>
        /// Filtra la malla "Body" en memoria para conservar solo triangulos ligados a antebrazos y manos,
        /// evitando que la piel del cuello o pecho obstruya la vista al mirar hacia abajo.
        /// </summary>
        private void FilterSoldierBodyMeshToHandsOnly()
        {
            if (_soldadoRoot == null) return;

            bool isSwat = _bonePrefix == "swat:";
            var bodyTr = isSwat ? FindChildRecursive(_soldadoRoot, "Soldier_body") : _soldadoRoot.Find("Body");
            if (bodyTr == null) return;

            var smr = bodyTr.GetComponent<SkinnedMeshRenderer>();
            if (smr == null || smr.sharedMesh == null || !smr.sharedMesh.isReadable || _filteredRenderers.Contains(smr)) return;

            Mesh src = smr.sharedMesh;
            Transform[] bones = smr.bones;
            BoneWeight[] weights = src.boneWeights;
            if (bones == null || weights == null || weights.Length != src.vertexCount) return;

            bool[] allowedBone = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) continue;
                string n = bones[i].name;
                if (isSwat)
                {
                    // En SWAT, Soldier_body es todo el uniforme; solo quitamos cuello/cabeza para despejar la camara
                    allowedBone[i] = !(n.Contains("Neck") || n.Contains("Head"));
                }
                else
                {
                    allowedBone[i] = n.Contains("ForeArm") || n.Contains("Hand");
                }
            }

            bool[] vertexAllowed = new bool[src.vertexCount];
            for (int v = 0; v < weights.Length; v++)
            {
                BoneWeight bw = weights[v];
                if (isSwat)
                {
                    float neckHeadWeight = 0f;
                    if (bw.boneIndex0 >= 0 && bw.boneIndex0 < allowedBone.Length && !allowedBone[bw.boneIndex0]) neckHeadWeight += bw.weight0;
                    if (bw.boneIndex1 >= 0 && bw.boneIndex1 < allowedBone.Length && !allowedBone[bw.boneIndex1]) neckHeadWeight += bw.weight1;
                    if (bw.boneIndex2 >= 0 && bw.boneIndex2 < allowedBone.Length && !allowedBone[bw.boneIndex2]) neckHeadWeight += bw.weight2;
                    if (bw.boneIndex3 >= 0 && bw.boneIndex3 < allowedBone.Length && !allowedBone[bw.boneIndex3]) neckHeadWeight += bw.weight3;
                    vertexAllowed[v] = neckHeadWeight < 0.45f;
                }
                else
                {
                    float handWeight = 0f;
                    if (bw.boneIndex0 >= 0 && bw.boneIndex0 < allowedBone.Length && allowedBone[bw.boneIndex0]) handWeight += bw.weight0;
                    if (bw.boneIndex1 >= 0 && bw.boneIndex1 < allowedBone.Length && allowedBone[bw.boneIndex1]) handWeight += bw.weight1;
                    if (bw.boneIndex2 >= 0 && bw.boneIndex2 < allowedBone.Length && allowedBone[bw.boneIndex2]) handWeight += bw.weight2;
                    if (bw.boneIndex3 >= 0 && bw.boneIndex3 < allowedBone.Length && allowedBone[bw.boneIndex3]) handWeight += bw.weight3;
                    vertexAllowed[v] = handWeight >= 0.5f;
                }
            }

            Mesh filtered = Instantiate(src);
            filtered.name = src.name + "_FPSFiltered";
            for (int s = 0; s < src.subMeshCount; s++)
            {
                int[] tris = src.GetTriangles(s);
                List<int> kept = new List<int>(tris.Length);
                for (int t = 0; t < tris.Length; t += 3)
                {
                    int i0 = tris[t];
                    int i1 = tris[t + 1];
                    int i2 = tris[t + 2];
                    if (vertexAllowed[i0] && vertexAllowed[i1] && vertexAllowed[i2])
                    {
                        kept.Add(i0);
                        kept.Add(i1);
                        kept.Add(i2);
                    }
                }
                filtered.SetTriangles(kept, s);
            }

            filtered.RecalculateBounds();
            smr.sharedMesh = filtered;
            smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            smr.updateWhenOffscreen = true;
            smr.enabled = true;
            _filteredRenderers.Add(smr);
        }

        private void RefreshWeaponBindings()
        {
            if (_weaponManager == null) _weaponManager = GetComponent<WeaponManager>();
            _leftArm = null;
            _rightArm = null;
            _hiddenViewmodelRenderers.Clear();
            _currentWeaponObj = (_weaponManager != null && _weaponManager.CurrentWeapon != null)
                ? _weaponManager.CurrentWeapon.weaponObject
                : null;

            if (_weaponHolder == null && _currentWeaponObj != null && _currentWeaponObj.transform.parent != null)
            {
                _weaponHolder = _currentWeaponObj.transform.parent;
                _defaultWeaponHolderLocalPos = _weaponHolder.localPosition;
                _defaultWeaponHolderLocalRot = _weaponHolder.localRotation;
            }

            if (_soldadoRoot == null || _currentWeaponObj == null) return;

            foreach (var smr in _currentWeaponObj.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string n = smr.name.ToLower();
                bool looksLikeGunPart = n.Contains("akm") || n.Contains("m16") || n.Contains("remington") || n.Contains("shotgun") ||
                    n.Contains("l96") || n.Contains("scope") || n.Contains("mac") || n.Contains("suppressor") ||
                    n.Contains("mag") || n.Contains("bullet") || n.Contains("gun") || n.Contains("rifle") ||
                    n.Contains("body") || n.Contains("furniture") || n.Contains("mark23") || n.Contains("m4") ||
                    n.Contains("slide") || n.Contains("barrel") || n.Contains("trigger") || n.Contains("receiver");
                bool isViewmodelArmsMesh = !looksLikeGunPart &&
                    (n.Contains("hand") || n.Contains("arm") || n.Contains("sleeve") || n.Contains("glove") || n.Contains("eyelash") || (smr.bones != null && smr.bones.Length >= 20));
                if (isViewmodelArmsMesh)
                {
                    smr.enabled = false;
                    _hiddenViewmodelRenderers.Add(smr);
                }
            }

            _weaponSlot = (_weaponManager == null || _weaponManager.CurrentWeapon == null)
                ? 1
                : _weaponManager.CurrentWeapon.slotNumber;
            _isLegacyM4Fps = _currentWeaponObj != null && _currentWeaponObj.name == "M4_FPS";
            _isAkmFps = _currentWeaponObj != null &&
                (_currentWeaponObj.name.StartsWith("AK-47", System.StringComparison.OrdinalIgnoreCase) ||
                 _currentWeaponObj.name.StartsWith("AKM", System.StringComparison.OrdinalIgnoreCase));
            _isL96Fps = _currentWeaponObj != null &&
                _currentWeaponObj.name.StartsWith("L96", System.StringComparison.OrdinalIgnoreCase);
            var akmBaseT = _isAkmFps ? FindChildRecursive(_currentWeaponObj.transform, "akm_base") : null;
            var akmTrigT = _isAkmFps ? FindChildRecursive(_currentWeaponObj.transform, "akm_trigger") : null;
            var akmMagT = _isAkmFps ? FindChildRecursive(_currentWeaponObj.transform, "akm_magazine") : null;
            _akmBaseRend = akmBaseT != null ? akmBaseT.GetComponent<Renderer>() : null;
            _akmTriggerRend = akmTrigT != null ? akmTrigT.GetComponent<Renderer>() : null;
            _akmMagRend = akmMagT != null ? akmMagT.GetComponent<Renderer>() : null;

            _leftArm = BuildArmChain(true);
            _rightArm = BuildArmChain(false);
            _weaponMainBone = FindChildRecursive(_currentWeaponObj.transform, "Main_j")
                ?? FindChildRecursive(_currentWeaponObj.transform, "main_j")
                ?? FindChildRecursive(_currentWeaponObj.transform, "akm_base")
                ?? FindChildRecursive(_currentWeaponObj.transform, "Navaja")
                ?? FindChildRecursive(_currentWeaponObj.transform, "C4_Main")
                ?? FindChildRecursive(_currentWeaponObj.transform, "Grenade_Main");
        }

        private ArmChain BuildArmChain(bool isLeft)
        {
            string side = isLeft ? "Left" : "Right";
            string sShoulderPath = $"{_bonePrefix}Hips/{_bonePrefix}Spine/{_bonePrefix}Spine1/{_bonePrefix}Spine2/{_bonePrefix}{side}Shoulder";

            Transform sShoulder = _soldadoRoot.Find(sShoulderPath);
            Transform sUpper = sShoulder != null ? sShoulder.Find($"{_bonePrefix}{side}Arm") : null;
            if (sUpper == null) return null;
            Transform sLower = sUpper.Find($"{_bonePrefix}{side}ForeArm");
            Transform sHand = sLower != null ? sLower.Find($"{_bonePrefix}{side}Hand") : null;
            if (sLower == null || sHand == null) return null;

            if (_weaponSlot == 4 || _weaponSlot == 5 || _weaponSlot == 6 || _weaponSlot == 7)
            {
                bool isGrenadeSlot = (_weaponSlot == 5 || _weaponSlot == 6 || _weaponSlot == 7);
                if (isGrenadeSlot && isLeft) return null; // La granada se sostiene solo con la mano derecha
                Transform c4Main = FindChildRecursive(_currentWeaponObj.transform, isGrenadeSlot ? "Grenade_Main" : "C4_Main");
                Transform c4Hand = FindChildRecursive(_currentWeaponObj.transform, isGrenadeSlot
                    ? "Grenade_RightHand"
                    : (isLeft ? "C4_LeftHand" : "C4_RightHand"));
                if (c4Main == null || c4Hand == null) return null;

                var c4Chain = new ArmChain
                {
                    isLeft = isLeft,
                    shoulder = sShoulder,
                    upper = sUpper,
                    lower = sLower,
                    hand = sHand,
                    targetUpper = c4Main,
                    targetLower = c4Main,
                    targetHand = c4Hand,
                    sIdx1 = FindChildRecursive(sHand, $"{_bonePrefix}{side}HandIndex1"),
                    sPnk1 = FindChildRecursive(sHand, $"{_bonePrefix}{side}HandPinky1"),
                    sMid1 = FindChildRecursive(sHand, $"{_bonePrefix}{side}HandMiddle1")
                };

                if (TryComputeHandFrame(sHand, $"{_bonePrefix}{side}Hand", string.Empty, out Quaternion sC4Frame))
                {
                    c4Chain.soldierHandLocalFrame = Quaternion.Inverse(sHand.rotation) * sC4Frame;
                    c4Chain.hasHandFrame = true;
                }

                string[] c4Fingers = { "Index", "Middle", "Ring", "Pinky", "Thumb" };
                foreach (string fname in c4Fingers)
                {
                    for (int seg = 1; seg <= 3; seg++)
                    {
                        string sBoneName = $"{_bonePrefix}{side}Hand{fname}{seg}";
                        string sNextName = seg < 3 ? $"{_bonePrefix}{side}Hand{fname}{seg + 1}" : $"{_bonePrefix}{side}Hand{fname}4";
                        Transform sb = FindChildRecursive(sHand, sBoneName);
                        Transform sc = sb != null ? FindChildRecursive(sb, sNextName) : null;
                        if (sb != null && sc != null)
                        {
                            c4Chain.fingers.Add(new FingerPair
                            {
                                soldierBone = sb,
                                soldierChild = sc,
                                weaponBone = null,
                                weaponChild = null,
                                segment = seg,
                                isThumb = (fname == "Thumb"),
                                isIndex = (fname == "Index")
                            });
                        }
                    }
                }
                return c4Chain;
            }

            Transform wUpper = FindArmBoneFlexible(_currentWeaponObj.transform, isLeft, "arm");
            Transform wLower = wUpper != null
                ? FindArmBoneFlexible(wUpper, isLeft, "forearm")
                : FindArmBoneFlexible(_currentWeaponObj.transform, isLeft, "forearm");
            Transform wHand = wLower != null
                ? FindArmBoneFlexible(wLower, isLeft, "hand")
                : null;
            if (wHand == null)
            {
                wHand = FindArmBoneFlexible(_currentWeaponObj.transform, isLeft, "hand");
            }

            if (sLower == null || sHand == null || wUpper == null || wLower == null || wHand == null)
                return null;

            string wFingerPrefix;
            string wFingerSuffix;
            if (wHand.name.StartsWith("L_", System.StringComparison.OrdinalIgnoreCase) ||
                wHand.name.StartsWith("R_", System.StringComparison.OrdinalIgnoreCase))
            {
                wFingerPrefix = isLeft ? "L_" : "R_";
                wFingerSuffix = string.Empty;
            }
            else
            {
                wFingerPrefix = wHand.name.StartsWith("mixamorig:") ? $"mixamorig:{side}Hand" : $"{side}Hand";
                wFingerSuffix = (!wHand.name.StartsWith("mixamorig:") && wHand.name.EndsWith("1")) ? "_1" : string.Empty;
            }

            var chain = new ArmChain
            {
                isLeft = isLeft,
                shoulder = sShoulder,
                upper = sUpper,
                lower = sLower,
                hand = sHand,
                targetUpper = wUpper,
                targetLower = wLower,
                targetHand = wHand,
                sIdx1 = FindChildRecursive(sHand, $"{_bonePrefix}{side}HandIndex1"),
                sPnk1 = FindChildRecursive(sHand, $"{_bonePrefix}{side}HandPinky1"),
                sMid1 = FindChildRecursive(sHand, $"{_bonePrefix}{side}HandMiddle1"),
                wMid1 = FindChildRecursive(wHand, $"{wFingerPrefix}Middle1{wFingerSuffix}")
                    ?? FindChildRecursive(wHand, $"{wFingerPrefix}middle1{wFingerSuffix}")
            };

            if (TryComputeHandFrame(sHand, $"{_bonePrefix}{side}Hand", string.Empty, out Quaternion sWorldFrame) &&
                TryComputeHandFrame(wHand, wFingerPrefix, wFingerSuffix, out Quaternion wWorldFrame))
            {
                chain.soldierHandLocalFrame = Quaternion.Inverse(sHand.rotation) * sWorldFrame;
                chain.weaponHandLocalFrame = Quaternion.Inverse(wHand.rotation) * wWorldFrame;
                chain.hasHandFrame = true;
            }

            string[] fingerNames = { "Index", "Middle", "Ring", "Pinky", "Thumb" };
            for (int fIdx = 0; fIdx < fingerNames.Length; fIdx++)
            {
                string fname = fingerNames[fIdx];
                string wFname = fname;
                if (wFingerPrefix == "L_" || wFingerPrefix == "R_")
                {
                    if (fname == "Index" && FindChildRecursive(wHand, $"{wFingerPrefix}Index1") == null &&
                        FindChildRecursive(wHand, $"{wFingerPrefix}point1") != null)
                    {
                        wFname = "point";
                    }
                    else if (fname == "Pinky" && FindChildRecursive(wHand, $"{wFingerPrefix}Pinky1") == null &&
                        FindChildRecursive(wHand, $"{wFingerPrefix}pink1") != null)
                    {
                        wFname = "pink";
                    }
                }
                for (int seg = 1; seg <= 3; seg++)
                {
                    string sBoneName = $"{_bonePrefix}{side}Hand{fname}{seg}";
                    string sNextName = seg < 3 ? $"{_bonePrefix}{side}Hand{fname}{seg + 1}" : $"{_bonePrefix}{side}Hand{fname}4";
                    string wBoneName = $"{wFingerPrefix}{wFname}{seg}{wFingerSuffix}";
                    string wNextName = $"{wFingerPrefix}{wFname}{seg + 1}{wFingerSuffix}";

                    Transform sb = FindChildRecursive(sHand, sBoneName);
                    Transform sc = sb != null ? FindChildRecursive(sb, sNextName) : null;
                    Transform wb = FindChildRecursive(wHand, wBoneName, ignoreCase: true);
                    Transform wc = null;
                    if (wb != null)
                    {
                        wc = FindChildRecursive(wb, wNextName, ignoreCase: true);
                        if (wc == null && seg == 3)
                        {
                            // Rigs exportados de Blender (ej. mariposa.fbx) nombran la punta distal como *3_end en vez de *4
                            wc = FindChildRecursive(wb, $"{wFingerPrefix}{wFname}3_end{wFingerSuffix}", ignoreCase: true)
                                ?? (wb.childCount > 0 ? wb.GetChild(0) : null);
                        }
                    }

                    if (sb != null && sc != null && wb != null && (wc != null || seg == 3))
                    {
                        chain.fingers.Add(new FingerPair
                        {
                            soldierBone = sb,
                            soldierChild = sc,
                            weaponBone = wb,
                            weaponChild = wc,
                            segment = seg,
                            fingerOrder = fIdx,
                            isThumb = (fname == "Thumb"),
                            isIndex = (fname == "Index")
                        });
                    }
                }
            }

            return chain;
        }

        private static Transform FindArmBoneFlexible(Transform root, bool isLeft, string part)
        {
            if (root == null) return null;
            string sideFull = isLeft ? "left" : "right";
            string sideShort = isLeft ? "_l" : "_r";
            string sidePrefix = isLeft ? "l_" : "r_";
            string sideSpace = isLeft ? " l " : " r ";

            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                string n = all[i].name.ToLowerInvariant();
                if (n.Contains("index") || n.Contains("middle") || n.Contains("ring") || n.Contains("pinky") || n.Contains("thumb") || n.Contains("ik"))
                {
                    continue;
                }
                bool isSide = n.Contains(sideFull) || n.EndsWith(sideShort) || n.StartsWith(sidePrefix) || n.Contains(sideSpace) ||
                    n.Contains($".{(isLeft ? "l" : "r")}");
                if (!isSide) continue;

                if (part == "arm" && (n.Contains("upperarm") || (n.Contains("arm") && !n.Contains("forearm") && !n.Contains("lowerarm"))))
                {
                    return all[i];
                }
                if (part == "forearm" && (n.Contains("forearm") || n.Contains("lowerarm") || n.Contains("elbow")))
                {
                    return all[i];
                }
                if (part == "hand" && (n.Contains("hand") || n.Contains("wrist")))
                {
                    return all[i];
                }
            }
            return null;
        }

        private static bool TryComputeHandFrame(Transform hand, string prefix, string suffix, out Quaternion frame)
        {
            Transform mid = FindChildRecursive(hand, prefix + "Middle1" + suffix)
                ?? FindChildRecursive(hand, prefix + "middle1" + suffix);
            Transform idx = FindChildRecursive(hand, prefix + "Index1" + suffix)
                ?? FindChildRecursive(hand, prefix + "point1" + suffix);
            Transform pnk = FindChildRecursive(hand, prefix + "Pinky1" + suffix)
                ?? FindChildRecursive(hand, prefix + "pinky1" + suffix)
                ?? FindChildRecursive(hand, prefix + "pink1" + suffix);

            if (mid == null || idx == null || pnk == null)
            {
                frame = Quaternion.identity;
                return false;
            }

            Vector3 fwd = (mid.position - hand.position).normalized;
            Vector3 across = (idx.position - pnk.position).normalized;
            Vector3 up = Vector3.Cross(fwd, across).normalized;
            if (fwd.sqrMagnitude < 1e-6f || up.sqrMagnitude < 1e-6f)
            {
                frame = Quaternion.identity;
                return false;
            }

            frame = Quaternion.LookRotation(fwd, up);
            return true;
        }

        private static Vector3 GetRendererLocalCenterWorld(Renderer rend)
        {
            if (rend == null) return Vector3.zero;
            var mf = rend.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                return rend.transform.TransformPoint(mf.sharedMesh.bounds.center);
            }
            return rend.bounds.center;
        }

        private static Vector3 ComputeAkmHandguardCenter(Transform weaponMain, Vector3 gunRight, Vector3 gunUp, Vector3 gunFwd, Renderer baseRend, Renderer trigRend, Renderer magRend)
        {
            Vector3 refOrigin = weaponMain.position;
            Vector3 baseCenter = baseRend != null ? GetRendererLocalCenterWorld(baseRend) : refOrigin;
            Vector3 magCenter = magRend != null ? GetRendererLocalCenterWorld(magRend) : (baseCenter + gunFwd * 0.03f);
            Vector3 trigCenter = trigRend != null ? GetRendererLocalCenterWorld(trigRend) : (magCenter - gunFwd * 0.14f);

            // Eje lateral (X) y vertical (Y) tomados del centro real del cuerpo/guardamanos (akm_base),
            // y profundidad (Z) justo delante del cargador sobre la madera inferior del AKM.
            float xCenter = Vector3.Dot(baseCenter - refOrigin, gunRight);
            float yCenter = Vector3.Dot(baseCenter - refOrigin, gunUp) - 0.018f;
            float zHandguard = Mathf.Max(Vector3.Dot(magCenter - refOrigin, gunFwd) + 0.095f,
                                         Vector3.Dot(trigCenter - refOrigin, gunFwd) + 0.22f);
            return refOrigin + gunRight * xCenter + gunUp * yCenter + gunFwd * zHandguard;
        }

        private static void ApplyArmIK(ArmChain chain, Vector3 playerRight, Vector3 playerForward, Vector3 chestLow, Vector3 chestHigh, Transform weaponMain, int weaponSlot, Transform camTransform, float knifeGripWeight, bool isLegacyM4Fps, bool akmSteadyGrip, bool akmReloadOrInspect, Renderer akmBaseRend, Renderer akmTrigRend, Renderer akmMagRend)
        {
            if (chain == null || chain.targetHand == null) return;

            Vector3 aPos = chain.upper.position;
            Vector3 bPos = chain.lower.position;
            Vector3 cPos = chain.hand.position;

            float abLen = Vector3.Distance(aPos, bPos);
            float bcLen = Vector3.Distance(bPos, cPos);
            if (abLen < 1e-4f || bcLen < 1e-4f) return;

            bool isRifle = (weaponSlot == 1);
            bool isPistol = (weaponSlot == 2);
            bool isC4 = (weaponSlot == 4 && weaponMain != null);
            bool isGrenade = ((weaponSlot == 5 || weaponSlot == 6 || weaponSlot == 7) && weaponMain != null);

            Vector3 targetPos = chain.targetHand.position;
            bool leftHandHoldingHandguard = false;
            Vector3 akmGunFwd = Vector3.forward, akmGunUp = Vector3.up, akmGunRight = Vector3.right;
            bool useAkmCustomGrip = isRifle && akmSteadyGrip && weaponMain != null;
            bool isAkmReloadOrInspect = isRifle && akmReloadOrInspect && weaponMain != null;

            if (useAkmCustomGrip || isAkmReloadOrInspect)
            {
                // En akm_base: forward = cañón, up = alza superior (opuesto al cargador)
                akmGunFwd = weaponMain.forward.normalized;
                akmGunUp = weaponMain.up.normalized;
                akmGunRight = Vector3.Cross(akmGunUp, akmGunFwd).normalized;

                if (chain.isLeft)
                {
                    if (useAkmCustomGrip)
                    {
                        Vector3 hgCenter = ComputeAkmHandguardCenter(weaponMain, akmGunRight, akmGunUp, akmGunFwd, akmBaseRend, akmTrigRend, akmMagRend);
                        targetPos = hgCenter - akmGunRight * 0.042f - akmGunUp * 0.036f - akmGunFwd * 0.018f;
                        leftHandHoldingHandguard = true;
                    }
                    else
                    {
                        // Durante recarga del AK-47: respetar L_wrist (cargador/cerrojo) con leve holgura lateral para no hundirse en la madera/cargador
                        targetPos = chain.targetHand.position - akmGunRight * 0.008f - akmGunUp * 0.010f;
                    }
                }
                else
                {
                    // Mano derecha: mantener el desplazamiento exterior en reposo y recarga para que nunca traspase el cuerpo/culata del AK-47
                    float rOut = isAkmReloadOrInspect ? 0.038f : 0.032f;
                    targetPos = chain.targetHand.position + akmGunRight * rOut - akmGunFwd * 0.028f - akmGunUp * 0.014f;
                }
            }
            else if (weaponMain != null)
            {
                if (isRifle)
                {
                    if (chain.isLeft)
                    {
                        Vector3 wristLocal = weaponMain.InverseTransformPoint(chain.targetHand.position);
                        leftHandHoldingHandguard = wristLocal.z >= 0.02f && wristLocal.z <= 0.36f &&
                                                   Mathf.Abs(wristLocal.x) <= 0.15f && wristLocal.y >= -0.15f;
                        if (leftHandHoldingHandguard)
                        {
                            // Colocar la palma izquierda pegada al costado inferior-izquierdo del guardamanos
                            // para que el talon de la mano y los nudillos toquen el arma sin hueco de aire y sin atravesar.
                            Vector3 palmLocal = wristLocal;
                            palmLocal.x = Mathf.Clamp(palmLocal.x, -0.072f, -0.056f);
                            palmLocal.y = Mathf.Clamp(palmLocal.y, -0.045f, -0.030f);
                            targetPos = weaponMain.TransformPoint(palmLocal);
                        }
                        else
                        {
                            targetPos += -weaponMain.up * 0.016f - weaponMain.right * 0.010f;
                        }
                    }
                    else
                    {
                        // Colocar la palma derecha ligeramente afuera (+X), atras y abajo en el grip para que rodee la empuñadura sin hundirse
                        targetPos += weaponMain.right * 0.006f - weaponMain.forward * 0.012f - weaponMain.up * 0.008f;
                    }
                }
                else if (isPistol)
                {
                    // Pistola (Mark23): compensacion por el mayor grosor de la palma del soldado para evitar roces con corredera, seguro y guardamonte
                    if (chain.isLeft)
                    {
                        targetPos += -weaponMain.right * 0.015f - weaponMain.up * 0.011f;
                    }
                    else
                    {
                        targetPos += weaponMain.right * 0.009f - weaponMain.forward * 0.012f - weaponMain.up * 0.004f;
                    }
                }
                else if (weaponSlot == 3 && !chain.isLeft && chain.sMid1 != null && chain.wMid1 != null)
                {
                    // Compensa diferencia de longitud y grosor de palma entre el rig de mariposa.fbx y SOLDADO:
                    // durante agarre normal (Idle/Draw/Slash/Stab), desplazamos la mano hacia atras (-palmUp) y muñeca (-palmFwd)
                    // para sentar los mangos dentro del hueco palma-dedos; durante Inspect (H), knifeGripWeight baja a 0.
                    float sPalmLen = Vector3.Distance(chain.hand.position, chain.sMid1.position);
                    float wPalmLen = Vector3.Distance(chain.targetHand.position, chain.wMid1.position);
                    float palmDiff = Mathf.Clamp(sPalmLen - wPalmLen, 0f, 0.045f);
                    Quaternion wPalmFrame = chain.hasHandFrame
                        ? chain.targetHand.rotation * chain.weaponHandLocalFrame
                        : chain.targetHand.rotation;
                    Vector3 wPalmFwd = chain.hasHandFrame
                        ? (wPalmFrame * Vector3.forward).normalized
                        : (chain.wMid1.position - chain.targetHand.position).normalized;
                    if (wPalmFwd.sqrMagnitude > 1e-5f)
                    {
                        targetPos -= wPalmFwd * (palmDiff + 0.012f * knifeGripWeight);
                    }
                    if (chain.hasHandFrame && knifeGripWeight > 0.001f)
                    {
                        Vector3 wPalmOut = (wPalmFrame * Vector3.up).normalized;
                        targetPos -= wPalmOut * (0.014f * knifeGripWeight);
                    }
                }
                else if (isC4)
                {
                    Vector3 c4Inward = chain.isLeft ? weaponMain.right : -weaponMain.right;
                    targetPos -= c4Inward * 0.014f;
                }
                else if (isGrenade)
                {
                    if (!chain.isLeft)
                    {
                        targetPos += weaponMain.right * 0.004f - weaponMain.up * 0.004f;
                    }
                    else
                    {
                        targetPos -= weaponMain.right * 0.006f + weaponMain.up * 0.004f;
                    }
                }
            }

            // Si el objetivo queda cerca o mas alla del alcance del brazo, adelantamos la clavicula (shoulder) para que nunca quede corto
            if (chain.shoulder != null)
            {
                float ab = Vector3.Distance(chain.upper.position, chain.lower.position);
                float bc = Vector3.Distance(chain.lower.position, chain.hand.position);
                float reachLimit = (ab + bc) * 0.86f;
                float distFromShoulder = Vector3.Distance(chain.upper.position, targetPos);
                if (distFromShoulder > reachLimit)
                {
                    Vector3 curShoulderDir = (chain.upper.position - chain.shoulder.position).normalized;
                    Vector3 desiredShoulderDir = (targetPos - chain.shoulder.position).normalized;
                    if (curShoulderDir.sqrMagnitude > 1e-6f && desiredShoulderDir.sqrMagnitude > 1e-6f)
                    {
                        Quaternion pull = Quaternion.FromToRotation(curShoulderDir, desiredShoulderDir);
                        float t = Mathf.Clamp01((distFromShoulder - reachLimit) / 0.14f);
                        chain.shoulder.rotation = Quaternion.Slerp(Quaternion.identity, pull, t) * chain.shoulder.rotation;
                        aPos = chain.upper.position;
                        bPos = chain.lower.position;
                        cPos = chain.hand.position;
                    }
                }
            }

            // Polo del codo abajo (en mundo y respecto a la camara) y afuera para que el brazo nunca cruce frente a la camara al mirar arriba
            Vector3 sideSign = (chain.isLeft ? -1f : 1f) * (camTransform != null ? camTransform.right : playerRight);
            Vector3 camDown = camTransform != null ? -camTransform.up : Vector3.down;
            Vector3 poleHintDir = (Vector3.down * 0.35f + camDown * 0.55f + sideSign * 0.55f).normalized;
            Vector3 polePos = (aPos + targetPos) * 0.5f + poleHintDir * 0.65f;

            Vector3 ac = targetPos - aPos;
            float acLen = ac.magnitude;
            float maxReach = (abLen + bcLen) * 0.995f;
            float minReach = Mathf.Abs(abLen - bcLen) + 0.01f;
            if (acLen > maxReach && acLen > 1e-5f)
            {
                ac = ac * (maxReach / acLen);
                acLen = maxReach;
            }
            else if (acLen < minReach && acLen > 1e-5f)
            {
                ac = ac * (minReach / acLen);
                acLen = minReach;
            }
            else if (acLen <= 1e-5f)
            {
                return;
            }

            // Ley de cosenos para el angulo en el hombro
            float cosAngleA = Mathf.Clamp((abLen * abLen + acLen * acLen - bcLen * bcLen) / (2f * abLen * acLen), -1f, 1f);
            float angleA = Mathf.Acos(cosAngleA);

            Vector3 dirAC = ac / acLen;
            Vector3 poleDir = polePos - aPos;
            Vector3 bendNormal = Vector3.Cross(dirAC, poleDir - Vector3.Dot(poleDir, dirAC) * dirAC);
            if (bendNormal.sqrMagnitude < 1e-6f)
            {
                bendNormal = Vector3.Cross(dirAC, Vector3.up);
                if (bendNormal.sqrMagnitude < 1e-6f) bendNormal = Vector3.right;
            }
            bendNormal.Normalize();

            Vector3 perpInPlane = Vector3.Cross(bendNormal, dirAC).normalized;
            if (Vector3.Dot(perpInPlane, poleDir) < 0f)
            {
                perpInPlane = -perpInPlane;
            }

            Vector3 newBPos = aPos + (dirAC * Mathf.Cos(angleA) + perpInPlane * Mathf.Sin(angleA)) * abLen;

            // Repulsion de colision con el torso y despeje de camara manteniendo el codo en el circulo exacto del Two-Bone IK
            // (asi la distancia codo->muñeca siempre es exactamente bcLen y las manos nunca se sueltan del arma).
            Vector3 seg = chestHigh - chestLow;
            float segLenSq = seg.sqrMagnitude;
            float tProj = segLenSq > 1e-6f ? Mathf.Clamp01(Vector3.Dot(newBPos - chestLow, seg) / segLenSq) : 0.5f;
            Vector3 closestOnChest = chestLow + seg * tProj;
            Vector3 fromChest = newBPos - closestOnChest;
            float chestRadius = 0.21f;
            if (fromChest.magnitude < chestRadius)
            {
                Vector3 pushDir = fromChest.sqrMagnitude > 1e-5f
                    ? fromChest.normalized
                    : ((chain.isLeft ? -playerRight : playerRight) + playerForward * 0.5f).normalized;
                Vector3 desiredB = closestOnChest + pushDir * chestRadius;
                Vector3 radialPerp = Vector3.ProjectOnPlane(desiredB - aPos, dirAC);
                if (radialPerp.sqrMagnitude > 1e-6f)
                {
                    newBPos = aPos + (dirAC * Mathf.Cos(angleA) + radialPerp.normalized * Mathf.Sin(angleA)) * abLen;
                }
            }

            if (camTransform != null)
            {
                Vector3 camRel = camTransform.InverseTransformPoint(newBPos);
                float clearWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.24f, -0.14f, camRel.y))
                                  * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.24f, -0.12f, camRel.z))
                                  * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.28f, 0.16f, Mathf.Abs(camRel.x)));
                if (clearWeight > 0.001f)
                {
                    Vector3 clearDir = (camDown * 0.80f + sideSign * 0.60f).normalized;
                    Vector3 desiredB = newBPos + clearDir * (0.25f * clearWeight);
                    Vector3 radialPerp = Vector3.ProjectOnPlane(desiredB - aPos, dirAC);
                    if (radialPerp.sqrMagnitude > 1e-6f)
                    {
                        newBPos = aPos + (dirAC * Mathf.Cos(angleA) + radialPerp.normalized * Mathf.Sin(angleA)) * abLen;
                    }
                }
            }

            // Rotar upper arm hacia newBPos
            Vector3 curUpperDir = (chain.lower.position - chain.upper.position).normalized;
            Vector3 desiredUpperDir = (newBPos - chain.upper.position).normalized;
            if (curUpperDir.sqrMagnitude > 1e-6f && desiredUpperDir.sqrMagnitude > 1e-6f)
            {
                chain.upper.rotation = Quaternion.FromToRotation(curUpperDir, desiredUpperDir) * chain.upper.rotation;
            }

            // Rotar forearm hacia targetPos
            Vector3 curLowerDir = (chain.hand.position - chain.lower.position).normalized;
            Vector3 desiredLowerDir = (targetPos - chain.lower.position).normalized;
            if (curLowerDir.sqrMagnitude > 1e-6f && desiredLowerDir.sqrMagnitude > 1e-6f)
            {
                chain.lower.rotation = Quaternion.FromToRotation(curLowerDir, desiredLowerDir) * chain.lower.rotation;
            }

            // Orientar mano del soldado igual que la mano del viewmodel (o sujecion lateral a dos manos para C4)
            Quaternion desiredHandRot = chain.hasHandFrame
                ? chain.targetHand.rotation * chain.weaponHandLocalFrame * Quaternion.Inverse(chain.soldierHandLocalFrame)
                : chain.targetHand.rotation;
            if (useAkmCustomGrip && chain.hasHandFrame && chain.isLeft)
            {
                // LeftHand frame: palma horizontal debajo del guardamanos mirando hacia arriba-derecha (+gunUp + gunRight)
                Vector3 gFwd = (akmGunRight * 0.78f + akmGunUp * 0.14f + akmGunFwd * 0.60f).normalized;
                Vector3 gDorsum = (-akmGunUp * 0.90f - akmGunRight * 0.44f);
                Vector3 gUp = Vector3.ProjectOnPlane(gDorsum, gFwd).normalized;
                desiredHandRot = Quaternion.LookRotation(gFwd, gUp) * Quaternion.Inverse(chain.soldierHandLocalFrame);
            }
            else if (isC4 && chain.hasHandFrame)
            {
                Vector3 gripInward = chain.isLeft ? weaponMain.right : -weaponMain.right;
                Vector3 gripFwd = (-weaponMain.up * 0.94f + weaponMain.forward * 0.34f).normalized;
                Vector3 frameUp = chain.isLeft ? -gripInward : gripInward;
                desiredHandRot = Quaternion.LookRotation(gripFwd, frameUp) * Quaternion.Inverse(chain.soldierHandLocalFrame);
            }
            else if (isGrenade && chain.hasHandFrame)
            {
                if (!chain.isLeft)
                {
                    Vector3 gripInward = -weaponMain.right;
                    Vector3 gripFwd = (weaponMain.forward * 0.45f + weaponMain.up * 0.89f).normalized;
                    desiredHandRot = Quaternion.LookRotation(gripFwd, gripInward) * Quaternion.Inverse(chain.soldierHandLocalFrame);
                }
                else
                {
                    Vector3 gripInward = weaponMain.right;
                    Vector3 gripFwd = (weaponMain.forward * 0.60f + weaponMain.up * 0.80f).normalized;
                    desiredHandRot = Quaternion.LookRotation(gripFwd, -gripInward) * Quaternion.Inverse(chain.soldierHandLocalFrame);
                }
            }
            else if (weaponSlot == 3 && !chain.isLeft && chain.hasHandFrame && knifeGripWeight > 0.001f)
            {
                Vector3 gripAxis = (chain.targetHand.rotation * chain.weaponHandLocalFrame * Vector3.forward).normalized;
                desiredHandRot = Quaternion.AngleAxis(-5f * knifeGripWeight, gripAxis) * desiredHandRot;
            }
            chain.hand.rotation = desiredHandRot;

            // Suavizar el twist (giro axial) del antebrazo hacia la orientacion de la muñeca para evitar arrugas en la manga
            if (desiredLowerDir.sqrMagnitude > 1e-6f)
            {
                Vector3 foreAxis = desiredLowerDir;
                Vector3 lowerPerp = Vector3.ProjectOnPlane(chain.lower.up, foreAxis);
                Vector3 handPerp = Vector3.ProjectOnPlane(chain.hand.up, foreAxis);
                if (lowerPerp.sqrMagnitude > 1e-5f && handPerp.sqrMagnitude > 1e-5f)
                {
                    float twistAngle = Vector3.SignedAngle(lowerPerp.normalized, handPerp.normalized, foreAxis);
                    float safeTwist = Mathf.Clamp(twistAngle * 0.65f, -55f, 55f);
                    chain.lower.rotation = Quaternion.AngleAxis(safeTwist, foreAxis) * chain.lower.rotation;
                    chain.hand.rotation = desiredHandRot;
                }
            }

            // Alinear cada falange de los dedos en orden jerarquico (1 -> 2 -> 3)
            Vector3 handFwd = Vector3.zero;
            Vector3 handAcross = Vector3.zero;
            Vector3 curlAxis = Vector3.zero;
            Vector3 handPalmDir = Vector3.zero;
            if (chain.sIdx1 != null && chain.sPnk1 != null && chain.sMid1 != null)
            {
                handFwd = (chain.sMid1.position - chain.hand.position).normalized;
                handAcross = (chain.sIdx1.position - chain.sPnk1.position).normalized;
                // En Mixamo LeftHand, Cross(handFwd, handAcross) apunta al dorso; en RightHand apunta a la palma.
                curlAxis = chain.isLeft ? handAcross : -handAcross;
                handPalmDir = (chain.isLeft ? -1f : 1f) * Vector3.Cross(handFwd, handAcross).normalized;
            }

            for (int i = 0; i < chain.fingers.Count; i++)
            {
                var fp = chain.fingers[i];
                if ((isC4 || isGrenade) && chain.hasHandFrame)
                {
                    if (isC4)
                    {
                        AlignC4Finger(fp, chain);
                        ProjectPhalanxOutsideC4(fp, chain.isLeft, weaponMain);
                    }
                    else
                    {
                        AlignGrenadeFinger(fp, chain);
                    }
                    continue;
                }
                if (useAkmCustomGrip)
                {
                    AlignAkmIdleGripFinger(fp, chain);
                    continue;
                }
                if (akmReloadOrInspect)
                {
                    AlignAkmReloadFinger(fp, chain);
                    continue;
                }
                if (fp.weaponBone == null) continue;
                if (fp.weaponChild == null)
                {
                    continue;
                }
                Vector3 sDir = fp.soldierChild.position - fp.soldierBone.position;
                Vector3 wDir = fp.weaponChild.position - fp.weaponBone.position;
                if (sDir.sqrMagnitude > 1e-8f && wDir.sqrMagnitude > 1e-8f)
                {
                    if (!fp.isThumb && !isLegacyM4Fps && curlAxis.sqrMagnitude > 1e-5f)
                    {
                        // Proyectar al plano anatómico de flexión para evitar que las falanges se doblen de lado o hacia atrás durante la recarga
                        Vector3 sProj = Vector3.ProjectOnPlane(sDir, curlAxis);
                        Vector3 wProj = Vector3.ProjectOnPlane(wDir, curlAxis);
                        if (sProj.sqrMagnitude > 1e-7f && wProj.sqrMagnitude > 1e-7f)
                        {
                            float deltaAngle = Vector3.SignedAngle(sProj.normalized, wProj.normalized, curlAxis);
                            deltaAngle = Mathf.Clamp(deltaAngle, -22f, 88f);
                            fp.soldierBone.rotation = Quaternion.AngleAxis(deltaAngle, curlAxis) * fp.soldierBone.rotation;
                        }
                    }
                    else
                    {
                        fp.soldierBone.rotation = Quaternion.FromToRotation(sDir.normalized, wDir.normalized) * fp.soldierBone.rotation;
                    }

                    if (curlAxis.sqrMagnitude > 1e-5f)
                    {
                        float extraCurl = 0f;
                        if (isRifle && isLegacyM4Fps)
                        {
                            if (chain.isLeft)
                            {
                                if (!fp.isThumb)
                                {
                                    extraCurl = fp.segment == 1 ? 14f : (fp.segment == 2 ? 24f : 20f);
                                }
                            }
                            else if (fp.isIndex && fp.segment <= 3)
                            {
                                // Dedo indice derecho doblado hacia atras/adentro directo sobre el gatillo (sin salirse por delante)
                                extraCurl = fp.segment == 1 ? 22f : (fp.segment == 2 ? 38f : 28f);
                            }
                        }
                        else if (isPistol)
                        {
                            if (chain.isLeft && !fp.isThumb)
                            {
                                extraCurl = 10f;
                            }
                        }

                        if (extraCurl > 0f)
                        {
                            Vector3 beforeDir = (fp.soldierChild.position - fp.soldierBone.position).normalized;
                            Quaternion testQ = Quaternion.AngleAxis(extraCurl, curlAxis);
                            Vector3 afterDir = testQ * beforeDir;
                            // Para la mano izquierda, los dedos pasan por debajo y envuelven hacia el costado derecho (+X) y arriba (+Y)
                            Vector3 desiredHint = weaponMain != null
                                ? (chain.isLeft ? (weaponMain.right * 0.7f + weaponMain.up * 0.7f) : (-weaponMain.up - weaponMain.forward * 0.4f))
                                : -chain.hand.forward;
                            float dotTest = Vector3.Dot(afterDir - beforeDir, desiredHint);
                            if (dotTest < 0f) testQ = Quaternion.AngleAxis(-extraCurl, curlAxis);
                            fp.soldierBone.rotation = testQ * fp.soldierBone.rotation;
                        }
                    }

                    // Proyeccion geometrica en espacio local de Main_j: evita que cualquier falange atraviese el guardamanos del rifle
                    // y envuelve los cuatro dedos izquierdos de forma compacta pegados al riel derecho sin abrirse como garra.
                    if (isRifle && chain.isLeft && leftHandHoldingHandguard && weaponMain != null)
                    {
                        Vector3 childLocal = weaponMain.InverseTransformPoint(fp.soldierChild.position);
                        if (fp.isThumb)
                        {
                            Vector3 thumbRestLocal = new Vector3(-0.045f, 0.016f + (fp.segment - 1) * 0.006f, childLocal.z);
                            Vector3 curT = (fp.soldierChild.position - fp.soldierBone.position).normalized;
                            Vector3 targetT = (weaponMain.TransformPoint(thumbRestLocal) - fp.soldierBone.position).normalized;
                            if (curT.sqrMagnitude > 1e-6f && targetT.sqrMagnitude > 1e-6f)
                            {
                                fp.soldierBone.rotation = Quaternion.FromToRotation(curT, Vector3.Lerp(curT, targetT, 0.72f).normalized) * fp.soldierBone.rotation;
                            }
                        }
                        else
                        {
                            // Ajustar progresivamente cada falange al contorno exterior derecho del guardamanos
                            Vector3 desiredLocal;
                            if (fp.segment == 1)
                            {
                                desiredLocal = new Vector3(0.036f, -0.014f, childLocal.z);
                            }
                            else if (fp.segment == 2)
                            {
                                desiredLocal = new Vector3(0.038f, 0.024f, childLocal.z);
                            }
                            else
                            {
                                // Punta flexionada hacia adentro sobre el borde superior derecho del riel
                                desiredLocal = new Vector3(0.028f, 0.056f, childLocal.z);
                            }

                            Vector3 curDirF = (fp.soldierChild.position - fp.soldierBone.position).normalized;
                            Vector3 hugDir = (weaponMain.TransformPoint(desiredLocal) - fp.soldierBone.position).normalized;
                            if (curDirF.sqrMagnitude > 1e-6f && hugDir.sqrMagnitude > 1e-6f)
                            {
                                fp.soldierBone.rotation = Quaternion.FromToRotation(curDirF, Vector3.Lerp(curDirF, hugDir, 0.78f).normalized) * fp.soldierBone.rotation;
                            }
                        }
                        ProjectPhalanxOutsideHandguard(fp, weaponMain);
                    }
                    else if (isPistol && weaponMain != null)
                    {
                        ProjectPhalanxOutsidePistol(fp, chain.isLeft, weaponMain);
                    }
                    else if (weaponSlot == 3 && !chain.isLeft && chain.hasHandFrame && knifeGripWeight > 0.01f)
                    {
                        AlignButterflyKnifeFinger(fp, chain, knifeGripWeight);
                    }
                }
            }
        }

        private static void AlignAkmIdleGripFinger(FingerPair fp, ArmChain chain)
        {
            if (fp.soldierBone == null) return;

            float sideSign = chain.isLeft ? -1f : 1f;
            string bName = fp.soldierBone.name;
            bool isSwatRig = bName.StartsWith("swat:");
            float fingerSpread = fp.isIndex ? 4f : (bName.IndexOf("Middle", System.StringComparison.OrdinalIgnoreCase) >= 0 ? 1f : (bName.IndexOf("Ring", System.StringComparison.OrdinalIgnoreCase) >= 0 ? -2f : -5f));

            if (isSwatRig)
            {
                float curlSign = chain.isLeft ? 1f : -1f;
                if (fp.isThumb)
                {
                    if (chain.isLeft)
                    {
                        if (fp.segment == 1) fp.soldierBone.localRotation = Quaternion.Euler(8f, 14f * sideSign, 10f * curlSign);
                        else if (fp.segment == 2) fp.soldierBone.localRotation = Quaternion.Euler(0f, 0f, 12f * curlSign);
                        else fp.soldierBone.localRotation = Quaternion.Euler(0f, 0f, 8f * curlSign);
                    }
                    else
                    {
                        if (fp.segment == 1) fp.soldierBone.localRotation = Quaternion.Euler(14f, 14f * sideSign, 20f * curlSign);
                        else if (fp.segment == 2) fp.soldierBone.localRotation = Quaternion.Euler(0f, 0f, 20f * curlSign);
                        else fp.soldierBone.localRotation = Quaternion.Euler(0f, 0f, 16f * curlSign);
                    }
                }
                else
                {
                    float curlZ = chain.isLeft
                        ? (fp.segment == 1 ? 22f : (fp.segment == 2 ? 52f : 36f))
                        : (fp.isIndex
                            ? (fp.segment == 1 ? 24f : (fp.segment == 2 ? 46f : 34f))
                            : (fp.segment == 1 ? 38f : (fp.segment == 2 ? 68f : 52f)));
                    float spreadY = fp.segment == 1 ? (fingerSpread * sideSign) : 0f;
                    fp.soldierBone.localRotation = Quaternion.Euler(0f, spreadY, curlZ * curlSign);
                }
                return;
            }

            if (fp.isThumb)
            {
                if (chain.isLeft)
                {
                    if (fp.segment == 1) fp.soldierBone.localRotation = Quaternion.Euler(8f, 12f * sideSign, 10f * sideSign);
                    else if (fp.segment == 2) fp.soldierBone.localRotation = Quaternion.Euler(12f, 0f, 0f);
                    else fp.soldierBone.localRotation = Quaternion.Euler(8f, 0f, 0f);
                }
                else
                {
                    if (fp.segment == 1) fp.soldierBone.localRotation = Quaternion.Euler(14f, 8f * sideSign, 22f * sideSign);
                    else if (fp.segment == 2) fp.soldierBone.localRotation = Quaternion.Euler(20f, 0f, 0f);
                    else fp.soldierBone.localRotation = Quaternion.Euler(16f, 0f, 0f);
                }
            }
            else
            {
                float curlX = chain.isLeft
                    ? (fp.segment == 1 ? 22f : (fp.segment == 2 ? 52f : 36f))
                    : (fp.isIndex
                        ? (fp.segment == 1 ? 24f : (fp.segment == 2 ? 46f : 34f))
                        : (fp.segment == 1 ? 38f : (fp.segment == 2 ? 68f : 52f)));
                float spreadZ = fp.segment == 1 ? (fingerSpread * -sideSign) : 0f;
                fp.soldierBone.localRotation = Quaternion.Euler(curlX, 0f, spreadZ);
            }
        }

        private static void AlignAkmReloadFinger(FingerPair fp, ArmChain chain)
        {
            if (fp.soldierBone == null) return;

            float sideSign = chain.isLeft ? -1f : 1f;
            string bName = fp.soldierBone.name;
            bool isSwatRig = bName.StartsWith("swat:");
            float fingerSpread = fp.isIndex ? 3f : (bName.IndexOf("Middle", System.StringComparison.OrdinalIgnoreCase) >= 0 ? 0f : (bName.IndexOf("Ring", System.StringComparison.OrdinalIgnoreCase) >= 0 ? -2f : -4f));

            if (isSwatRig)
            {
                float curlSign = chain.isLeft ? 1f : -1f;
                if (fp.isThumb)
                {
                    if (fp.segment == 1) fp.soldierBone.localRotation = Quaternion.Euler(14f, 14f * sideSign, 20f * curlSign);
                    else if (fp.segment == 2) fp.soldierBone.localRotation = Quaternion.Euler(0f, 0f, 20f * curlSign);
                    else fp.soldierBone.localRotation = Quaternion.Euler(0f, 0f, 16f * curlSign);
                }
                else
                {
                    float curlZ = chain.isLeft
                        ? (fp.segment == 1 ? 26f : (fp.segment == 2 ? 50f : 38f))
                        : (fp.isIndex
                            ? (fp.segment == 1 ? 24f : (fp.segment == 2 ? 48f : 36f))
                            : (fp.segment == 1 ? 38f : (fp.segment == 2 ? 68f : 52f)));
                    float spreadY = fp.segment == 1 ? (fingerSpread * sideSign) : 0f;
                    fp.soldierBone.localRotation = Quaternion.Euler(0f, spreadY, curlZ * curlSign);
                }
                return;
            }

            if (fp.isThumb)
            {
                if (fp.segment == 1) fp.soldierBone.localRotation = Quaternion.Euler(14f, 8f * sideSign, 22f * sideSign);
                else if (fp.segment == 2) fp.soldierBone.localRotation = Quaternion.Euler(20f, 0f, 0f);
                else fp.soldierBone.localRotation = Quaternion.Euler(16f, 0f, 0f);
            }
            else
            {
                float curlX = chain.isLeft
                    ? (fp.segment == 1 ? 26f : (fp.segment == 2 ? 50f : 38f))
                    : (fp.isIndex
                        ? (fp.segment == 1 ? 24f : (fp.segment == 2 ? 48f : 36f))
                        : (fp.segment == 1 ? 38f : (fp.segment == 2 ? 68f : 52f)));
                float spreadZ = fp.segment == 1 ? (fingerSpread * -sideSign) : 0f;
                fp.soldierBone.localRotation = Quaternion.Euler(curlX, 0f, spreadZ);
            }
        }

        private static void AlignGrenadeFinger(FingerPair fp, ArmChain chain)
        {
            if (fp.soldierBone == null) return;

            float sideSign = chain.isLeft ? -1f : 1f;
            string bName = fp.soldierBone.name;
            bool isSwatRig = bName.StartsWith("swat:");
            float fingerSpread = fp.isIndex ? 3f : (bName.Contains("Middle") ? 0f : (bName.Contains("Ring") ? -2f : -4f));

            if (isSwatRig)
            {
                float curlSign = chain.isLeft ? 1f : -1f;
                if (fp.isThumb)
                {
                    if (fp.segment == 1) fp.soldierBone.localRotation = Quaternion.Euler(14f, 16f * sideSign, 24f * curlSign);
                    else if (fp.segment == 2) fp.soldierBone.localRotation = Quaternion.Euler(0f, 0f, 22f * curlSign);
                    else fp.soldierBone.localRotation = Quaternion.Euler(0f, 0f, 18f * curlSign);
                }
                else
                {
                    float curlZ = chain.isLeft
                        ? (fp.isIndex ? (fp.segment == 1 ? 26f : (fp.segment == 2 ? 42f : 34f)) : (fp.segment == 1 ? 36f : (fp.segment == 2 ? 64f : 48f)))
                        : (fp.segment == 1 ? 42f : (fp.segment == 2 ? 74f : 56f));
                    float spreadY = fp.segment == 1 ? (fingerSpread * sideSign) : 0f;
                    fp.soldierBone.localRotation = Quaternion.Euler(0f, spreadY, curlZ * curlSign);
                }
                return;
            }

            if (fp.isThumb)
            {
                if (fp.segment == 1) fp.soldierBone.localRotation = Quaternion.Euler(16f, 8f * sideSign, 26f * sideSign);
                else if (fp.segment == 2) fp.soldierBone.localRotation = Quaternion.Euler(22f, 0f, 0f);
                else fp.soldierBone.localRotation = Quaternion.Euler(18f, 0f, 0f);
            }
            else
            {
                float curlX = chain.isLeft
                    ? (fp.isIndex ? (fp.segment == 1 ? 26f : (fp.segment == 2 ? 42f : 34f)) : (fp.segment == 1 ? 36f : (fp.segment == 2 ? 64f : 48f)))
                    : (fp.segment == 1 ? 42f : (fp.segment == 2 ? 74f : 56f));
                float spreadZ = fp.segment == 1 ? (fingerSpread * -sideSign) : 0f;
                fp.soldierBone.localRotation = Quaternion.Euler(curlX, 0f, spreadZ);
            }
        }

        private static void AlignC4Finger(FingerPair fp, ArmChain chain)
        {
            if (fp.soldierBone == null) return;

            float sideSign = chain.isLeft ? -1f : 1f;
            string bName = fp.soldierBone.name;
            bool isSwatRig = bName.StartsWith("swat:");
            float fingerSpread = fp.isIndex ? 3f : (bName.Contains("Middle") ? 0f : (bName.Contains("Ring") ? -2f : -5f));

            if (isSwatRig)
            {
                // En SWAT, LeftHand apunta en -X (palma -Y) y RightHand en +X (palma -Y)
                float curlSign = chain.isLeft ? 1f : -1f;
                if (fp.isThumb)
                {
                    if (fp.segment == 1) fp.soldierBone.localRotation = Quaternion.Euler(12f, 14f * sideSign, 14f * curlSign);
                    else if (fp.segment == 2) fp.soldierBone.localRotation = Quaternion.Euler(0f, 0f, 12f * curlSign);
                    else fp.soldierBone.localRotation = Quaternion.Euler(0f, 0f, 10f * curlSign);
                }
                else
                {
                    float curlZ = fp.segment == 1 ? 18f : (fp.segment == 2 ? 46f : 34f);
                    float spreadY = fp.segment == 1 ? (fingerSpread * sideSign) : 0f;
                    fp.soldierBone.localRotation = Quaternion.Euler(0f, spreadY, curlZ * curlSign);
                }
                return;
            }

            // Pose anatomica fija y simetrica a dos manos sin animacion de tecleo sobre las teclas
            if (fp.isThumb)
            {
                if (fp.segment == 1) fp.soldierBone.localRotation = Quaternion.Euler(12f, 6f * sideSign, 16f * sideSign);
                else if (fp.segment == 2) fp.soldierBone.localRotation = Quaternion.Euler(12f, 0f, 0f);
                else fp.soldierBone.localRotation = Quaternion.Euler(10f, 0f, 0f);
            }
            else
            {
                float curlX = fp.segment == 1 ? 18f : (fp.segment == 2 ? 46f : 34f);
                float spreadZ = fp.segment == 1 ? (fingerSpread * -sideSign) : 0f;
                fp.soldierBone.localRotation = Quaternion.Euler(curlX, 0f, spreadZ);
            }
        }

        private static void ProjectPhalanxOutsideC4(FingerPair fp, bool isLeft, Transform weaponMain)
        {
            if (weaponMain == null || fp.soldierBone == null || fp.soldierChild == null) return;

            // Barrera suave unicamente si alguna falange llega a invadir el bloque de C4
            const float hx = 0.098f;
            const float hyBack = -0.044f;
            const float hyFront = 0.047f;
            const float hzMin = -0.142f;
            const float hzMax = 0.130f;

            Vector3 p = weaponMain.InverseTransformPoint(fp.soldierChild.position);
            if (Mathf.Abs(p.x) >= hx || p.y <= hyBack || p.y >= hyFront || p.z <= hzMin || p.z >= hzMax)
                return;

            float sideSign = isLeft ? -1f : 1f;
            float sideEdgeX = sideSign * (hx + 0.002f);

            if (fp.isThumb)
            {
                float dxSide = Mathf.Abs(sideEdgeX - p.x);
                float dyFront = hyFront - p.y;
                if (dyFront <= dxSide + 0.004f) p.y = hyFront;
                else p.x = sideEdgeX;
            }
            else
            {
                float dxSide = Mathf.Abs(sideEdgeX - p.x);
                float dyBack = p.y - hyBack;
                if (dyBack <= dxSide + 0.003f) p.y = hyBack;
                else p.x = sideEdgeX;
            }

            Vector3 curDir = (fp.soldierChild.position - fp.soldierBone.position).normalized;
            Vector3 fixedDir = (weaponMain.TransformPoint(p) - fp.soldierBone.position).normalized;
            if (curDir.sqrMagnitude > 1e-6f && fixedDir.sqrMagnitude > 1e-6f)
            {
                fp.soldierBone.rotation = Quaternion.FromToRotation(curDir, fixedDir) * fp.soldierBone.rotation;
            }
        }

        private static void AlignButterflyKnifeFinger(FingerPair fp, ArmChain chain, float gripWeight)
        {
            Quaternion palmFrame = chain.hand.rotation * chain.soldierHandLocalFrame;
            Quaternion invPalm = Quaternion.Inverse(palmFrame);
            Vector3 handPos = chain.hand.position;

            Vector3 boneLocal = invPalm * (fp.soldierBone.position - handPos);
            Vector3 childLocal = invPalm * (fp.soldierChild.position - handPos);
            Vector3 targetLocal = childLocal;
            float blend = 0f;

            if (fp.isThumb)
            {
                // En agarre inverso, el pulgar baja suavemente para presionar sobre el mango y el indice sin hundirse
                if (fp.segment == 1)
                {
                    targetLocal = new Vector3(0.036f, 0.026f, 0.048f);
                    blend = 0.45f;
                }
                else if (fp.segment == 2)
                {
                    targetLocal = new Vector3(0.029f, 0.041f, 0.071f);
                    blend = 0.72f;
                }
                else
                {
                    targetLocal = new Vector3(0.012f, 0.044f, 0.076f);
                    blend = 0.80f;
                }
            }
            else
            {
                // Los 4 dedos abrazan por fuera del mango (y_palm ~0.040) sin clavarse y cierran la punta bajo el mango
                float xLane = childLocal.x;
                if (fp.segment == 1)
                {
                    targetLocal = new Vector3(xLane, 0.040f, Mathf.Max(childLocal.z, 0.086f));
                    blend = childLocal.y < 0.039f ? 0.68f : 0.25f;
                }
                else if (fp.segment == 2)
                {
                    targetLocal = new Vector3(xLane, 0.040f, 0.060f);
                    blend = 0.78f;
                }
                else
                {
                    targetLocal = new Vector3(xLane, 0.020f, 0.054f);
                    blend = 0.84f;
                }
            }

            Vector3 desiredLocal = Vector3.Lerp(childLocal, targetLocal, blend * gripWeight);
            Vector3 curDir = (fp.soldierChild.position - fp.soldierBone.position).normalized;
            Vector3 desiredWorld = handPos + (palmFrame * desiredLocal);
            Vector3 targetDir = (desiredWorld - fp.soldierBone.position).normalized;
            if (curDir.sqrMagnitude > 1e-6f && targetDir.sqrMagnitude > 1e-6f)
            {
                fp.soldierBone.rotation = Quaternion.FromToRotation(curDir, targetDir) * fp.soldierBone.rotation;
            }
        }

        private static void ProjectPhalanxOutsideHandguard(FingerPair fp, Transform weaponMain)
        {
            const float hxMin = -0.043f;
            const float hxMax = 0.037f;
            const float hyMin = -0.022f;
            const float hyMax = 0.059f;
            const float hzMin = 0.055f;
            const float hzMax = 0.375f;

            Vector3 parentLocal = weaponMain.InverseTransformPoint(fp.soldierBone.position);
            Vector3 childLocal = weaponMain.InverseTransformPoint(fp.soldierChild.position);
            Vector3 midLocal = 0.5f * (parentLocal + childLocal);

            bool childInside = childLocal.z >= hzMin && childLocal.z <= hzMax &&
                               childLocal.x > hxMin && childLocal.x < hxMax &&
                               childLocal.y > hyMin && childLocal.y < hyMax;
            bool midInside = midLocal.z >= hzMin && midLocal.z <= hzMax &&
                             midLocal.x > hxMin && midLocal.x < hxMax &&
                             midLocal.y > hyMin && midLocal.y < hyMax;

            if (!childInside && !midInside) return;

            Vector3 sample = childInside ? childLocal : midLocal;
            Vector3 safeLocal = childLocal;

            if (fp.isThumb)
            {
                // El pulgar abraza pegado al riel izquierdo (-X) sin entrar en el guardamanos
                safeLocal.x = hxMin - 0.003f;
            }
            else
            {
                // Si la falange aun viene por debajo (-Y) sin haber rodeado la esquina derecha (+X),
                // la guiamos por debajo hacia la esquina inferior-derecha para no cortar en diagonal la esquina del arma.
                if (parentLocal.y <= hyMin + 0.002f && sample.x < hxMax - 0.004f)
                {
                    float boneLen = Vector3.Distance(parentLocal, childLocal);
                    Vector2 cornerDir = new Vector2((hxMax + 0.004f) - parentLocal.x, (hyMin - 0.003f) - parentLocal.y);
                    if (cornerDir.sqrMagnitude > 1e-6f)
                    {
                        cornerDir.Normalize();
                        safeLocal.x = parentLocal.x + cornerDir.x * boneLen;
                        safeLocal.y = Mathf.Min(parentLocal.y + cornerDir.y * boneLen, hyMin - 0.002f);
                    }
                    else
                    {
                        safeLocal.y = hyMin - 0.003f;
                    }
                }
                else
                {
                    safeLocal.x = Mathf.Max(childLocal.x, hxMax + 0.003f);
                }
            }

            Vector3 curDir = (fp.soldierChild.position - fp.soldierBone.position).normalized;
            Vector3 safeDir = (weaponMain.TransformPoint(safeLocal) - fp.soldierBone.position).normalized;
            if (curDir.sqrMagnitude > 1e-6f && safeDir.sqrMagnitude > 1e-6f)
            {
                fp.soldierBone.rotation = Quaternion.FromToRotation(curDir, safeDir) * fp.soldierBone.rotation;
            }
        }

        private static void ProjectPhalanxOutsidePistol(FingerPair fp, bool isLeft, Transform weaponMain)
        {
            // Solo actuar cuando la mano esta cerca de la empuñadura (no durante recarga cuando baja por el cargador)
            Vector3 childLocal = weaponMain.InverseTransformPoint(fp.soldierChild.position);
            if (childLocal.y < -0.14f || childLocal.z < -0.12f || childLocal.z > 0.14f) return;

            Vector3 safeLocal = childLocal;
            bool modified = false;

            if (isLeft)
            {
                if (fp.isThumb)
                {
                    // El pulgar izquierdo descansa por el costado izquierdo del armazon sin atravesar la corredera
                    if (childLocal.x > -0.032f && childLocal.y > -0.02f)
                    {
                        safeLocal.x = -0.034f;
                        modified = true;
                    }
                }
                else
                {
                    // Dedos izquierdos abrazan por debajo/frente de la empuñadura y dedos derechos sin atravesar el guardamonte ni el armazon
                    if (childLocal.z > 0.00f && childLocal.x > -0.030f && childLocal.x < 0.024f && childLocal.y > -0.045f && childLocal.y < 0.07f)
                    {
                        if (childLocal.x < 0.002f)
                            safeLocal.y = -0.048f;
                        else
                            safeLocal.x = 0.026f;
                        modified = true;
                    }
                }
            }
            else
            {
                if (fp.isIndex)
                {
                    // Mantener el indice derecho apoyado por el costado derecho del armazon sin hundirse dentro de la corredera
                    if (childLocal.z > 0.035f && childLocal.x < 0.024f)
                    {
                        safeLocal.x = 0.025f;
                        modified = true;
                    }
                }
                else if (fp.isThumb)
                {
                    // Pulgar derecho por encima/afuera del lomo izquierdo sin clavarse en el armazon
                    if (childLocal.x > -0.024f && childLocal.x < 0.020f && childLocal.y > 0.01f && childLocal.y < 0.085f)
                    {
                        safeLocal.x = -0.026f;
                        modified = true;
                    }
                }
            }

            if (!modified) return;

            Vector3 curDir = (fp.soldierChild.position - fp.soldierBone.position).normalized;
            Vector3 safeDir = (weaponMain.TransformPoint(safeLocal) - fp.soldierBone.position).normalized;
            if (curDir.sqrMagnitude > 1e-6f && safeDir.sqrMagnitude > 1e-6f)
            {
                fp.soldierBone.rotation = Quaternion.FromToRotation(curDir, safeDir) * fp.soldierBone.rotation;
            }
        }

        private static Transform FindChildRecursive(Transform root, string targetName, bool ignoreCase = false)
        {
            if (root == null) return null;
            System.StringComparison cmp = ignoreCase
                ? System.StringComparison.OrdinalIgnoreCase
                : System.StringComparison.Ordinal;
            if (string.Equals(root.name, targetName, cmp)) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform res = FindChildRecursive(root.GetChild(i), targetName, ignoreCase);
                if (res != null) return res;
            }
            return null;
        }
    }
}
