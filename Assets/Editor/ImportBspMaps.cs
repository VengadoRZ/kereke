using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace StarterAssets.EditorTools
{
    [InitializeOnLoad]
    public static class ImportBspMaps
    {
        private const string DoneMarkerPath = "Logs/BspMapsImport_v2.txt";
        private const float BspToUnityScale = 0.026f;

        private static readonly HashSet<string> SkipTextures = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "sky", "clip", "origin", "aaatrigger", "hint", "skip", "null", "bevel", "{invisible"
        };

        static ImportBspMaps()
        {
            EditorApplication.delayCall += RunOnceOnLoad;
        }

        private static void RunOnceOnLoad()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (File.Exists(DoneMarkerPath)) return;
            ImportAllMaps();
        }

        [MenuItem("Kereke/Import Inferno & Mansion BSP Maps")]
        public static void ImportAllMaps()
        {
            var sb = new StringBuilder();
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                Debug.LogError("[Kereke] Active scene is invalid.");
                return;
            }

            // Record previously active custom maps so we restore them cleanly
            var prevActiveMaps = new Dictionary<string, bool>();
            foreach (var r in scene.GetRootGameObjects())
            {
                if (r.GetComponent<CustomMapConfig>() != null || r.name == "Map_Tactico" || r.name == "mapa1")
                {
                    prevActiveMaps[r.name] = r.activeSelf;
                    r.SetActive(false);
                }
            }

            try
            {
                EnsureSitePadMaterials(out Material padMat, out Material borderMat);

                var infernoSpec = new MapBuildSpec
                {
                    MapKey = "de_inferno",
                    RootName = "Map_Inferno",
                    DisplayName = "de_inferno (A / B)",
                    BspPath = "Assets/Maps/de_inferno/maps/de_inferno.bsp",
                    RoundDuration = 120f,
                    C4ExplosionRadius = 46f,
                    C4LethalRadius = 15f,
                    RadarRange = 45f,
                    IsHostageMap = false
                };

                var mansionSpec = new MapBuildSpec
                {
                    MapKey = "cs_mansion",
                    RootName = "Map_Mansion",
                    DisplayName = "cs_mansion (A / B)",
                    BspPath = "Assets/Maps/cs_mansion/maps/cs_mansion.bsp",
                    RoundDuration = 120f,
                    C4ExplosionRadius = 42f,
                    C4LethalRadius = 15f,
                    RadarRange = 36f,
                    IsHostageMap = true
                };

                BuildBspMap(infernoSpec, padMat, borderMat, sb);
                BuildBspMap(mansionSpec, padMat, borderMat, sb);
            }
            finally
            {
                // Restore previously active map visibility; leave new maps inactive unless no map was active
                bool anyActive = false;
                foreach (var kv in prevActiveMaps)
                {
                    if (kv.Value) anyActive = true;
                }
                foreach (var r in scene.GetRootGameObjects())
                {
                    if (prevActiveMaps.TryGetValue(r.name, out bool wasActive))
                    {
                        r.SetActive(wasActive);
                    }
                    else if (r.name == "Map_Inferno" || r.name == "Map_Mansion")
                    {
                        r.SetActive(false);
                    }
                }
                if (!anyActive)
                {
                    var dust = GameObject.Find("Map_Dust2");
                    if (dust != null) dust.SetActive(true);
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            if (!EditorApplication.isPlaying)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }

            if (!Directory.Exists("Logs")) Directory.CreateDirectory("Logs");
            File.WriteAllText(DoneMarkerPath, sb.ToString());
            Debug.Log("[Kereke] Importación de de_inferno y cs_mansion completada:\n" + sb);
        }

        private class MapBuildSpec
        {
            public string MapKey;
            public string RootName;
            public string DisplayName;
            public string BspPath;
            public float RoundDuration;
            public float C4ExplosionRadius;
            public float C4LethalRadius;
            public float RadarRange;
            public bool IsHostageMap;
        }

        private class BspEntity
        {
            public string ClassName = "";
            public Dictionary<string, string> Props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            public string Get(string key, string fallback = "")
            {
                return Props.TryGetValue(key, out string v) ? v : fallback;
            }

            public int GetInt(string key, int fallback = 0)
            {
                return Props.TryGetValue(key, out string v) && int.TryParse(v, out int r) ? r : fallback;
            }
        }

        private class BspTexInfo
        {
            public Vector3 VecS;
            public float OffS;
            public Vector3 VecT;
            public float OffT;
            public int MipTexIndex;
            public int Flags;
        }

        private class BspFace
        {
            public ushort PlaneNum;
            public ushort Side;
            public int FirstEdge;
            public short NumEdges;
            public short TexInfo;
        }

        private class BspModel
        {
            public Vector3 Mins;
            public Vector3 Maxs;
            public int FirstFace;
            public int NumFaces;
        }

        private class BspMipTex
        {
            public string Name;
            public int Width;
            public int Height;
            public int Mip0Offset;
            public int Mip3Offset;
            public int AbsPos;
        }

        private class SubMeshBuilder
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Vector2> Uvs = new List<Vector2>();
            public readonly Dictionary<int, List<int>> SubMeshTris = new Dictionary<int, List<int>>();

            public void AddFace(
                int texIdx,
                List<Vector3> unityPositions,
                List<Vector2> faceUvs,
                Vector3 unityNormal)
            {
                if (unityPositions.Count < 3) return;
                if (!SubMeshTris.TryGetValue(texIdx, out List<int> tris))
                {
                    tris = new List<int>();
                    SubMeshTris[texIdx] = tris;
                }

                int baseIdx = Vertices.Count;
                for (int i = 0; i < unityPositions.Count; i++)
                {
                    Vertices.Add(unityPositions[i]);
                    Normals.Add(unityNormal);
                    Uvs.Add(faceUvs[i]);
                }

                // Confirmed mathematically on GoldSrc BSP v30 -> Unity (gx, gz, gy):
                // CW fan (0, i, i+1) gives Cross(v1-v0, v2-v0) aligned with plane normal.
                for (int i = 1; i < unityPositions.Count - 1; i++)
                {
                    tris.Add(baseIdx);
                    tris.Add(baseIdx + i);
                    tris.Add(baseIdx + i + 1);
                }
            }

            public Mesh BuildMeshAsset(string meshName, out List<int> usedTexIndices)
            {
                usedTexIndices = new List<int>(SubMeshTris.Keys);
                usedTexIndices.Sort();

                var mesh = new Mesh { name = meshName };
                if (Vertices.Count > 65000)
                {
                    mesh.indexFormat = IndexFormat.UInt32;
                }

                mesh.SetVertices(Vertices);
                mesh.SetNormals(Normals);
                mesh.SetUVs(0, Uvs);
                mesh.subMeshCount = usedTexIndices.Count;

                for (int s = 0; s < usedTexIndices.Count; s++)
                {
                    mesh.SetTriangles(SubMeshTris[usedTexIndices[s]], s, false);
                }

                mesh.RecalculateBounds();
                return mesh;
            }
        }

        private static void BuildBspMap(MapBuildSpec spec, Material padMat, Material borderMat, StringBuilder sb)
        {
            if (!File.Exists(spec.BspPath))
            {
                sb.AppendLine($"[ERROR] Missing BSP file: {spec.BspPath}");
                return;
            }

            sb.AppendLine($"=== Importing {spec.DisplayName} ===");
            byte[] data = File.ReadAllBytes(spec.BspPath);
            int version = BitConverter.ToInt32(data, 0);
            if (version != 30)
            {
                sb.AppendLine($"[ERROR] Unsupported BSP version {version} in {spec.BspPath}");
                return;
            }

            int[] lumpOff = new int[15];
            int[] lumpLen = new int[15];
            for (int i = 0; i < 15; i++)
            {
                lumpOff[i] = BitConverter.ToInt32(data, 4 + i * 8);
                lumpLen[i] = BitConverter.ToInt32(data, 4 + i * 8 + 4);
            }

            List<BspEntity> entities = ParseEntities(data, lumpOff[0], lumpLen[0]);
            Vector3[] planeNormalsBsp = ParsePlaneNormals(data, lumpOff[1], lumpLen[1]);
            List<BspMipTex> mipTextures = ParseMipTextures(data, lumpOff[2]);
            Vector3[] vertsBsp = ParseVertices(data, lumpOff[3], lumpLen[3]);
            BspTexInfo[] texInfos = ParseTexInfos(data, lumpOff[6], lumpLen[6]);
            BspFace[] faces = ParseFaces(data, lumpOff[7], lumpLen[7]);
            int[] edges = ParseEdges(data, lumpOff[12], lumpLen[12]);
            int[] surfEdges = ParseSurfEdges(data, lumpOff[13], lumpLen[13]);
            BspModel[] models = ParseModels(data, lumpOff[14], lumpLen[14]);

            // Create asset folders
            string mapBaseDir = $"Assets/Maps/{spec.MapKey}";
            string texDir = $"{mapBaseDir}/Textures";
            string matDir = $"{mapBaseDir}/Materials";
            string meshDir = $"{mapBaseDir}/Meshes";
            EnsureFolder(texDir);
            EnsureFolder(matDir);
            EnsureFolder(meshDir);

            // Generate PNGs & Materials per miptex
            Material[] materials = new Material[mipTextures.Count];
            bool[] isTransparent = new bool[mipTextures.Count];
            bool[] isWater = new bool[mipTextures.Count];
            bool[] isSkipTex = new bool[mipTextures.Count];
            var usedSafeNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < mipTextures.Count; i++)
            {
                BspMipTex mt = mipTextures[i];
                string tname = mt.Name ?? $"tex_{i}";
                if (IsSkipTextureName(tname))
                {
                    isSkipTex[i] = true;
                    continue;
                }

                bool cutout = tname.StartsWith("{", StringComparison.Ordinal);
                bool water = tname.StartsWith("!", StringComparison.Ordinal);
                isTransparent[i] = cutout;
                isWater[i] = water;

                string safeName = SanitizeAssetName(tname, i, usedSafeNames);
                string pngPath = $"{texDir}/{safeName}.png";
                string matPath = $"{matDir}/{safeName}.mat";

                Material existingMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (existingMat != null && File.Exists(pngPath))
                {
                    materials[i] = existingMat;
                    continue;
                }

                if (!File.Exists(pngPath))
                {
                    byte[] pngBytes = mt.Mip0Offset > 0
                        ? DecodeBspMipTexToPng(data, mt, cutout, water)
                        : GenerateProceduralTexturePng(tname, Mathf.Clamp(mt.Width > 0 ? mt.Width : 128, 64, 256), Mathf.Clamp(mt.Height > 0 ? mt.Height : 128, 64, 256), cutout, water);
                    File.WriteAllBytes(pngPath, pngBytes);
                }

                AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceUpdate);
                ConfigureTextureImporter(pngPath, cutout || water);
                Texture2D texAsset = AssetDatabase.LoadAssetAtPath<Texture2D>(pngPath);

                Material mat = existingMat;
                if (mat == null)
                {
                    Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                    mat = new Material(lit) { name = safeName };
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                ConfigureMaterial(mat, texAsset, tname, cutout, water);
                EditorUtility.SetDirty(mat);
                materials[i] = mat;
            }

            AssetDatabase.SaveAssets();

            // Map brush model indices to entity definitions
            var modelToEntity = new Dictionary<int, BspEntity>();
            foreach (var ent in entities)
            {
                string mStr = ent.Get("model");
                if (mStr.StartsWith("*") && int.TryParse(mStr.Substring(1), out int mIdx))
                {
                    modelToEntity[mIdx] = ent;
                }
            }

            var solidBuilder = new SubMeshBuilder();
            var detailBuilder = new SubMeshBuilder();

            // Add model 0 (main world geometry)
            AddModelFaces(0, null, models, faces, planeNormalsBsp, vertsBsp, edges, surfEdges, texInfos, mipTextures, isSkipTex, isTransparent, isWater, solidBuilder, detailBuilder);

            // Add brush entities (models 1..N)
            for (int mIdx = 1; mIdx < models.Length; mIdx++)
            {
                modelToEntity.TryGetValue(mIdx, out BspEntity ent);
                if (ShouldSkipBrushEntity(ent)) continue;
                AddModelFaces(mIdx, ent, models, faces, planeNormalsBsp, vertsBsp, edges, surfEdges, texInfos, mipTextures, isSkipTex, isTransparent, isWater, solidBuilder, detailBuilder);
            }

            // Build & save Mesh assets
            string solidMeshPath = $"{meshDir}/{spec.MapKey}_SolidMesh.asset";
            string detailMeshPath = $"{meshDir}/{spec.MapKey}_DetailMesh.asset";

            Mesh solidMesh = solidBuilder.BuildMeshAsset($"{spec.MapKey}_SolidMesh", out List<int> solidTexIds);
            SaveOrReplaceAsset(solidMesh, solidMeshPath);

            Mesh detailMesh = detailBuilder.BuildMeshAsset($"{spec.MapKey}_DetailMesh", out List<int> detailTexIds);
            SaveOrReplaceAsset(detailMesh, detailMeshPath);

            AssetDatabase.SaveAssets();

            // Replace existing root in scene if re-importing
            GameObject oldRoot = GameObject.Find(spec.RootName);
            if (oldRoot != null) UnityEngine.Object.DestroyImmediate(oldRoot);

            var rootGo = new GameObject(spec.RootName);
            var cfg = rootGo.AddComponent<CustomMapConfig>();
            cfg.mapDisplayName = spec.DisplayName;
            cfg.roundDuration = spec.RoundDuration;
            cfg.c4ExplosionRadius = spec.C4ExplosionRadius;
            cfg.c4LethalRadius = spec.C4LethalRadius;
            cfg.radarRange = spec.RadarRange;
            cfg.autoBoundsFromColliders = true;

            // Solid child
            var solidGo = new GameObject($"{spec.MapKey}_Solid");
            solidGo.transform.SetParent(rootGo.transform, false);
            var solidMf = solidGo.AddComponent<MeshFilter>();
            solidMf.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(solidMeshPath);
            var solidMr = solidGo.AddComponent<MeshRenderer>();
            solidMr.sharedMaterials = BuildMaterialArray(solidTexIds, materials);
            var solidCol = solidGo.AddComponent<MeshCollider>();
            solidCol.sharedMesh = solidMf.sharedMesh;
            GameObjectUtility.SetStaticEditorFlags(solidGo, StaticEditorFlags.NavigationStatic | StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.OccluderStatic);

            // Details child (no collider so foliage/vines/banners/ladders don't snag movement or NavMesh)
            if (detailTexIds.Count > 0)
            {
                var detailGo = new GameObject($"{spec.MapKey}_Details");
                detailGo.transform.SetParent(rootGo.transform, false);
                var detMf = detailGo.AddComponent<MeshFilter>();
                detMf.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(detailMeshPath);
                var detMr = detailGo.AddComponent<MeshRenderer>();
                detMr.sharedMaterials = BuildMaterialArray(detailTexIds, materials);
            }

            // Force physics sync before raycasting spawns and bomb sites
            Physics.SyncTransforms();

            // Build Spawn_T, Spawn_CT, BombSite_A, BombSite_B
            CreateAnchorsAndNavMesh(spec, rootGo, cfg, entities, models, modelToEntity, padMat, borderMat, sb);

            // Deactivate before building the next map so raycasts & NavMesh queries never collide across maps
            rootGo.SetActive(false);

            sb.AppendLine($"  Solid: verts={solidBuilder.Vertices.Count}, submeshes={solidTexIds.Count} | Detail: verts={detailBuilder.Vertices.Count}, submeshes={detailTexIds.Count}");
        }

        private static void AddModelFaces(
            int modelIdx,
            BspEntity ent,
            BspModel[] models,
            BspFace[] faces,
            Vector3[] planeNormalsBsp,
            Vector3[] vertsBsp,
            int[] edges,
            int[] surfEdges,
            BspTexInfo[] texInfos,
            List<BspMipTex> mipTextures,
            bool[] isSkipTex,
            bool[] isTransparent,
            bool[] isWater,
            SubMeshBuilder solidBuilder,
            SubMeshBuilder detailBuilder)
        {
            BspModel mod = models[modelIdx];
            Vector3 bspOffset = Vector3.zero;
            Quaternion bspRot = Quaternion.identity;
            bool isDoorRotating = ent != null && string.Equals(ent.ClassName, "func_door_rotating", StringComparison.OrdinalIgnoreCase);

            if (ent != null)
            {
                bspOffset = ParseVector3(ent.Get("origin"), Vector3.zero);
                if (isDoorRotating)
                {
                    // Swing doors 85 degrees open around Z (GoldSrc up) so doorways stay open for players & NavMesh
                    bspRot = Quaternion.Euler(0f, 0f, 85f);
                }
            }

            bool entIsDetailOnly = ent != null && (
                string.Equals(ent.ClassName, "func_illusionary", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(ent.ClassName, "func_ladder", StringComparison.OrdinalIgnoreCase) ||
                (string.Equals(ent.ClassName, "func_breakable", StringComparison.OrdinalIgnoreCase) && (mod.Maxs - mod.Mins).magnitude < 64f)
            );

            int endFace = Mathf.Min(mod.FirstFace + mod.NumFaces, faces.Length);
            for (int f = mod.FirstFace; f < endFace; f++)
            {
                BspFace face = faces[f];
                if (face.NumEdges < 3 || face.TexInfo < 0 || face.TexInfo >= texInfos.Length) continue;

                BspTexInfo ti = texInfos[face.TexInfo];
                int texIdx = ti.MipTexIndex;
                if (texIdx < 0 || texIdx >= mipTextures.Count || isSkipTex[texIdx]) continue;

                BspMipTex mt = mipTextures[texIdx];
                float tw = mt.Width > 0 ? mt.Width : 128f;
                float th = mt.Height > 0 ? mt.Height : 128f;

                var uPositions = new List<Vector3>(face.NumEdges);
                var uUvs = new List<Vector2>(face.NumEdges);

                for (int e = 0; e < face.NumEdges; e++)
                {
                    int seIdx = face.FirstEdge + e;
                    if (seIdx < 0 || seIdx >= surfEdges.Length) continue;
                    int se = surfEdges[seIdx];
                    int vIdx = se >= 0
                        ? edges[se * 2]
                        : edges[(-se) * 2 + 1];
                    if (vIdx < 0 || vIdx >= vertsBsp.Length) continue;

                    Vector3 rawLocalBsp = vertsBsp[vIdx];
                    // TexInfo UV always uses local model vertex before entity origin/door rotation
                    float u = (Vector3.Dot(rawLocalBsp, ti.VecS) + ti.OffS) / tw;
                    float v = 1f - (Vector3.Dot(rawLocalBsp, ti.VecT) + ti.OffT) / th;
                    uUvs.Add(new Vector2(u, v));

                    Vector3 worldBsp = (bspRot * rawLocalBsp) + bspOffset;
                    uPositions.Add(BspToUnity(worldBsp));
                }

                if (uPositions.Count < 3) continue;

                Vector3 bspNormal = face.PlaneNum < planeNormalsBsp.Length ? planeNormalsBsp[face.PlaneNum] : Vector3.forward;
                if (face.Side != 0) bspNormal = -bspNormal;
                bspNormal = (bspRot * bspNormal).normalized;
                Vector3 unityNormal = BspToUnity(bspNormal).normalized;

                bool toDetail = entIsDetailOnly || isWater[texIdx];
                // Keep structural fences/railings solid if part of world or func_wall, put vines/foliage/ladders/glass into Details
                string lowName = (mt.Name ?? "").ToLowerInvariant();
                if (isTransparent[texIdx] && (lowName.Contains("vine") || lowName.Contains("ladder") || lowName.Contains("plant") || lowName.Contains("net") || lowName.Contains("line")))
                {
                    toDetail = true;
                }

                (toDetail ? detailBuilder : solidBuilder).AddFace(texIdx, uPositions, uUvs, unityNormal);
            }
        }

        private static bool ShouldSkipBrushEntity(BspEntity ent)
        {
            if (ent == null) return false;
            string cls = ent.ClassName.ToLowerInvariant();
            if (cls == "func_bomb_target" || cls == "func_buyzone" || cls == "func_hostage_rescue" ||
                cls == "func_escapezone" || cls == "func_vip_safetyzone" || cls.StartsWith("trigger_"))
            {
                return true;
            }
            // Invisible GoldSrc render mode (rendermode=2 & renderamt=0)
            if (ent.GetInt("rendermode", 0) == 2 && ent.GetInt("renderamt", 255) == 0)
            {
                return true;
            }
            return false;
        }

        private static void CreateAnchorsAndNavMesh(
            MapBuildSpec spec,
            GameObject rootGo,
            CustomMapConfig cfg,
            List<BspEntity> entities,
            BspModel[] models,
            Dictionary<int, BspEntity> modelToEntity,
            Material padMat,
            Material borderMat,
            StringBuilder sb)
        {
            // Build NavMesh first so we can validate spawns & bomb sites against walkable NavMesh!
            var surface = rootGo.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();

            // Collect raw T and CT spawn candidates from BSP entities
            var tCandidates = new List<Vector3>();
            var ctCandidates = new List<Vector3>();
            var bombTargets = new List<Vector3>();
            var hostages = new List<Vector3>();

            foreach (var ent in entities)
            {
                if (string.Equals(ent.ClassName, "info_player_deathmatch", StringComparison.OrdinalIgnoreCase))
                {
                    tCandidates.Add(BspToUnity(ParseVector3(ent.Get("origin"), Vector3.zero)));
                }
                else if (string.Equals(ent.ClassName, "info_player_start", StringComparison.OrdinalIgnoreCase))
                {
                    ctCandidates.Add(BspToUnity(ParseVector3(ent.Get("origin"), Vector3.zero)));
                }
                else if (string.Equals(ent.ClassName, "hostage_entity", StringComparison.OrdinalIgnoreCase))
                {
                    hostages.Add(BspToUnity(ParseVector3(ent.Get("origin"), Vector3.zero)));
                }
                else if (string.Equals(ent.ClassName, "func_bomb_target", StringComparison.OrdinalIgnoreCase))
                {
                    string mStr = ent.Get("model");
                    if (mStr.StartsWith("*") && int.TryParse(mStr.Substring(1), out int mIdx) && mIdx >= 0 && mIdx < models.Length)
                    {
                        Vector3 centerBsp = (models[mIdx].Mins + models[mIdx].Maxs) * 0.5f;
                        bombTargets.Add(BspToUnity(centerBsp));
                    }
                }
            }

            Vector3 spawnTPos = PickBestSpawnAnchor(tCandidates, Vector3.zero);
            Vector3 spawnCTPos = PickBestSpawnAnchor(ctCandidates, new Vector3(15f, 0f, 15f));

            Vector3 siteAPos, siteBPos;
            if (!spec.IsHostageMap && bombTargets.Count >= 2)
            {
                // de_inferno: model*143 (x~51, z~11) is Site A, model*144 (x~7, z~72) is Site B
                // Sort so closer to CT spawn or larger X is A, matching inferno layout
                if (Vector3.Distance(bombTargets[0], spawnCTPos) <= Vector3.Distance(bombTargets[1], spawnCTPos))
                {
                    siteAPos = SnapToFloorAndNavMesh(bombTargets[0]);
                    siteBPos = SnapToFloorAndNavMesh(bombTargets[1]);
                }
                else
                {
                    siteAPos = SnapToFloorAndNavMesh(bombTargets[1]);
                    siteBPos = SnapToFloorAndNavMesh(bombTargets[0]);
                }
            }
            else
            {
                // cs_mansion: Site A = ground-floor interior near hostage #3 / foyer, Site B = verified walkable outdoor courtyard between mansion & CT spawn
                Vector3 mansionA = hostages.Count > 0
                    ? hostages[hostages.Count - 1] // (-304, -272, 64) ground floor
                    : BspToUnity(new Vector3(-304f, -272f, 64f));
                siteAPos = SnapToFloorAndNavMesh(mansionA);

                Vector3 courtyardTarget = BspToUnity(new Vector3(700f, -400f, 64f));
                siteBPos = FindWalkableSiteCandidate(courtyardTarget, spawnTPos, spawnCTPos, siteAPos);
            }

            // Refine Spawn_T and Spawn_CT rotations facing toward midpoint between A and B
            Vector3 midTarget = (siteAPos + siteBPos) * 0.5f;
            Quaternion rotT = LookFlat(spawnTPos, midTarget);
            Quaternion rotCT = LookFlat(spawnCTPos, midTarget);

            // Re-lift spawn anchor Y to max floor height inside squad footprint so nobody clips sloped floors
            spawnTPos.y = MaxFloorInFootprint(spawnTPos, rotT) + 0.08f;
            spawnCTPos.y = MaxFloorInFootprint(spawnCTPos, rotCT) + 0.08f;

            var spawnTGo = new GameObject("Spawn_T");
            spawnTGo.transform.SetParent(rootGo.transform, false);
            spawnTGo.transform.position = spawnTPos;
            spawnTGo.transform.rotation = rotT;
            cfg.spawnT = spawnTGo.transform;

            var spawnCTGo = new GameObject("Spawn_CT");
            spawnCTGo.transform.SetParent(rootGo.transform, false);
            spawnCTGo.transform.position = spawnCTPos;
            spawnCTGo.transform.rotation = rotCT;
            cfg.spawnCT = spawnCTGo.transform;

            cfg.bombSiteA = CreateBombSiteAnchor(rootGo.transform, "BombSite_A", siteAPos, padMat, borderMat);
            cfg.bombSiteB = CreateBombSiteAnchor(rootGo.transform, "BombSite_B", siteBPos, padMat, borderMat);

            // Verify NavMesh path reachability!
            VerifyNavPath(sb, "T -> Site A", spawnTPos, siteAPos);
            VerifyNavPath(sb, "T -> Site B", spawnTPos, siteBPos);
            VerifyNavPath(sb, "CT -> Site A", spawnCTPos, siteAPos);
            VerifyNavPath(sb, "CT -> Site B", spawnCTPos, siteBPos);

            sb.AppendLine($"  Spawn_T={spawnTPos} | Spawn_CT={spawnCTPos}");
            sb.AppendLine($"  BombSite_A={siteAPos} | BombSite_B={siteBPos}");
        }

        private static Vector3 PickBestSpawnAnchor(List<Vector3> candidates, Vector3 fallback)
        {
            if (candidates.Count == 0) return SnapToFloorAndNavMesh(fallback);

            // Compute centroid and pick the candidate nearest the centroid that sits cleanly on NavMesh with wide clearance
            Vector3 sum = Vector3.zero;
            foreach (var c in candidates) sum += c;
            Vector3 centroid = sum / candidates.Count;

            Vector3 best = SnapToFloorAndNavMesh(centroid);
            if (NavMesh.SamplePosition(best, out NavMeshHit hit, 1.8f, NavMesh.AllAreas) && HasSquadClearance(hit.position))
            {
                return hit.position;
            }

            float bestScore = float.MaxValue;
            foreach (var c in candidates)
            {
                Vector3 snapped = SnapToFloorAndNavMesh(c);
                if (NavMesh.SamplePosition(snapped, out NavMeshHit nh, 1.5f, NavMesh.AllAreas))
                {
                    float dist = Vector3.Distance(nh.position, centroid) + (HasSquadClearance(nh.position) ? 0f : 10f);
                    if (dist < bestScore)
                    {
                        bestScore = dist;
                        best = nh.position;
                    }
                }
            }
            return best;
        }

        private static bool HasSquadClearance(Vector3 center)
        {
            int clear = 0;
            for (int dx = -1; dx <= 1; dx += 2)
            {
                for (int dz = -1; dz <= 1; dz += 2)
                {
                    Vector3 sample = center + new Vector3(dx * 1.4f, 0.5f, dz * 1.4f);
                    if (Physics.Raycast(sample, Vector3.down, 2.2f))
                    {
                        clear++;
                    }
                }
            }
            return clear >= 3;
        }

        private static Vector3 SnapToFloorAndNavMesh(Vector3 pos)
        {
            Vector3 p = pos;
            if (Physics.Raycast(pos + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 8f))
            {
                p = hit.point;
            }
            if (NavMesh.SamplePosition(p, out NavMeshHit navHit, 3.0f, NavMesh.AllAreas))
            {
                return navHit.position;
            }
            return p;
        }

        private static Vector3 FindWalkableSiteCandidate(Vector3 preferredTarget, Vector3 tSpawn, Vector3 ctSpawn, Vector3 siteA)
        {
            Vector3 bestPos = Vector3.zero;
            float bestScore = float.MaxValue;
            var pathT = new NavMeshPath();
            var pathCT = new NavMeshPath();

            // Search mansion yard & interior ground level (Unity x: -16..28, z: -26..10)
            for (float x = -14f; x <= 26f; x += 2.5f)
            {
                for (float z = -24f; z <= 10f; z += 2.5f)
                {
                    if (!Physics.Raycast(new Vector3(x, 3.2f, z), Vector3.down, out RaycastHit floorHit, 5.5f))
                        continue;

                    Vector3 candidate = floorHit.point;
                    if (!NavMesh.SamplePosition(candidate, out NavMeshHit navHit, 0.7f, NavMesh.AllAreas))
                        continue;
                    candidate = navHit.position;

                    if (Vector3.Distance(candidate, siteA) < 13f) continue;
                    if (Vector3.Distance(candidate, ctSpawn) < 11f) continue;
                    if (Vector3.Distance(candidate, tSpawn) < 13f) continue;

                    // Require headroom and clearance so pad fits cleanly
                    if (Physics.Raycast(candidate + Vector3.up * 0.4f, Vector3.up, 2.0f)) continue;
                    if (!HasSquadClearance(candidate)) continue;

                    bool okT = NavMesh.CalculatePath(tSpawn, candidate, NavMesh.AllAreas, pathT) && pathT.status == NavMeshPathStatus.PathComplete;
                    bool okCT = NavMesh.CalculatePath(ctSpawn, candidate, NavMesh.AllAreas, pathCT) && pathCT.status == NavMeshPathStatus.PathComplete;
                    if (!okT || !okCT) continue;

                    float distPref = Vector3.Distance(candidate, preferredTarget);
                    if (distPref < bestScore)
                    {
                        bestScore = distPref;
                        bestPos = candidate;
                    }
                }
            }

            if (bestScore < float.MaxValue)
            {
                return bestPos;
            }
            Vector3 mid = Vector3.Lerp(siteA, ctSpawn, 0.55f);
            return SnapToFloorAndNavMesh(mid);
        }

        private static float MaxFloorInFootprint(Vector3 center, Quaternion rot)
        {
            float maxY = center.y;
            Vector3 right = rot * Vector3.right;
            Vector3 fwd = rot * Vector3.forward;
            for (int col = 0; col < 4; col++)
            {
                float s = (col - 1.5f) * 1.0f;
                for (int row = 0; row < 2; row++)
                {
                    float d = (1 - row) * 1.1f;
                    Vector3 p = center + right * s + fwd * d;
                    if (Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 2.8f))
                    {
                        if (hit.point.y > maxY) maxY = hit.point.y;
                    }
                }
            }
            return maxY;
        }

        private static Quaternion LookFlat(Vector3 from, Vector3 to)
        {
            Vector3 dir = to - from;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return Quaternion.identity;
            return Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        private static Transform CreateBombSiteAnchor(Transform parent, string name, Vector3 floorPos, Material padMat, Material borderMat)
        {
            var siteGo = new GameObject(name);
            siteGo.transform.SetParent(parent, false);
            siteGo.transform.position = floorPos;

            var trig = siteGo.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, 1.5f, 0f);
            trig.size = new Vector3(6.4f, 3.2f, 6.4f);

            // Visual pad & crisp red borders on the floor matching Map_Dust2 / Map_Tactico
            CreateVisualQuadCube(siteGo.transform, "Pad_Interior", new Vector3(0f, 0.015f, 0f), new Vector3(4.6f, 0.02f, 4.6f), padMat);
            CreateVisualQuadCube(siteGo.transform, "Borde_Norte", new Vector3(0f, 0.022f, 2.38f), new Vector3(4.92f, 0.03f, 0.16f), borderMat);
            CreateVisualQuadCube(siteGo.transform, "Borde_Sur", new Vector3(0f, 0.022f, -2.38f), new Vector3(4.92f, 0.03f, 0.16f), borderMat);
            CreateVisualQuadCube(siteGo.transform, "Borde_Este", new Vector3(2.38f, 0.022f, 0f), new Vector3(0.16f, 0.03f, 4.60f), borderMat);
            CreateVisualQuadCube(siteGo.transform, "Borde_Oeste", new Vector3(-2.38f, 0.022f, 0f), new Vector3(0.16f, 0.03f, 4.60f), borderMat);

            return siteGo.transform;
        }

        private static void CreateVisualQuadCube(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static void EnsureSitePadMaterials(out Material padMat, out Material borderMat)
        {
            EnsureFolder("Assets/MapMaterials");
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            string padPath = "Assets/MapMaterials/BspSitePad.mat";
            padMat = AssetDatabase.LoadAssetAtPath<Material>(padPath);
            if (padMat == null)
            {
                padMat = new Material(lit);
                padMat.SetColor("_BaseColor", new Color(0.18f, 0.19f, 0.21f, 0.85f));
                padMat.SetFloat("_Smoothness", 0.15f);
                AssetDatabase.CreateAsset(padMat, padPath);
            }

            string borderPath = "Assets/MapMaterials/BspSiteBorder.mat";
            borderMat = AssetDatabase.LoadAssetAtPath<Material>(borderPath);
            if (borderMat == null)
            {
                borderMat = new Material(lit);
                borderMat.SetColor("_BaseColor", new Color(0.85f, 0.15f, 0.12f, 1f));
                borderMat.SetFloat("_Smoothness", 0.25f);
                AssetDatabase.CreateAsset(borderMat, borderPath);
            }
        }

        private static void VerifyNavPath(StringBuilder sb, string label, Vector3 a, Vector3 b)
        {
            var path = new NavMeshPath();
            bool ok = NavMesh.CalculatePath(a, b, NavMesh.AllAreas, path);
            sb.AppendLine($"  NavMesh {label}: ok={ok} status={path.status} corners={path.corners.Length}");
        }

        private static Material[] BuildMaterialArray(List<int> usedTexIds, Material[] allMaterials)
        {
            var result = new Material[usedTexIds.Count];
            for (int i = 0; i < usedTexIds.Count; i++)
            {
                result[i] = allMaterials[usedTexIds[i]];
            }
            return result;
        }

        private static Vector3 BspToUnity(Vector3 bsp)
        {
            return new Vector3(bsp.x * BspToUnityScale, bsp.z * BspToUnityScale, bsp.y * BspToUnityScale);
        }

        private static Vector3 ParseVector3(string s, Vector3 fallback)
        {
            if (string.IsNullOrWhiteSpace(s)) return fallback;
            string[] parts = s.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3) return fallback;
            if (float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) &&
                float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y) &&
                float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float z))
            {
                return new Vector3(x, y, z);
            }
            return fallback;
        }

        private static bool IsSkipTextureName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return true;
            if (SkipTextures.Contains(name)) return true;
            string low = name.ToLowerInvariant();
            return low == "sky" || low.StartsWith("aaatrigger") || low.StartsWith("clip") || low.StartsWith("origin");
        }

        private static string SanitizeAssetName(string raw, int index, HashSet<string> used)
        {
            string s = Regex.Replace(raw, @"[^A-Za-z0-9_\-\+\{\}!]", "_");
            if (string.IsNullOrEmpty(s)) s = $"tex_{index}";
            string candidate = s;
            int n = 1;
            while (!used.Add(candidate))
            {
                candidate = $"{s}_{n++}";
            }
            return candidate;
        }

        private static void ConfigureTextureImporter(string assetPath, bool alphaNeeded)
        {
            var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti == null) return;
            ti.filterMode = FilterMode.Bilinear;
            ti.anisoLevel = 8;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.alphaIsTransparency = alphaNeeded;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();
        }

        private static void ConfigureMaterial(Material mat, Texture2D tex, string rawName, bool cutout, bool water)
        {
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }

            string low = rawName.ToLowerInvariant();
            float smooth = 0.18f;
            if (water) smooth = 0.85f;
            else if (low.Contains("flr") || low.Contains("tile") || low.Contains("metal") || low.Contains("dsk")) smooth = 0.42f;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smooth);

            if (cutout)
            {
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_Surface", 0f);
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.45f);
                mat.SetFloat("_Cull", 0f); // double-sided fences/vines/ladders
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else if (water)
            {
                mat.SetColor("_BaseColor", new Color(0.85f, 0.95f, 1f, 0.78f));
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_AlphaClip", 0f);
                mat.SetFloat("_Cull", 0f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            else
            {
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_Surface", 0f);
                mat.SetFloat("_AlphaClip", 0f);
                mat.SetFloat("_Cull", 2f);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Geometry;
            }
        }

        private static byte[] DecodeBspMipTexToPng(byte[] data, BspMipTex mt, bool cutout, bool water)
        {
            int w = mt.Width;
            int h = mt.Height;
            int mip0Abs = mt.AbsPos + mt.Mip0Offset;
            int mip3Abs = mt.AbsPos + mt.Mip3Offset;
            int mip3Size = Mathf.Max(1, w / 8) * Mathf.Max(1, h / 8);
            int palPos = mip3Abs + mip3Size + 2; // +2 skips uint16 paletteSize (=256)

            if (palPos + 768 > data.Length || mip0Abs + w * h > data.Length)
            {
                return GenerateProceduralTexturePng(mt.Name, 128, 128, cutout, water);
            }

            var pixels = new Color32[w * h];
            for (int by = 0; by < h; by++)
            {
                int unityY = h - 1 - by;
                for (int x = 0; x < w; x++)
                {
                    byte palIdx = data[mip0Abs + by * w + x];
                    int po = palPos + palIdx * 3;
                    byte r = data[po];
                    byte g = data[po + 1];
                    byte b = data[po + 2];
                    byte a = 255;
                    if (cutout && palIdx == 255) a = 0;
                    else if (water) a = 200;
                    pixels[unityY * w + x] = new Color32(r, g, b, a);
                }
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);
            return png;
        }

        private static byte[] GenerateProceduralTexturePng(string texName, int w, int h, bool cutout, bool water)
        {
            string low = (texName ?? "").ToLowerInvariant();
            int seed = texName != null ? texName.GetHashCode() : 1234;
            var rng = new System.Random(seed);
            var pixels = new Color32[w * h];

            Color baseCol = new Color(0.55f, 0.53f, 0.50f);
            Color secCol = new Color(0.45f, 0.43f, 0.40f);
            string pattern = "stone";

            if (water || low.Contains("water"))
            {
                baseCol = new Color(0.14f, 0.36f, 0.54f, 0.8f);
                secCol = new Color(0.22f, 0.50f, 0.68f, 0.8f);
                pattern = "water";
            }
            else if (low.Contains("ladder"))
            {
                baseCol = new Color(0.48f, 0.50f, 0.52f, 1f);
                secCol = new Color(0.22f, 0.23f, 0.25f, 1f);
                pattern = "ladder";
            }
            else if (low.Contains("grss") || low.Contains("grass"))
            {
                baseCol = new Color(0.22f, 0.40f, 0.16f);
                secCol = new Color(0.16f, 0.31f, 0.11f);
                pattern = "noise";
            }
            else if (low.Contains("grnd") || low.Contains("ground"))
            {
                baseCol = new Color(0.44f, 0.38f, 0.30f);
                secCol = new Color(0.34f, 0.29f, 0.22f);
                pattern = "cobble";
            }
            else if (low.Contains("roof"))
            {
                baseCol = new Color(0.36f, 0.17f, 0.14f);
                secCol = new Color(0.26f, 0.12f, 0.10f);
                pattern = "shingles";
            }
            else if (low.Contains("crate") || low.Contains("box"))
            {
                baseCol = low.Contains("card") ? new Color(0.62f, 0.50f, 0.35f) : new Color(0.55f, 0.41f, 0.24f);
                secCol = low.Contains("card") ? new Color(0.48f, 0.38f, 0.26f) : new Color(0.36f, 0.25f, 0.13f);
                pattern = "crate";
            }
            else if (low.Contains("fifties_flr") || low.Contains("c1a2_flr") || low.Contains("c2a4_flr"))
            {
                baseCol = new Color(0.62f, 0.56f, 0.46f);
                secCol = new Color(0.42f, 0.36f, 0.28f);
                pattern = "tile";
            }
            else if (low.Contains("fifties_dr") || low.Contains("babtech_dr") || low.Contains("dsk") || low.Contains("stair"))
            {
                baseCol = new Color(0.46f, 0.28f, 0.16f);
                secCol = new Color(0.31f, 0.18f, 0.10f);
                pattern = "wood";
            }
            else if (low.Contains("cch"))
            {
                baseCol = new Color(0.54f, 0.18f, 0.17f);
                secCol = new Color(0.40f, 0.12f, 0.12f);
                pattern = "fabric";
            }
            else if (low.Contains("fifties_wall") || low.Contains("fift_wall"))
            {
                baseCol = new Color(0.76f, 0.70f, 0.58f);
                secCol = new Color(0.58f, 0.50f, 0.38f);
                pattern = "wainscot";
            }
            else if (low.Contains("out_w") || low.Contains("out_wall"))
            {
                baseCol = new Color(0.68f, 0.62f, 0.54f);
                secCol = new Color(0.52f, 0.46f, 0.38f);
                pattern = "brick";
            }
            else if (low.Contains("crete") || low.Contains("tnnl") || low.Contains("wet") || low.Contains("silo"))
            {
                baseCol = new Color(0.42f, 0.44f, 0.42f);
                secCol = new Color(0.30f, 0.32f, 0.30f);
                pattern = "concrete";
            }
            else if (low.Contains("picture") || low.Contains("sign") || low.Contains("bks") || low.Contains("file"))
            {
                baseCol = new Color(0.45f, 0.36f, 0.24f);
                secCol = new Color(0.68f, 0.62f, 0.52f);
                pattern = "frame";
            }
            else if (low.Contains("black"))
            {
                baseCol = new Color(0.06f, 0.06f, 0.07f);
                secCol = new Color(0.09f, 0.09f, 0.10f);
                pattern = "noise";
            }

            for (int y = 0; y < h; y++)
            {
                float v = (float)y / h;
                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / w;
                    float jitter = ((float)rng.NextDouble() - 0.5f) * 0.08f;
                    Color c = baseCol;
                    byte a = 255;

                    switch (pattern)
                    {
                        case "ladder":
                            bool rail = x < w * 0.18f || x > w * 0.82f;
                            bool rung = (y % Mathf.Max(8, h / 4)) < Mathf.Max(3, h / 12);
                            if (!rail && !rung) { a = 0; c = Color.clear; }
                            else c = rail ? baseCol : secCol;
                            break;
                        case "water":
                            float wave = Mathf.Sin(u * Mathf.PI * 6f) * Mathf.Cos(v * Mathf.PI * 6f) * 0.5f + 0.5f;
                            c = Color.Lerp(baseCol, secCol, wave);
                            a = 200;
                            break;
                        case "tile":
                            bool grout = (x % Mathf.Max(16, w / 4) < 2) || (y % Mathf.Max(16, h / 4) < 2);
                            bool checker = ((x / Mathf.Max(16, w / 4)) + (y / Mathf.Max(16, h / 4))) % 2 == 0;
                            c = grout ? secCol * 0.7f : (checker ? baseCol : Color.Lerp(baseCol, secCol, 0.45f));
                            break;
                        case "brick":
                        case "shingles":
                            int rowH = Mathf.Max(8, h / 8);
                            int row = y / rowH;
                            int colW = Mathf.Max(16, w / 4);
                            int offsetX = (row % 2) * (colW / 2);
                            bool mortar = (y % rowH < 2) || ((x + offsetX) % colW < 2);
                            c = mortar ? secCol * 0.75f : Color.Lerp(baseCol, secCol, ((row * 7 + (x + offsetX) / colW) % 3) * 0.25f);
                            break;
                        case "wood":
                            float grain = Mathf.Sin(u * 26f + Mathf.Sin(v * 6f) * 1.5f) * 0.5f + 0.5f;
                            c = Color.Lerp(secCol, baseCol, grain);
                            break;
                        case "crate":
                            bool border = x < 5 || x >= w - 5 || y < 5 || y >= h - 5;
                            bool diag = Mathf.Abs(u - v) < 0.08f;
                            c = (border || diag) ? secCol : baseCol;
                            break;
                        case "wainscot":
                            c = v < 0.35f ? secCol : baseCol;
                            if (Mathf.Abs(v - 0.35f) < 0.03f) c *= 0.8f;
                            break;
                        case "frame":
                            bool fr = x < 6 || x >= w - 6 || y < 6 || y >= h - 6;
                            c = fr ? baseCol : secCol;
                            break;
                        default:
                            float n = Mathf.PerlinNoise(u * 8f + (seed & 0xff), v * 8f + ((seed >> 8) & 0xff));
                            c = Color.Lerp(secCol, baseCol, n);
                            break;
                    }

                    if (a > 0)
                    {
                        c.r = Mathf.Clamp01(c.r + jitter);
                        c.g = Mathf.Clamp01(c.g + jitter);
                        c.b = Mathf.Clamp01(c.b + jitter);
                    }
                    pixels[y * w + x] = new Color32(
                        (byte)(c.r * 255f),
                        (byte)(c.g * 255f),
                        (byte)(c.b * 255f),
                        a);
                }
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);
            return png;
        }

        private static List<BspEntity> ParseEntities(byte[] data, int off, int len)
        {
            string str = Encoding.ASCII.GetString(data, off, len);
            var list = new List<BspEntity>();
            foreach (Match block in Regex.Matches(str, @"\{([^}]*)\}"))
            {
                var ent = new BspEntity();
                foreach (Match kv in Regex.Matches(block.Groups[1].Value, @"""([^""]*)""\s+""([^""]*)"""))
                {
                    string k = kv.Groups[1].Value;
                    string v = kv.Groups[2].Value;
                    ent.Props[k] = v;
                    if (string.Equals(k, "classname", StringComparison.OrdinalIgnoreCase))
                    {
                        ent.ClassName = v;
                    }
                }
                if (!string.IsNullOrEmpty(ent.ClassName)) list.Add(ent);
            }
            return list;
        }

        private static Vector3[] ParsePlaneNormals(byte[] data, int off, int len)
        {
            int count = len / 20;
            var res = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                int o = off + i * 20;
                res[i] = new Vector3(
                    BitConverter.ToSingle(data, o),
                    BitConverter.ToSingle(data, o + 4),
                    BitConverter.ToSingle(data, o + 8));
            }
            return res;
        }

        private static List<BspMipTex> ParseMipTextures(byte[] data, int off)
        {
            int count = BitConverter.ToInt32(data, off);
            var list = new List<BspMipTex>(count);
            for (int i = 0; i < count; i++)
            {
                int rel = BitConverter.ToInt32(data, off + 4 + i * 4);
                if (rel < 0)
                {
                    list.Add(new BspMipTex { Name = $"tex_{i}", Width = 64, Height = 64 });
                    continue;
                }
                int abs = off + rel;
                string raw = Encoding.ASCII.GetString(data, abs, 16);
                int nul = raw.IndexOf('\0');
                if (nul >= 0) raw = raw.Substring(0, nul);
                raw = raw.Trim();

                list.Add(new BspMipTex
                {
                    Name = raw,
                    Width = BitConverter.ToInt32(data, abs + 16),
                    Height = BitConverter.ToInt32(data, abs + 20),
                    Mip0Offset = BitConverter.ToInt32(data, abs + 24),
                    Mip3Offset = BitConverter.ToInt32(data, abs + 36),
                    AbsPos = abs
                });
            }
            return list;
        }

        private static Vector3[] ParseVertices(byte[] data, int off, int len)
        {
            int count = len / 12;
            var res = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                int o = off + i * 12;
                res[i] = new Vector3(
                    BitConverter.ToSingle(data, o),
                    BitConverter.ToSingle(data, o + 4),
                    BitConverter.ToSingle(data, o + 8));
            }
            return res;
        }

        private static BspTexInfo[] ParseTexInfos(byte[] data, int off, int len)
        {
            int count = len / 40;
            var res = new BspTexInfo[count];
            for (int i = 0; i < count; i++)
            {
                int o = off + i * 40;
                res[i] = new BspTexInfo
                {
                    VecS = new Vector3(BitConverter.ToSingle(data, o), BitConverter.ToSingle(data, o + 4), BitConverter.ToSingle(data, o + 8)),
                    OffS = BitConverter.ToSingle(data, o + 12),
                    VecT = new Vector3(BitConverter.ToSingle(data, o + 16), BitConverter.ToSingle(data, o + 20), BitConverter.ToSingle(data, o + 24)),
                    OffT = BitConverter.ToSingle(data, o + 28),
                    MipTexIndex = BitConverter.ToInt32(data, o + 32),
                    Flags = BitConverter.ToInt32(data, o + 36)
                };
            }
            return res;
        }

        private static BspFace[] ParseFaces(byte[] data, int off, int len)
        {
            int count = len / 20;
            var res = new BspFace[count];
            for (int i = 0; i < count; i++)
            {
                int o = off + i * 20;
                res[i] = new BspFace
                {
                    PlaneNum = BitConverter.ToUInt16(data, o),
                    Side = BitConverter.ToUInt16(data, o + 2),
                    FirstEdge = BitConverter.ToInt32(data, o + 4),
                    NumEdges = BitConverter.ToInt16(data, o + 8),
                    TexInfo = BitConverter.ToInt16(data, o + 10)
                };
            }
            return res;
        }

        private static int[] ParseEdges(byte[] data, int off, int len)
        {
            int count = len / 4;
            var res = new int[count * 2];
            for (int i = 0; i < count; i++)
            {
                int o = off + i * 4;
                res[i * 2] = BitConverter.ToUInt16(data, o);
                res[i * 2 + 1] = BitConverter.ToUInt16(data, o + 2);
            }
            return res;
        }

        private static int[] ParseSurfEdges(byte[] data, int off, int len)
        {
            int count = len / 4;
            var res = new int[count];
            for (int i = 0; i < count; i++)
            {
                res[i] = BitConverter.ToInt32(data, off + i * 4);
            }
            return res;
        }

        private static BspModel[] ParseModels(byte[] data, int off, int len)
        {
            int count = len / 64;
            var res = new BspModel[count];
            for (int i = 0; i < count; i++)
            {
                int o = off + i * 64;
                res[i] = new BspModel
                {
                    Mins = new Vector3(BitConverter.ToSingle(data, o), BitConverter.ToSingle(data, o + 4), BitConverter.ToSingle(data, o + 8)),
                    Maxs = new Vector3(BitConverter.ToSingle(data, o + 12), BitConverter.ToSingle(data, o + 16), BitConverter.ToSingle(data, o + 20)),
                    FirstFace = BitConverter.ToInt32(data, o + 56),
                    NumFaces = BitConverter.ToInt32(data, o + 60)
                };
            }
            return res;
        }

        private static void EnsureFolder(string path)
        {
            string norm = path.Replace('\\', '/');
            if (Directory.Exists(norm)) return;
            Directory.CreateDirectory(norm);
        }

        public static int EnsureBspLadderTriggersInMap(GameObject mapRoot, string bspPath, List<string> logReport = null)
        {
            if (mapRoot == null || string.IsNullOrEmpty(bspPath) || !File.Exists(bspPath)) return 0;

            byte[] data = File.ReadAllBytes(bspPath);
            if (data.Length < 128 || BitConverter.ToInt32(data, 0) != 30) return 0;

            int[] lumpOff = new int[15];
            int[] lumpLen = new int[15];
            for (int i = 0; i < 15; i++)
            {
                lumpOff[i] = BitConverter.ToInt32(data, 4 + i * 8);
                lumpLen[i] = BitConverter.ToInt32(data, 4 + i * 8 + 4);
            }

            List<BspEntity> entities = ParseEntities(data, lumpOff[0], lumpLen[0]);
            BspModel[] models = ParseModels(data, lumpOff[14], lumpLen[14]);

            for (int i = mapRoot.transform.childCount - 1; i >= 0; i--)
            {
                var ch = mapRoot.transform.GetChild(i);
                if (ch != null && ch.name.StartsWith("Kereke_Ladder_", StringComparison.OrdinalIgnoreCase))
                {
                    UnityEngine.Object.DestroyImmediate(ch.gameObject);
                }
            }

            int created = 0;
            for (int i = 0; i < entities.Count; i++)
            {
                var ent = entities[i];
                if (!string.Equals(ent.ClassName, "func_ladder", StringComparison.OrdinalIgnoreCase)) continue;
                string mStr = ent.Get("model");
                if (string.IsNullOrEmpty(mStr) || !mStr.StartsWith("*") || !int.TryParse(mStr.Substring(1), out int mIdx)) continue;
                if (mIdx < 0 || mIdx >= models.Length) continue;

                Vector3 entOrigin = ParseVector3(ent.Get("origin"), Vector3.zero);
                Vector3 minU = BspToUnity(entOrigin + models[mIdx].Mins);
                Vector3 maxU = BspToUnity(entOrigin + models[mIdx].Maxs);
                Vector3 bMin = Vector3.Min(minU, maxU);
                Vector3 bMax = Vector3.Max(minU, maxU);

                Vector3 center = (bMin + bMax) * 0.5f;
                Vector3 size = (bMax - bMin) + new Vector3(0.50f, 0.30f, 0.50f);

                var go = new GameObject($"Kereke_Ladder_{created + 1}");
                go.transform.SetParent(mapRoot.transform, false);
                go.transform.position = center;
                var box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = size;
                go.AddComponent<TacticalLadder>();
                EditorUtility.SetDirty(go);

                created++;
                logReport?.Add($"{mapRoot.name}/{go.name}: center={center}, size={size}");
            }
            return created;
        }

        private static void SaveOrReplaceAsset(Mesh mesh, string path)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(mesh);
            }
            else
            {
                AssetDatabase.CreateAsset(mesh, path);
            }
        }
    }
}
