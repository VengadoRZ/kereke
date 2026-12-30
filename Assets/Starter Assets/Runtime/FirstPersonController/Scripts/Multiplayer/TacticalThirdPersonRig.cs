using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Pose compartida de 3.ª persona (postura erguida de torso/cuello/cabeza, IK de ambos brazos,
    /// agarre de dedos y anclaje del arma) usada por BotAgent, NetworkBotAvatar y NetworkPlayerAvatar
    /// para que Host, Clientes y Bots se vean exactamente igual desde cualquier pantalla.
    /// </summary>
    public class TacticalThirdPersonRig
    {
        private struct FingerBone
        {
            public Transform bone;
            public Transform child;
            public bool isThumb;
            public bool isIndex;
            public int segment;
            public Vector3 curlLocalAxis;
        }

        private Transform _hips;
        private Vector3 _defaultHipsLocalPos;
        private Transform _head;
        private Transform _jaw;
        private Transform _neck;
        private Transform _neck1;
        private Vector3 _neck1BaseLocalPos;
        private bool _seatSwatHead;
        private Transform _spine;
        private Transform _spine2;

        private Transform _rightShoulder;
        private Transform _rightArm;
        private Transform _rightForeArm;
        private Transform _rightHand;
        private Transform _rightIdx1;
        private Transform _rightMid1;
        private Transform _rightPnk1;

        private Transform _leftShoulder;
        private Transform _leftArm;
        private Transform _leftForeArm;
        private Transform _leftHand;
        private Transform _leftIdx1;
        private Transform _leftMid1;
        private Transform _leftPnk1;

        private readonly List<FingerBone> _rightFingers = new List<FingerBone>(16);
        private readonly List<FingerBone> _leftFingers = new List<FingerBone>(16);

        public Transform HeadBone => _head;
        public Transform RightHandBone => _rightHand;

        public void BindFromVisual(GameObject visualRoot)
        {
            _hips = null;
            _head = null;
            _jaw = null;
            _neck = null;
            _neck1 = null;
            _spine = null;
            _spine2 = null;
            _seatSwatHead = false;

            _rightShoulder = _rightArm = _rightForeArm = _rightHand = _rightIdx1 = _rightMid1 = _rightPnk1 = null;
            _leftShoulder = _leftArm = _leftForeArm = _leftHand = _leftIdx1 = _leftMid1 = _leftPnk1 = null;
            _rightFingers.Clear();
            _leftFingers.Clear();

            if (visualRoot == null) return;
            Transform root = visualRoot.transform;

            _hips = FindBoneExactOrContaining(root, "Hips");
            _defaultHipsLocalPos = _hips != null ? _hips.localPosition : Vector3.zero;
            _head = FindBoneExactOrContaining(root, "Head");
            _jaw = FindBoneExactOrContaining(root, "Jaw");
            _neck = FindBoneExactOrContaining(root, "Neck");
            _neck1 = FindBoneExactOrContaining(root, "Neck1");
            _spine = FindBoneExactOrContaining(root, "Spine");
            _spine2 = FindBoneExactOrContaining(root, "Spine2");

            if (_neck1 != null)
            {
                foreach (var smr in visualRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smr.name.IndexOf("Soldier_head", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _seatSwatHead = true;
                        _neck1BaseLocalPos = _neck1.localPosition;
                        break;
                    }
                }
            }

            _rightShoulder = FindBoneExactOrContaining(root, "RightShoulder");
            _rightArm = FindBoneExactOrContaining(root, "RightArm");
            _rightForeArm = FindBoneExactOrContaining(root, "RightForeArm");
            _rightHand = FindBoneExactOrContaining(root, "RightHand");
            _rightIdx1 = FindBoneExactOrContaining(root, "RightHandIndex1");
            _rightMid1 = FindBoneExactOrContaining(root, "RightHandMiddle1");
            _rightPnk1 = FindBoneExactOrContaining(root, "RightHandPinky1");

            _leftShoulder = FindBoneExactOrContaining(root, "LeftShoulder");
            _leftArm = FindBoneExactOrContaining(root, "LeftArm");
            _leftForeArm = FindBoneExactOrContaining(root, "LeftForeArm");
            _leftHand = FindBoneExactOrContaining(root, "LeftHand");
            _leftIdx1 = FindBoneExactOrContaining(root, "LeftHandIndex1");
            _leftMid1 = FindBoneExactOrContaining(root, "LeftHandMiddle1");
            _leftPnk1 = FindBoneExactOrContaining(root, "LeftHandPinky1");

            CollectFingers(_rightHand, _rightIdx1, _rightMid1, _rightPnk1, false, _rightFingers);
            CollectFingers(_leftHand, _leftIdx1, _leftMid1, _leftPnk1, true, _leftFingers);
        }

        public void ApplyPosture(Transform ownerTransform, float aimPitchDeg, Vector3? desiredHeadHorizOverride = null)
        {
            if (_hips != null)
            {
                Vector3 hPos = _hips.localPosition;
                hPos.x = _defaultHipsLocalPos.x;
                hPos.z = _defaultHipsLocalPos.z;
                _hips.localPosition = hPos;
            }
            if (_jaw != null)
            {
                _jaw.localRotation = Quaternion.identity;
            }
            if (_head == null || ownerTransform == null) return;

            Vector3 refHoriz = ownerTransform.forward;
            refHoriz.y = 0f;
            if (refHoriz.sqrMagnitude < 1e-4f) refHoriz = Vector3.forward;
            refHoriz.Normalize();
            Vector3 pitchRightAxis = Vector3.Cross(Vector3.up, refHoriz).normalized;

            if (_seatSwatHead && _neck1 != null)
            {
                // Mantener la cabeza unida al hueso base del cuello (sin desplazar posición para evitar huecos)
                _neck1.localPosition = _neck1BaseLocalPos;
            }

            float targetPitchDeg = Mathf.Clamp(aimPitchDeg, -32f, 32f);

            // Alinear cadera y torso con la dirección de apuntado para eliminar el giro lateral (~60°) de idle aiming.fbx
            if (_rightArm != null && _leftArm != null && (_hips != null || _spine != null))
            {
                Vector3 shoulderSpan = _rightArm.position - _leftArm.position;
                shoulderSpan.y = 0f;
                if (shoulderSpan.sqrMagnitude > 1e-4f)
                {
                    Vector3 curChestFwd = Vector3.Cross(shoulderSpan.normalized, Vector3.up).normalized;
                    Vector3 targetChestFwd = Quaternion.AngleAxis(10f, Vector3.up) * refHoriz;
                    float chestYawErr = Mathf.Clamp(Vector3.SignedAngle(curChestFwd, targetChestFwd, Vector3.up), -110f, 110f);
                    if (Mathf.Abs(chestYawErr) > 0.5f)
                    {
                        if (_hips != null && _spine != null)
                        {
                            _hips.rotation = Quaternion.AngleAxis(chestYawErr * 0.55f, Vector3.up) * _hips.rotation;
                            _spine.rotation = Quaternion.AngleAxis(chestYawErr * 0.45f, Vector3.up) * _spine.rotation;
                        }
                        else if (_hips != null)
                        {
                            _hips.rotation = Quaternion.AngleAxis(chestYawErr, Vector3.up) * _hips.rotation;
                        }
                        else
                        {
                            _spine.rotation = Quaternion.AngleAxis(chestYawErr, Vector3.up) * _spine.rotation;
                        }
                    }
                }
            }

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
                _spine2.rotation = Quaternion.AngleAxis(-6f, s2Axis) * _spine2.rotation;
            }

            if (_neck != null)
            {
                Vector3 neckFwdHoriz = new Vector3(_neck.forward.x, 0f, _neck.forward.z);
                Vector3 neckAxis = neckFwdHoriz.sqrMagnitude > 1e-4f
                    ? Vector3.Cross(Vector3.up, neckFwdHoriz.normalized).normalized
                    : pitchRightAxis;
                float neckCurPitch = Mathf.Asin(Mathf.Clamp(_neck.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
                float targetNeckPitch = _seatSwatHead ? 2f : 0f;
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

            Vector3 desiredHeadHoriz = refHoriz;
            if (desiredHeadHorizOverride.HasValue)
            {
                Vector3 ov = desiredHeadHorizOverride.Value;
                ov.y = 0f;
                if (ov.sqrMagnitude > 1e-4f)
                {
                    ov.Normalize();
                    float clampedOffset = Mathf.Clamp(Vector3.SignedAngle(refHoriz, ov, Vector3.up), -28f, 28f);
                    desiredHeadHoriz = Quaternion.AngleAxis(clampedOffset, Vector3.up) * refHoriz;
                }
            }

            Vector3 headHoriz = new Vector3(_head.forward.x, 0f, _head.forward.z);
            if (headHoriz.sqrMagnitude < 1e-4f) headHoriz = desiredHeadHoriz;
            else
            {
                float headYawErr = Vector3.SignedAngle(headHoriz.normalized, desiredHeadHoriz, Vector3.up);
                if (Mathf.Abs(headYawErr) > 0.3f)
                {
                    _head.rotation = Quaternion.AngleAxis(headYawErr, Vector3.up) * _head.rotation;
                }
                headHoriz = desiredHeadHoriz;
            }

            pitchRightAxis = Vector3.Cross(Vector3.up, headHoriz.normalized).normalized;
            float curHeadPitch = Mathf.Asin(Mathf.Clamp(_head.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            float headLift = targetPitchDeg - curHeadPitch;
            if (Mathf.Abs(headLift) > 0.2f)
            {
                _head.rotation = Quaternion.AngleAxis(-headLift, pitchRightAxis) * _head.rotation;
            }
        }

        public enum HeldItemPose
        {
            Unarmed,
            Rifle,
            Pistol,
            OneHandTool,
            TwoHandBomb
        }

        public void ApplyWeaponAndArmIK(Transform ownerTransform, GameObject activeGun, bool hasRifle, float aimPitchDeg)
        {
            ApplyWeaponAndArmIK(ownerTransform, activeGun, hasRifle ? HeldItemPose.Rifle : HeldItemPose.Pistol, aimPitchDeg);
        }

        public void ApplyWeaponAndArmIK(Transform ownerTransform, GameObject activeGun, HeldItemPose pose, float aimPitchDeg)
        {
            if (ownerTransform == null) return;

            Vector3 horizFwd = ownerTransform.forward;
            horizFwd.y = 0f;
            if (horizFwd.sqrMagnitude < 1e-4f) horizFwd = Vector3.forward;
            horizFwd.Normalize();

            float clampedPitch = Mathf.Clamp(aimPitchDeg, -32f, 32f);
            Vector3 aimRight = Vector3.Cross(Vector3.up, horizFwd).normalized;
            Vector3 aimDir = Quaternion.AngleAxis(-clampedPitch, aimRight) * horizFwd;
            aimDir.Normalize();
            ApplyWeaponAndArmIK(ownerTransform, activeGun, pose, aimDir);
        }

        public void ApplyWeaponAndArmIK(Transform ownerTransform, GameObject activeGun, bool hasRifle, Vector3 aimDir)
        {
            ApplyWeaponAndArmIK(ownerTransform, activeGun, hasRifle ? HeldItemPose.Rifle : HeldItemPose.Pistol, aimDir);
        }

        public void ApplyWeaponAndArmIK(Transform ownerTransform, GameObject activeGun, HeldItemPose pose, Vector3 aimDir)
        {
            if (ownerTransform == null) return;

            if (aimDir.sqrMagnitude < 1e-4f) aimDir = ownerTransform.forward;
            aimDir.Normalize();
            Vector3 horizFwd = new Vector3(aimDir.x, 0f, aimDir.z);
            if (horizFwd.sqrMagnitude < 1e-4f)
            {
                horizFwd = ownerTransform.forward;
                horizFwd.y = 0f;
                if (horizFwd.sqrMagnitude < 1e-4f) horizFwd = Vector3.forward;
            }
            horizFwd.Normalize();

            Vector3 aimRight = Vector3.Cross(Vector3.up, horizFwd).normalized;
            Vector3 aimUp = Vector3.Cross(aimDir, aimRight).normalized;

            Vector3 shoulderCenter = (_rightArm != null && _leftArm != null)
                ? (_rightArm.position + _leftArm.position) * 0.5f
                : (ownerTransform.position + Vector3.up * 1.42f);

            Vector3 chestLow = _spine != null
                ? _spine.position + horizFwd * 0.05f
                : (ownerTransform.position + Vector3.up * 1.05f + horizFwd * 0.05f);
            Vector3 chestHigh = _spine2 != null
                ? _spine2.position + horizFwd * 0.07f
                : (ownerTransform.position + Vector3.up * 1.34f + horizFwd * 0.07f);

            if (activeGun == null || pose == HeldItemPose.Unarmed)
            {
                Vector3 rHandIdle = shoulderCenter + horizFwd * 0.24f + aimRight * 0.19f - Vector3.up * 0.22f;
                Vector3 lHandIdle = shoulderCenter + horizFwd * 0.20f - aimRight * 0.19f - Vector3.up * 0.24f;
                SolveArmIK(_rightShoulder, _rightArm, _rightForeArm, _rightHand, _rightIdx1, _rightMid1, _rightPnk1,
                    rHandIdle, aimUp, -aimRight, false, (-aimUp * 0.85f + aimRight * 0.45f - horizFwd * 0.15f).normalized, chestLow, chestHigh);
                SolveArmIK(_leftShoulder, _leftArm, _leftForeArm, _leftHand, _leftIdx1, _leftMid1, _leftPnk1,
                    lHandIdle, aimUp, aimRight, true, (-aimUp * 0.85f - aimRight * 0.45f - horizFwd * 0.15f).normalized, chestLow, chestHigh);
                ApplyFingerGrip(_rightHand, _rightIdx1, _rightMid1, _rightPnk1, _rightFingers, false, false);
                ApplyFingerGrip(_leftHand, _leftIdx1, _leftMid1, _leftPnk1, _leftFingers, true, false);
                return;
            }

            if (pose == HeldItemPose.OneHandTool)
            {
                Vector3 rHandPos = shoulderCenter + aimDir * 0.40f + aimRight * 0.15f - Vector3.up * 0.05f;
                Vector3 rUp = (aimUp * 0.94f + aimDir * 0.34f).normalized;
                Vector3 rPalm = -aimRight;

                Vector3 lHandPos = shoulderCenter + horizFwd * 0.22f - aimRight * 0.18f - Vector3.up * 0.16f;
                Vector3 lUp = aimUp;
                Vector3 lPalm = aimRight;

                SolveArmIK(_rightShoulder, _rightArm, _rightForeArm, _rightHand, _rightIdx1, _rightMid1, _rightPnk1,
                    rHandPos, rUp, rPalm, false, (-aimUp * 0.78f + aimRight * 0.52f - aimDir * 0.14f).normalized, chestLow, chestHigh);
                SolveArmIK(_leftShoulder, _leftArm, _leftForeArm, _leftHand, _leftIdx1, _leftMid1, _leftPnk1,
                    lHandPos, lUp, lPalm, true, (-aimUp * 0.82f - aimRight * 0.48f - horizFwd * 0.16f).normalized, chestLow, chestHigh);

                ApplyFingerGrip(_rightHand, _rightIdx1, _rightMid1, _rightPnk1, _rightFingers, false, true);
                ApplyFingerGrip(_leftHand, _leftIdx1, _leftMid1, _leftPnk1, _leftFingers, true, false);

                Vector3 rGrip = (_rightHand != null && _rightMid1 != null)
                    ? Vector3.Lerp(_rightHand.position, _rightMid1.position, 0.42f)
                    : rHandPos;
                Quaternion itemRot = Quaternion.LookRotation((aimDir * 0.85f + aimUp * 0.52f).normalized, aimUp);
                activeGun.transform.rotation = itemRot;
                activeGun.transform.position = rGrip + itemRot * new Vector3(-0.01f, 0.01f, 0.01f);
            }
            else if (pose == HeldItemPose.TwoHandBomb)
            {
                Vector3 c4Center = shoulderCenter + aimDir * 0.38f - Vector3.up * 0.08f;
                Vector3 rHandPos = c4Center + aimRight * 0.11f;
                Vector3 lHandPos = c4Center - aimRight * 0.11f;
                Vector3 handUp = (aimUp * 0.88f + aimDir * 0.48f).normalized;

                SolveArmIK(_rightShoulder, _rightArm, _rightForeArm, _rightHand, _rightIdx1, _rightMid1, _rightPnk1,
                    rHandPos, handUp, -aimRight, false, (-aimUp * 0.78f + aimRight * 0.52f - aimDir * 0.12f).normalized, chestLow, chestHigh);
                SolveArmIK(_leftShoulder, _leftArm, _leftForeArm, _leftHand, _leftIdx1, _leftMid1, _leftPnk1,
                    lHandPos, handUp, aimRight, true, (-aimUp * 0.78f - aimRight * 0.52f - aimDir * 0.12f).normalized, chestLow, chestHigh);

                ApplyFingerGrip(_rightHand, _rightIdx1, _rightMid1, _rightPnk1, _rightFingers, false, false);
                ApplyFingerGrip(_leftHand, _leftIdx1, _leftMid1, _leftPnk1, _leftFingers, true, false);

                Quaternion c4Rot = Quaternion.LookRotation((aimDir * 0.65f - aimUp * 0.76f).normalized, (aimUp * 0.76f + aimDir * 0.65f).normalized);
                activeGun.transform.rotation = c4Rot;
                activeGun.transform.position = c4Center;
            }
            else if (pose == HeldItemPose.Rifle)
            {
                Vector3 gunFwd = (aimDir * 0.994f - aimRight * 0.11f).normalized;
                Quaternion gunRot = Quaternion.LookRotation(gunFwd, aimUp);

                // Mano trasera (derecha) desplazada un poco más hacia la derecha sobre el pistolete
                Vector3 rHandPos = shoulderCenter + aimDir * 0.30f + aimRight * 0.135f - Vector3.up * 0.050f;
                Vector3 rUp = (aimUp * 0.95f + gunFwd * 0.31f).normalized;
                Vector3 rPalm = -aimRight;

                // Mano delantera (izquierda) fija bajo el guardamanos
                Vector3 lHandPos = shoulderCenter + aimDir * 0.52f - aimRight * 0.008f - Vector3.up * 0.042f;
                Vector3 lUp = (gunFwd * 0.88f + aimUp * 0.47f).normalized;
                Vector3 lPalm = (aimUp * 0.86f + aimRight * 0.51f).normalized;

                SolveArmIK(_rightShoulder, _rightArm, _rightForeArm, _rightHand, _rightIdx1, _rightMid1, _rightPnk1,
                    rHandPos, rUp, rPalm, false, (-aimUp * 0.74f + aimRight * 0.54f - aimDir * 0.12f).normalized, chestLow, chestHigh);
                SolveArmIK(_leftShoulder, _leftArm, _leftForeArm, _leftHand, _leftIdx1, _leftMid1, _leftPnk1,
                    lHandPos, lUp, lPalm, true, (-aimUp * 0.74f - aimRight * 0.54f - aimDir * 0.12f).normalized, chestLow, chestHigh);

                ApplyFingerGrip(_rightHand, _rightIdx1, _rightMid1, _rightPnk1, _rightFingers, false, true);
                ApplyFingerGrip(_leftHand, _leftIdx1, _leftMid1, _leftPnk1, _leftFingers, true, true);

                Vector3 rGrip = (_rightHand != null && _rightMid1 != null)
                    ? Vector3.Lerp(_rightHand.position, _rightMid1.position, 0.45f)
                    : rHandPos;
                activeGun.transform.rotation = gunRot;
                activeGun.transform.position = rGrip + gunRot * new Vector3(-0.026f, 0.018f, 0.070f);
            }
            else
            {
                // Pistola: palma derecha en el costado derecho, palma izquierda mirando hacia la empuñadura (+X) sin inclinar muñecas hacia abajo
                Vector3 rHandPos = shoulderCenter + aimDir * 0.50f + aimRight * 0.018f + Vector3.up * 0.025f;
                Vector3 rUp = (aimUp * 0.99f - aimDir * 0.12f).normalized;
                Vector3 rPalm = -aimRight;

                Vector3 lHandPos = shoulderCenter + aimDir * 0.495f - aimRight * 0.036f + Vector3.up * 0.017f;
                Vector3 lUp = (aimUp * 0.99f - aimDir * 0.12f).normalized;
                Vector3 lPalm = (aimRight * 0.96f - aimDir * 0.28f).normalized;

                SolveArmIK(_rightShoulder, _rightArm, _rightForeArm, _rightHand, _rightIdx1, _rightMid1, _rightPnk1,
                    rHandPos, rUp, rPalm, false, (-aimUp * 0.74f + aimRight * 0.54f - aimDir * 0.14f).normalized, chestLow, chestHigh);
                SolveArmIK(_leftShoulder, _leftArm, _leftForeArm, _leftHand, _leftIdx1, _leftMid1, _leftPnk1,
                    lHandPos, lUp, lPalm, true, (-aimUp * 0.74f - aimRight * 0.54f - aimDir * 0.14f).normalized, chestLow, chestHigh);

                ApplyFingerGrip(_rightHand, _rightIdx1, _rightMid1, _rightPnk1, _rightFingers, false, false);
                ApplyFingerGrip(_leftHand, _leftIdx1, _leftMid1, _leftPnk1, _leftFingers, true, false);

                Vector3 rGrip = (_rightHand != null && _rightMid1 != null)
                    ? Vector3.Lerp(_rightHand.position, _rightMid1.position, 0.45f)
                    : rHandPos;
                Quaternion gunRot = Quaternion.LookRotation(aimDir, aimUp);
                activeGun.transform.rotation = gunRot;
                activeGun.transform.position = rGrip + gunRot * new Vector3(-0.014f, 0.020f, 0.008f);
            }
        }

        private static void CollectFingers(
            Transform hand,
            Transform idx1,
            Transform mid1,
            Transform pnk1,
            bool isLeft,
            List<FingerBone> list)
        {
            list.Clear();
            if (hand == null) return;
            string[] names = { "Thumb", "Index", "Middle", "Ring", "Pinky" };
            Transform[] children = hand.GetComponentsInChildren<Transform>(true);
            for (int f = 0; f < names.Length; f++)
            {
                string fName = names[f];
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
                    list.Add(new FingerBone
                    {
                        bone = b,
                        child = b.childCount > 0 ? b.GetChild(0) : null,
                        isThumb = fName == "Thumb",
                        isIndex = fName == "Index",
                        segment = seg,
                        curlLocalAxis = Vector3.right
                    });
                }
            }

            if (idx1 == null || mid1 == null || pnk1 == null || list.Count == 0) return;

            // Calibrar eje local exacto de flexión hacia la palma en la instancia viva (funciona igual en mixamorig: y swat:)
            Vector3 handFwd = (mid1.position - hand.position).normalized;
            Vector3 knuckleUp = (idx1.position - pnk1.position).normalized;
            Vector3 palmDir = ((isLeft ? -1f : 1f) * Vector3.Cross(handFwd, knuckleUp)).normalized;
            Vector3 thumbDir = (palmDir * 0.72f + handFwd * 0.69f).normalized;

            var savedRots = new Quaternion[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                savedRots[i] = list[i].bone.localRotation;
                list[i].bone.localRotation = Quaternion.identity;
            }

            Vector3[] candidates =
            {
                Vector3.right, -Vector3.right,
                Vector3.up, -Vector3.up,
                Vector3.forward, -Vector3.forward
            };

            for (int i = 0; i < list.Count; i++)
            {
                var fp = list[i];
                if (fp.child == null) continue;
                Vector3 d0 = (fp.child.position - fp.bone.position).normalized;
                Vector3 targetDir = fp.isThumb ? thumbDir : palmDir;
                float bestScore = -10f;
                Vector3 bestAxis = Vector3.right;
                for (int c = 0; c < candidates.Length; c++)
                {
                    fp.bone.localRotation = Quaternion.AngleAxis(45f, candidates[c]);
                    Vector3 d1 = (fp.child.position - fp.bone.position).normalized;
                    if (Vector3.Dot(d1, d0) > 0.92f) continue; // ignorar eje longitudinal (roll)
                    float score = Vector3.Dot(d1 - d0, targetDir);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestAxis = candidates[c];
                    }
                }
                fp.bone.localRotation = Quaternion.identity;
                fp.curlLocalAxis = bestAxis;
                list[i] = fp;
            }

            for (int i = 0; i < list.Count; i++)
            {
                list[i].bone.localRotation = savedRots[i];
            }
        }

        private static void SolveArmIK(
            Transform shoulder,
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
            Vector3 poleDir,
            Vector3 chestLow,
            Vector3 chestHigh)
        {
            if (upper == null || lower == null || hand == null) return;

            float abLen = Vector3.Distance(upper.position, lower.position);
            float bcLen = Vector3.Distance(lower.position, hand.position);
            if (abLen < 0.05f || bcLen < 0.05f) return;

            if (shoulder != null)
            {
                float reachLimit = (abLen + bcLen) * 0.78f;
                float distFromUpper = Vector3.Distance(upper.position, targetPos);
                if (distFromUpper > reachLimit)
                {
                    Vector3 curShoulderDir = (upper.position - shoulder.position).normalized;
                    Vector3 desiredShoulderDir = (targetPos - shoulder.position).normalized;
                    if (curShoulderDir.sqrMagnitude > 1e-6f && desiredShoulderDir.sqrMagnitude > 1e-6f)
                    {
                        Quaternion pull = Quaternion.FromToRotation(curShoulderDir, desiredShoulderDir);
                        float t = Mathf.Clamp01((distFromUpper - reachLimit) / 0.16f) * 0.65f;
                        shoulder.rotation = Quaternion.Slerp(Quaternion.identity, pull, t) * shoulder.rotation;
                    }
                }
            }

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

            // Evitar que el codo o antebrazo atraviesen el pecho/chaleco
            Vector3 seg = chestHigh - chestLow;
            float segLenSq = seg.sqrMagnitude;
            float tProj = segLenSq > 1e-6f ? Mathf.Clamp01(Vector3.Dot(newBPos - chestLow, seg) / segLenSq) : 0.5f;
            Vector3 closestOnChest = chestLow + seg * tProj;
            Vector3 fromChest = newBPos - closestOnChest;
            float chestRadius = 0.21f;
            if (fromChest.magnitude < chestRadius)
            {
                Vector3 pushDir = fromChest.sqrMagnitude > 1e-5f ? fromChest.normalized : poleDir.normalized;
                Vector3 desiredB = closestOnChest + pushDir * chestRadius;
                Vector3 radialPerp = Vector3.ProjectOnPlane(desiredB - aPos, dirAC);
                if (radialPerp.sqrMagnitude > 1e-6f)
                {
                    newBPos = aPos + (dirAC * Mathf.Cos(angleA) + radialPerp.normalized * Mathf.Sin(angleA)) * abLen;
                }
            }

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
                Vector3 targetPalmOrtho = desiredPalmDir.normalized;
                Vector3 targetUpOrtho = Vector3.ProjectOnPlane(desiredKnuckleUp, targetPalmOrtho);
                if (targetUpOrtho.sqrMagnitude < 1e-5f) targetUpOrtho = desiredKnuckleUp;
                targetUpOrtho.Normalize();

                if (desiredLowerDir.sqrMagnitude > 1e-6f)
                {
                    Vector3 curKnuckleProj = Vector3.ProjectOnPlane(idx1.position - pnk1.position, desiredLowerDir);
                    Vector3 tgtKnuckleProj = Vector3.ProjectOnPlane(targetUpOrtho, desiredLowerDir);
                    if (curKnuckleProj.sqrMagnitude > 1e-5f && tgtKnuckleProj.sqrMagnitude > 1e-5f)
                    {
                        float twist = Mathf.Clamp(Vector3.SignedAngle(curKnuckleProj.normalized, tgtKnuckleProj.normalized, desiredLowerDir) * 0.45f, -35f, 35f);
                        lower.rotation = Quaternion.AngleAxis(twist, desiredLowerDir) * lower.rotation;
                    }
                }

                Vector3 curFwd = (mid1.position - hand.position).normalized;
                Vector3 curUp = (idx1.position - pnk1.position).normalized;
                Vector3 curPalm = isLeft ? -Vector3.Cross(curFwd, curUp) : Vector3.Cross(curFwd, curUp);
                if (curFwd.sqrMagnitude > 1e-5f && curPalm.sqrMagnitude > 1e-5f)
                {
                    Vector3 targetFwd = isLeft
                        ? Vector3.Cross(targetPalmOrtho, targetUpOrtho).normalized
                        : Vector3.Cross(targetUpOrtho, targetPalmOrtho).normalized;

                    if (targetFwd.sqrMagnitude > 1e-5f)
                    {
                        Quaternion curFrame = Quaternion.LookRotation(curFwd, curPalm.normalized);
                        Quaternion tgtFrame = Quaternion.LookRotation(targetFwd, targetPalmOrtho);
                        hand.rotation = tgtFrame * Quaternion.Inverse(curFrame) * hand.rotation;
                    }
                }
            }
        }

        private static void ApplyFingerGrip(
            Transform hand,
            Transform idx1,
            Transform mid1,
            Transform pnk1,
            List<FingerBone> fingers,
            bool isLeft,
            bool hasRifle)
        {
            if (hand == null || fingers.Count == 0) return;

            for (int i = 0; i < fingers.Count; i++)
            {
                var fp = fingers[i];
                if (fp.bone == null) continue;

                if (fp.isThumb)
                {
                    float thumbDeg = (isLeft && !hasRifle)
                        ? (fp.segment == 1 ? 14f : (fp.segment == 2 ? 16f : 10f))
                        : (fp.segment == 1 ? 16f : (fp.segment == 2 ? 18f : 12f));
                    fp.bone.localRotation = Quaternion.AngleAxis(thumbDeg, fp.curlLocalAxis);
                }
                else
                {
                    float flexDeg = isLeft
                        ? (hasRifle
                            ? (fp.segment == 1 ? 48f : (fp.segment == 2 ? 70f : 48f))
                            : (fp.segment == 1 ? 62f : (fp.segment == 2 ? 84f : 56f)))
                        : (fp.isIndex
                            ? (fp.segment == 1 ? 58f : (fp.segment == 2 ? 84f : 56f))
                            : (fp.segment == 1 ? 66f : (fp.segment == 2 ? 88f : 60f)));
                    fp.bone.localRotation = Quaternion.AngleAxis(flexDeg, fp.curlLocalAxis);
                }
            }
        }

        private static Transform FindBoneExactOrContaining(Transform root, string part)
        {
            if (root == null) return null;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name.Equals(part, System.StringComparison.OrdinalIgnoreCase) ||
                    all[i].name.EndsWith(":" + part, System.StringComparison.OrdinalIgnoreCase))
                {
                    return all[i];
                }
            }
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0) return all[i];
            }
            return null;
        }
    }
}
