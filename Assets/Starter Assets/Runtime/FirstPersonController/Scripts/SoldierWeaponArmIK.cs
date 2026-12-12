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
        private WeaponManager _weaponManager;
        private Animator _soldierAnimator;
        private GameObject _currentWeaponObj;
        private ArmChain _leftArm;
        private ArmChain _rightArm;
        private bool _bodyMeshFiltered;
        private bool _isRifle = true;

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

            _soldadoRoot = transform.Find("SOLDADO OBJ TEXTURAS");
            if (_soldadoRoot == null)
            {
                foreach (var anim in GetComponentsInChildren<Animator>(true))
                {
                    if (anim.gameObject.name.ToLower().Contains("soldado"))
                    {
                        _soldadoRoot = anim.transform;
                        break;
                    }
                }
            }

            if (_soldadoRoot != null)
            {
                _soldierAnimator = _soldadoRoot.GetComponent<Animator>();
                _spine = _soldadoRoot.Find("mixamorig:Hips/mixamorig:Spine");
                if (_spine != null) _spine1 = _spine.Find("mixamorig:Spine1");
                if (_spine1 != null) _spine2 = _spine1.Find("mixamorig:Spine2");
                FilterSoldierBodyMeshToHandsOnly();
            }

            RefreshWeaponBindings();
            if (_currentWeaponObj != null && _currentWeaponObj.transform.parent != null)
            {
                _weaponHolder = _currentWeaponObj.transform.parent;
                _defaultWeaponHolderLocalPos = _weaponHolder.localPosition;
            }
        }

        private void LateUpdate()
        {
            GameObject activeWeapon = (_weaponManager != null && _weaponManager.CurrentWeapon != null)
                ? _weaponManager.CurrentWeapon.weaponObject
                : null;

            if (activeWeapon != _currentWeaponObj)
            {
                RefreshWeaponBindings();
            }

            if (_soldadoRoot == null || _currentWeaponObj == null || !_currentWeaponObj.activeInHierarchy)
                return;

            AlignUpperTorsoToAim();
            EnsureWeaponWithinArmReach();
            Vector3 chestLow = _spine1 != null ? _spine1.position + transform.forward * 0.06f : transform.position + Vector3.up * 1.0f;
            Vector3 chestHigh = _spine2 != null ? _spine2.position + transform.forward * 0.08f : transform.position + Vector3.up * 1.3f;
            ApplyArmIK(_leftArm, transform.right, transform.forward, chestLow, chestHigh, _weaponMainBone, _isRifle, _cameraTransform);
            ApplyArmIK(_rightArm, transform.right, transform.forward, chestLow, chestHigh, _weaponMainBone, _isRifle, _cameraTransform);
        }

        private void EnsureWeaponWithinArmReach()
        {
            if (_weaponHolder == null || _leftArm == null || _leftArm.targetHand == null) return;

            float ab = Vector3.Distance(_leftArm.upper.position, _leftArm.lower.position);
            float bc = Vector3.Distance(_leftArm.lower.position, _leftArm.hand.position);
            float maxComfortReach = (ab + bc) * 0.88f;
            if (maxComfortReach <= 0.1f) return;

            float currentDist = Vector3.Distance(_leftArm.upper.position, _leftArm.targetHand.position);
            if (currentDist > maxComfortReach)
            {
                float pullBack = Mathf.Min(currentDist - maxComfortReach, 0.11f);
                Transform parent = _weaponHolder.parent;
                if (parent != null)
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
                    float crouchZ = isCrouched ? -0.07f : 0f;
                    float crouchY = isCrouched ? -0.02f : 0f;
                    // Base FPS ergonomica: ligeramente abajo (-0.035) y atras (-0.06) para dar angulo natural al codo izquierdo;
                    // al mirar arriba adelantamos y bajamos el arma para que el antebrazo y hombro queden despejados por debajo de la camara.
                    Vector3 baseOffset = new Vector3(0.015f, -0.035f + crouchY, -0.06f + crouchZ);
                    Vector3 pitchOffset = new Vector3(0f, -0.02f * downFactor - 0.05f * upFactor, 0.24f * downFactor + 0.06f * upFactor);
                    _weaponHolder.localPosition = _defaultWeaponHolderLocalPos + baseOffset + pitchOffset;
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
            if (_bodyMeshFiltered || _soldadoRoot == null) return;

            var bodyTr = _soldadoRoot.Find("Body");
            if (bodyTr == null) return;

            var smr = bodyTr.GetComponent<SkinnedMeshRenderer>();
            if (smr == null || smr.sharedMesh == null) return;

            Mesh src = smr.sharedMesh;
            Transform[] bones = smr.bones;
            BoneWeight[] weights = src.boneWeights;
            if (bones == null || weights == null || weights.Length != src.vertexCount) return;

            bool[] allowedBone = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) continue;
                string n = bones[i].name;
                if (n.Contains("ForeArm") || n.Contains("Hand"))
                {
                    allowedBone[i] = true;
                }
            }

            bool[] vertexAllowed = new bool[src.vertexCount];
            for (int v = 0; v < weights.Length; v++)
            {
                BoneWeight bw = weights[v];
                float handWeight = 0f;
                if (bw.boneIndex0 >= 0 && bw.boneIndex0 < allowedBone.Length && allowedBone[bw.boneIndex0]) handWeight += bw.weight0;
                if (bw.boneIndex1 >= 0 && bw.boneIndex1 < allowedBone.Length && allowedBone[bw.boneIndex1]) handWeight += bw.weight1;
                if (bw.boneIndex2 >= 0 && bw.boneIndex2 < allowedBone.Length && allowedBone[bw.boneIndex2]) handWeight += bw.weight2;
                if (bw.boneIndex3 >= 0 && bw.boneIndex3 < allowedBone.Length && allowedBone[bw.boneIndex3]) handWeight += bw.weight3;
                vertexAllowed[v] = handWeight >= 0.5f;
            }

            Mesh filtered = Instantiate(src);
            filtered.name = src.name + "_HandsOnly";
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
            smr.enabled = true;
            _bodyMeshFiltered = true;
        }

        private void RefreshWeaponBindings()
        {
            _leftArm = null;
            _rightArm = null;
            _currentWeaponObj = (_weaponManager != null && _weaponManager.CurrentWeapon != null)
                ? _weaponManager.CurrentWeapon.weaponObject
                : null;

            if (_soldadoRoot == null || _currentWeaponObj == null) return;

            // Ocultar malla Hand_Mesh del arma (mantiene sus huesos animados activos para servir de target IK)
            foreach (var smr in _currentWeaponObj.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.name.ToLower().Contains("hand"))
                {
                    smr.enabled = false;
                }
            }

            _isRifle = (_weaponManager == null || _weaponManager.CurrentWeapon == null)
                ? true
                : (_weaponManager.CurrentWeapon.slotNumber == 1);

            _leftArm = BuildArmChain(true);
            _rightArm = BuildArmChain(false);
            _weaponMainBone = FindChildRecursive(_currentWeaponObj.transform, "Main_j")
                ?? FindChildRecursive(_currentWeaponObj.transform, "main_j");
        }

        private ArmChain BuildArmChain(bool isLeft)
        {
            string side = isLeft ? "Left" : "Right";
            string sShoulderPath = $"mixamorig:Hips/mixamorig:Spine/mixamorig:Spine1/mixamorig:Spine2/mixamorig:{side}Shoulder";

            Transform sShoulder = _soldadoRoot.Find(sShoulderPath);
            Transform sUpper = sShoulder != null ? sShoulder.Find($"mixamorig:{side}Arm") : null;
            if (sUpper == null) return null;
            Transform sLower = sUpper.Find($"mixamorig:{side}ForeArm");
            Transform sHand = sLower != null ? sLower.Find($"mixamorig:{side}Hand") : null;

            Transform wUpper = FindChildRecursive(_currentWeaponObj.transform, $"{side}Arm")
                ?? FindChildRecursive(_currentWeaponObj.transform, $"{side}Arm1");
            Transform wLower = wUpper != null
                ? (FindChildRecursive(wUpper, $"{side}ForeArm") ?? FindChildRecursive(wUpper, $"{side}ForeArm1"))
                : null;
            Transform wHand = wLower != null
                ? (FindChildRecursive(wLower, $"{side}Hand") ?? FindChildRecursive(wLower, $"{side}Hand1"))
                : null;

            if (sLower == null || sHand == null || wUpper == null || wLower == null || wHand == null)
                return null;

            string wFingerSuffix = wHand.name.EndsWith("1") ? "_1" : string.Empty;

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
                sIdx1 = FindChildRecursive(sHand, $"mixamorig:{side}HandIndex1"),
                sPnk1 = FindChildRecursive(sHand, $"mixamorig:{side}HandPinky1"),
                sMid1 = FindChildRecursive(sHand, $"mixamorig:{side}HandMiddle1")
            };

            if (TryComputeHandFrame(sHand, $"mixamorig:{side}Hand", string.Empty, out Quaternion sWorldFrame) &&
                TryComputeHandFrame(wHand, $"{side}Hand", wFingerSuffix, out Quaternion wWorldFrame))
            {
                chain.soldierHandLocalFrame = Quaternion.Inverse(sHand.rotation) * sWorldFrame;
                chain.weaponHandLocalFrame = Quaternion.Inverse(wHand.rotation) * wWorldFrame;
                chain.hasHandFrame = true;
            }

            string[] fingerNames = { "Index", "Middle", "Ring", "Pinky", "Thumb" };
            foreach (string fname in fingerNames)
            {
                for (int seg = 1; seg <= 3; seg++)
                {
                    string sBoneName = $"mixamorig:{side}Hand{fname}{seg}";
                    string sNextName = seg < 3 ? $"mixamorig:{side}Hand{fname}{seg + 1}" : $"mixamorig:{side}Hand{fname}4";
                    string wBoneName = $"{side}Hand{fname}{seg}{wFingerSuffix}";
                    string wNextName = $"{side}Hand{fname}{seg + 1}{wFingerSuffix}";

                    Transform sb = FindChildRecursive(sHand, sBoneName);
                    Transform sc = sb != null ? FindChildRecursive(sb, sNextName) : null;
                    Transform wb = FindChildRecursive(wHand, wBoneName);
                    Transform wc = wb != null ? FindChildRecursive(wb, wNextName) : null;

                    if (sb != null && sc != null && wb != null && wc != null)
                    {
                        chain.fingers.Add(new FingerPair
                        {
                            soldierBone = sb,
                            soldierChild = sc,
                            weaponBone = wb,
                            weaponChild = wc,
                            segment = seg,
                            isThumb = (fname == "Thumb"),
                            isIndex = (fname == "Index")
                        });
                    }
                }
            }

            return chain;
        }

        private static bool TryComputeHandFrame(Transform hand, string prefix, string suffix, out Quaternion frame)
        {
            Transform mid = FindChildRecursive(hand, prefix + "Middle1" + suffix);
            Transform idx = FindChildRecursive(hand, prefix + "Index1" + suffix);
            Transform pnk = FindChildRecursive(hand, prefix + "Pinky1" + suffix);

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

        private static void ApplyArmIK(ArmChain chain, Vector3 playerRight, Vector3 playerForward, Vector3 chestLow, Vector3 chestHigh, Transform weaponMain, bool isRifle, Transform camTransform)
        {
            if (chain == null || chain.targetHand == null) return;

            Vector3 aPos = chain.upper.position;
            Vector3 bPos = chain.lower.position;
            Vector3 cPos = chain.hand.position;

            float abLen = Vector3.Distance(aPos, bPos);
            float bcLen = Vector3.Distance(bPos, cPos);
            if (abLen < 1e-4f || bcLen < 1e-4f) return;

            Vector3 targetPos = chain.targetHand.position;
            bool leftHandHoldingHandguard = false;
            if (weaponMain != null)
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
                else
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
                if (camRel.y > -0.20f && camRel.z > -0.20f && Mathf.Abs(camRel.x) < 0.26f)
                {
                    Vector3 clearDir = (camDown * 0.80f + sideSign * 0.60f).normalized;
                    Vector3 desiredB = newBPos + clearDir * 0.25f;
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

            // Orientar mano del soldado igual que la mano del viewmodel
            Quaternion desiredHandRot = chain.hasHandFrame
                ? chain.targetHand.rotation * chain.weaponHandLocalFrame * Quaternion.Inverse(chain.soldierHandLocalFrame)
                : chain.targetHand.rotation;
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
            Vector3 curlAxis = Vector3.zero;
            if (chain.sIdx1 != null && chain.sPnk1 != null && chain.sMid1 != null)
            {
                Vector3 handFwd = (chain.sMid1.position - chain.hand.position).normalized;
                Vector3 across = (chain.sIdx1.position - chain.sPnk1.position).normalized;
                // En Mixamo LeftHand, Cross(handFwd, across) apunta al dorso/exterior; el eje que cierra los dedos hacia la palma es +/- across
                // Verificamos con el pulgar/mano del arma hacia donde doblan las falanges reales
                curlAxis = chain.isLeft ? across : -across;
            }

            for (int i = 0; i < chain.fingers.Count; i++)
            {
                var fp = chain.fingers[i];
                Vector3 sDir = fp.soldierChild.position - fp.soldierBone.position;
                Vector3 wDir = fp.weaponChild.position - fp.weaponBone.position;
                if (sDir.sqrMagnitude > 1e-8f && wDir.sqrMagnitude > 1e-8f)
                {
                    fp.soldierBone.rotation = Quaternion.FromToRotation(sDir.normalized, wDir.normalized) * fp.soldierBone.rotation;

                    if (curlAxis.sqrMagnitude > 1e-5f)
                    {
                        float extraCurl = 0f;
                        if (isRifle)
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
                        else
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
                    else if (!isRifle && weaponMain != null)
                    {
                        ProjectPhalanxOutsidePistol(fp, chain.isLeft, weaponMain);
                    }
                }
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

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root == null) return null;
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform res = FindChildRecursive(root.GetChild(i), targetName);
                if (res != null) return res;
            }
            return null;
        }
    }
}
