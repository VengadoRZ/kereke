using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Volumen disparador para escaleras verticales (p. ej. func_ladder en cs_mansion y de_inferno).
    /// Permite subir o bajar caminando con W/S y salir suavemente al llegar arriba.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class TacticalLadder : MonoBehaviour
    {
        public static readonly List<TacticalLadder> ActiveLadders = new List<TacticalLadder>();

        private BoxCollider _box;

        private void Awake()
        {
            _box = GetComponent<BoxCollider>();
            if (_box != null) _box.isTrigger = true;
        }

        private void OnEnable()
        {
            if (_box == null) _box = GetComponent<BoxCollider>();
            if (_box != null) _box.isTrigger = true;
            if (!ActiveLadders.Contains(this)) ActiveLadders.Add(this);
        }

        private void OnDisable()
        {
            ActiveLadders.Remove(this);
        }

        public Bounds WorldBounds => _box != null ? _box.bounds : new Bounds(transform.position, Vector3.one);
        public float TopY => WorldBounds.max.y;
        public float BottomY => WorldBounds.min.y;

        public bool OverlapsPlayer(Vector3 playerPos, float radius, float height)
        {
            if (_box == null || !isActiveAndEnabled) return false;
            Bounds b = _box.bounds;
            float r = Mathf.Max(0.25f, radius);
            if (playerPos.x + r < b.min.x || playerPos.x - r > b.max.x) return false;
            if (playerPos.z + r < b.min.z || playerPos.z - r > b.max.z) return false;
            if (playerPos.y + height < b.min.y || playerPos.y > b.max.y) return false;
            return true;
        }

        public static TacticalLadder FindOverlapping(Vector3 playerPos, float radius, float height)
        {
            for (int i = 0; i < ActiveLadders.Count; i++)
            {
                var lad = ActiveLadders[i];
                if (lad != null && lad.OverlapsPlayer(playerPos, radius, height))
                {
                    return lad;
                }
            }
            return null;
        }
    }
}
