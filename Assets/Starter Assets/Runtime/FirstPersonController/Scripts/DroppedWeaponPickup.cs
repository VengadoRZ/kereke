using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Objeto soltado en el suelo (arma, C4, granada o kit de desactivación) al morir o tirarlo,
    /// conservando balas exactas y sincronizándose entre Host y Clientes.
    /// </summary>
    public class DroppedWeaponPickup : MonoBehaviour
    {
        public static readonly List<DroppedWeaponPickup> ActivePickups = new List<DroppedWeaponPickup>();

        public int networkPickupId;
        public bool consumed;
        public int slotNumber;
        public string weaponName;
        public int clipAmmo;
        public int reserveAmmo;
        public float spawnedTime;
        public Transform droppedBy;
        public float ownerBlockUntil;

        public bool CanBePickedUpBy(Transform actor)
        {
            return !consumed && (actor == null || actor != droppedBy || Time.time >= ownerBlockUntil);
        }

        public static DroppedWeaponPickup FindByNetworkId(int id)
        {
            if (id <= 0) return null;
            for (int i = 0; i < ActivePickups.Count; i++)
            {
                var p = ActivePickups[i];
                if (p != null && !p.consumed && p.networkPickupId == id) return p;
            }
            return null;
        }

        public static DroppedWeaponPickup FindActiveDroppedC4()
        {
            for (int i = 0; i < ActivePickups.Count; i++)
            {
                if (ActivePickups[i] != null && !ActivePickups[i].consumed && ActivePickups[i].slotNumber == 4)
                {
                    return ActivePickups[i];
                }
            }
            return null;
        }

        private void OnEnable()
        {
            if (!ActivePickups.Contains(this))
            {
                ActivePickups.Add(this);
            }
        }

        private void OnDisable()
        {
            ActivePickups.Remove(this);
        }

        public static DroppedWeaponPickup Spawn(
            int slotNumber,
            string weaponName,
            int clipAmmo,
            int reserveAmmo,
            GameObject visualTemplate,
            Vector3 worldPos,
            Vector3 tossForward,
            Transform droppedByActor = null,
            float ownerBlockDuration = 0.85f)
        {
            Vector3 fwd = new Vector3(tossForward.x, 0f, tossForward.z);
            float fwdLen = fwd.magnitude;
            Vector3 dir = fwdLen > 1e-4f ? (fwd / fwdLen) : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            float forwardPush = fwdLen > 0.4f ? 0.92f : fwdLen;
            if (forwardPush > 0.3f && Physics.Raycast(worldPos, dir, out RaycastHit fwdHit, forwardPush + 0.15f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (fwdHit.collider != null && fwdHit.collider.GetComponentInParent<ICombatant>() == null && fwdHit.collider.GetComponentInParent<DroppedWeaponPickup>() == null)
                {
                    forwardPush = Mathf.Max(0.25f, fwdHit.distance - 0.25f);
                }
            }
            Vector3 jitter = fwdLen > 0.4f ? side * Random.Range(-0.20f, 0.20f) : Vector3.zero;
            Vector3 spawnXZ = worldPos + dir * forwardPush + jitter;
            float groundY = worldPos.y;
            var hits = Physics.RaycastAll(new Vector3(spawnXZ.x, worldPos.y + 1.2f, spawnXZ.z), Vector3.down, 4.5f, ~0, QueryTriggerInteraction.Ignore);
            float minDist = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                var c = hits[i].collider;
                if (c == null || c.GetComponentInParent<ICombatant>() != null || c.GetComponentInParent<DroppedWeaponPickup>() != null) continue;
                if (hits[i].distance < minDist)
                {
                    minDist = hits[i].distance;
                    groundY = hits[i].point.y;
                }
            }

            bool flatOnFloor = (slotNumber >= 4);
            Vector3 exactPos = new Vector3(spawnXZ.x, groundY + (slotNumber == 4 ? 0.02f : (flatOnFloor ? 0.055f : 0.045f)), spawnXZ.z);
            float randomYaw = Random.Range(0f, 360f);
            Quaternion exactRot = flatOnFloor ? Quaternion.Euler(0f, randomYaw, 0f) : Quaternion.Euler(0f, randomYaw, 88f);

            return SpawnAtExactPose(0, slotNumber, weaponName, clipAmmo, reserveAmmo, visualTemplate, exactPos, exactRot, droppedByActor, ownerBlockDuration);
        }

        public static DroppedWeaponPickup SpawnAtExactPose(
            int networkPickupId,
            int slotNumber,
            string weaponName,
            int clipAmmo,
            int reserveAmmo,
            GameObject visualTemplate,
            Vector3 exactPos,
            Quaternion exactRot,
            Transform droppedByActor = null,
            float ownerBlockDuration = 0.85f)
        {
            if (networkPickupId > 0)
            {
                var existing = FindByNetworkId(networkPickupId);
                if (existing != null) return existing;
            }

            string safeName = string.IsNullOrEmpty(weaponName) ? $"Slot{slotNumber}" : weaponName.Replace(" ", "_");
            var go = new GameObject($"Dropped_{safeName}");
            go.SetActive(false);
            go.transform.SetPositionAndRotation(exactPos, exactRot);

            var pickup = go.AddComponent<DroppedWeaponPickup>();
            pickup.networkPickupId = networkPickupId;
            pickup.consumed = false;
            pickup.slotNumber = slotNumber;
            pickup.weaponName = weaponName;
            pickup.clipAmmo = Mathf.Max(0, clipAmmo);
            pickup.reserveAmmo = Mathf.Max(0, reserveAmmo);
            pickup.spawnedTime = Time.time;
            pickup.droppedBy = droppedByActor;
            pickup.ownerBlockUntil = droppedByActor != null ? (Time.time + ownerBlockDuration) : 0f;

            bool isC4 = (slotNumber == 4);
            bool isGrenade = (slotNumber >= 5 && slotNumber <= 7);
            bool isKit = (slotNumber == 8);

            if (isGrenade)
            {
                var vis = new GameObject("PickupVisual");
                vis.transform.SetParent(go.transform, false);
                GrenadeType gt = slotNumber == 5 ? GrenadeType.HE : (slotNumber == 6 ? GrenadeType.Flash : GrenadeType.Smoke);
                if (!ThrownGrenade.TryBuildGrenadeSkinVisual(gt, vis.transform, 0.19f, Vector3.zero))
                {
                    var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    cap.transform.SetParent(vis.transform, false);
                    cap.transform.localScale = new Vector3(0.08f, 0.08f, 0.08f);
                    var mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                    mat.color = gt == GrenadeType.HE ? new Color(0.24f, 0.34f, 0.18f) : (gt == GrenadeType.Flash ? new Color(0.20f, 0.56f, 0.85f) : new Color(0.45f, 0.48f, 0.52f));
                    cap.GetComponent<Renderer>().sharedMaterial = mat;
                    var col = cap.GetComponent<Collider>();
                    if (col != null) Destroy(col);
                }
            }
            else if (isKit)
            {
                BuildDefuseKitVisual(go.transform);
            }
            else if (visualTemplate != null)
            {
                var vis = Instantiate(visualTemplate, go.transform);
                vis.name = "PickupVisual";
                vis.transform.localPosition = Vector3.zero;
                vis.transform.localRotation = Quaternion.identity;
                vis.SetActive(true);
                if (isC4)
                {
                    foreach (var c in vis.GetComponentsInChildren<Collider>(true))
                    {
                        if (c != null) DestroyImmediate(c);
                    }
                    foreach (var c4Comp in vis.GetComponentsInChildren<C4Bomb>(true))
                    {
                        if (c4Comp != null) DestroyImmediate(c4Comp);
                    }
                }
            }
            else
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.transform.SetParent(go.transform, false);
                box.transform.localScale = isC4
                    ? new Vector3(0.32f, 0.14f, 0.24f)
                    : (slotNumber == 1 ? new Vector3(0.08f, 0.16f, 0.65f) : new Vector3(0.05f, 0.12f, 0.24f));
                if (isC4)
                {
                    var mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                    mat.color = new Color(0.75f, 0.24f, 0.14f);
                    box.GetComponent<Renderer>().sharedMaterial = mat;
                }
                var bc = box.GetComponent<Collider>();
                if (bc != null) Destroy(bc);
            }

            if (isC4)
            {
                var beaconObj = new GameObject("DroppedC4Beacon");
                beaconObj.transform.SetParent(go.transform, false);
                beaconObj.transform.localPosition = new Vector3(0f, 0.24f, 0f);
                var light = beaconObj.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.45f, 0.08f);
                light.range = 2.4f;
                light.intensity = 1.6f;
            }

            go.SetActive(true);
            if (slotNumber == 1 || slotNumber == 2)
            {
                var visTr = go.transform.Find("PickupVisual");
                if (visTr != null)
                {
                    Bounds b = default;
                    bool hasB = false;
                    foreach (var r in visTr.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null) continue;
                        if (!hasB) { b = r.bounds; hasB = true; }
                        else b.Encapsulate(r.bounds);
                    }
                    if (hasB)
                    {
                        visTr.position += (go.transform.position - b.center);
                    }
                }
            }
            return pickup;
        }

        private static void BuildDefuseKitVisual(Transform parent)
        {
            var vis = new GameObject("PickupVisual");
            vis.transform.SetParent(parent, false);
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            var pouchMat = new Material(sh);
            pouchMat.color = new Color(0.14f, 0.28f, 0.48f);
            var metalMat = new Material(sh);
            metalMat.color = new Color(0.70f, 0.75f, 0.80f);

            var pouch = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pouch.transform.SetParent(vis.transform, false);
            pouch.transform.localScale = new Vector3(0.24f, 0.09f, 0.18f);
            pouch.GetComponent<Renderer>().sharedMaterial = pouchMat;
            var c1 = pouch.GetComponent<Collider>();
            if (c1 != null) Destroy(c1);

            var handle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            handle.transform.SetParent(vis.transform, false);
            handle.transform.localPosition = new Vector3(0f, 0.055f, 0.03f);
            handle.transform.localScale = new Vector3(0.16f, 0.03f, 0.06f);
            handle.GetComponent<Renderer>().sharedMaterial = metalMat;
            var c2 = handle.GetComponent<Collider>();
            if (c2 != null) Destroy(c2);
        }
    }
}
