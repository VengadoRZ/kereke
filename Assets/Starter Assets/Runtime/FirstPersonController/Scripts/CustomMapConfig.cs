using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Componente para configurar fácilmente mapas personalizados o plantillas grandes en el Inspector.
    /// Solo añade este componente al objeto raíz de tu mapa y asigna sus spawns/sitios (o deja que los detecte por nombre).
    /// </summary>
    public class CustomMapConfig : MonoBehaviour
    {
        [Header("Nombre en el Menú Principal")]
        public string mapDisplayName = "Mapa 3 - Plantilla Grande";

        [Header("Puntos Clave del Mapa (hijos del mapa)")]
        public Transform spawnT;
        public Transform spawnCT;
        public Transform bombSiteA;
        public Transform bombSiteB;

        [Header("Ajustes de Partida y Escala")]
        public bool enableBombMode = true;
        public float roundDuration = 115f;
        public float c4ExplosionRadius = 46f;
        public float c4LethalRadius = 15f;
        public float radarRange = 36f;

        [Header("Límites Automáticos para Bots")]
        public bool autoBoundsFromColliders = true;
        public float minX = -43f;
        public float maxX = 43f;
        public float minZ = -33f;
        public float maxZ = 33f;

        public void ResolveDefaultChildAnchors()
        {
            if (spawnT == null) spawnT = FindAnchor("Spawn_T", "Tactic_Spawn_T");
            if (spawnCT == null) spawnCT = FindAnchor("Spawn_CT", "Tactic_Spawn_CT");
            if (bombSiteA == null) bombSiteA = FindAnchor("Site_A", "BombSite_A", "Tactic_Site_A");
            if (bombSiteB == null) bombSiteB = FindAnchor("Site_B", "BombSite_B", "Tactic_Site_B");
        }

        private Transform FindAnchor(params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                var found = transform.Find(names[i]);
                if (found != null) return found;
            }
            return null;
        }

        public void ComputePlayableBounds(out float bMinX, out float bMaxX, out float bMinZ, out float bMaxZ)
        {
            if (!autoBoundsFromMapValid(out bMinX, out bMaxX, out bMinZ, out bMaxZ))
            {
                bMinX = minX;
                bMaxX = maxX;
                bMinZ = minZ;
                bMaxZ = maxZ;
            }
        }

        private bool autoBoundsFromMapValid(out float bMinX, out float bMaxX, out float bMinZ, out float bMaxZ)
        {
            bMinX = bMaxX = bMinZ = bMaxZ = 0f;
            if (!autoBoundsFromColliders) return false;

            var cols = GetComponentsInChildren<Collider>(true);
            if (cols == null || cols.Length == 0) return false;

            float widestArea = -1f;
            Bounds bestFloorBounds = default;
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] == null || cols[i].isTrigger) continue;
                Bounds b = cols[i].bounds;
                float area = b.size.x * b.size.z;
                if (area > widestArea && b.size.x >= 6f && b.size.z >= 6f)
                {
                    widestArea = area;
                    bestFloorBounds = b;
                }
            }

            if (widestArea <= 0f) return false;

            float margin = 1.6f;
            bMinX = bestFloorBounds.min.x + margin;
            bMaxX = bestFloorBounds.max.x - margin;
            bMinZ = bestFloorBounds.min.z + margin;
            bMaxZ = bestFloorBounds.max.z - margin;
            if (bMaxX <= bMinX || bMaxZ <= bMinZ) return false;
            return true;
        }
    }
}
