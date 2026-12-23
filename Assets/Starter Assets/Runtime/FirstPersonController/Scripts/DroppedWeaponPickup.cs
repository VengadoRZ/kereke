using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Arma soltada en el suelo al morir o al tirarla/cambiarla, conservando exactamente sus balas actuales y reserva.
    /// </summary>
    public class DroppedWeaponPickup : MonoBehaviour
    {
        public static readonly List<DroppedWeaponPickup> ActivePickups = new List<DroppedWeaponPickup>();

        public int slotNumber;
        public string weaponName;
        public int clipAmmo;
        public int reserveAmmo;
        public float spawnedTime;
        public Transform droppedBy;
        public float ownerBlockUntil;

        public bool CanBePickedUpBy(Transform actor)
        {
            return actor == null || actor != droppedBy || Time.time >= ownerBlockUntil;
        }

        public static DroppedWeaponPickup FindActiveDroppedC4()
        {
            for (int i = 0; i < ActivePickups.Count; i++)
            {
                if (ActivePickups[i] != null && ActivePickups[i].slotNumber == 4)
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
            var go = new GameObject($"Dropped_{weaponName.Replace(" ", "_")}");
            go.SetActive(false);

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
            bool isC4 = (slotNumber == 4);
            go.transform.position = new Vector3(spawnXZ.x, groundY + (isC4 ? 0.02f : 0.045f), spawnXZ.z);
            float randomYaw = Random.Range(0f, 360f);
            go.transform.rotation = isC4 ? Quaternion.Euler(0f, randomYaw, 0f) : Quaternion.Euler(0f, randomYaw, 88f);

            var pickup = go.AddComponent<DroppedWeaponPickup>();
            pickup.slotNumber = slotNumber;
            pickup.weaponName = weaponName;
            pickup.clipAmmo = Mathf.Max(0, clipAmmo);
            pickup.reserveAmmo = Mathf.Max(0, reserveAmmo);
            pickup.spawnedTime = Time.time;
            pickup.droppedBy = droppedByActor;
            pickup.ownerBlockUntil = droppedByActor != null ? (Time.time + ownerBlockDuration) : 0f;

            if (visualTemplate != null)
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
            if (!isC4)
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
    }
}
