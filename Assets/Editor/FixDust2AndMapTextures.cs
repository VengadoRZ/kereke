using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StarterAssets.EditorTools
{
    [InitializeOnLoad]
    public static class FixDust2AndMapTextures
    {
        private const string DoneMarkerPath = "Logs/MapTextureReport_v1.txt";

        static FixDust2AndMapTextures()
        {
            EditorApplication.delayCall += RunOnceOnLoad;
        }

        private static void RunOnceOnLoad()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (File.Exists(DoneMarkerPath)) return;
            ApplyMapTexturesAndLog();
        }

        [MenuItem("Kereke/Fix Dust2 & Map Textures")]
        public static void ApplyMapTexturesAndLog()
        {
            var sb = new StringBuilder();
            bool dirty = false;

            // 1. Load Dust2 textures & materials
            var sandRoadTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Maps/de_dust2/Textures/SandRoad.png");
            var sandWallTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Maps/de_dust2/Textures/-0csSandWall.png");
            var concreteTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Maps/de_dust2/Textures/SandCCrete.png");
            var trimTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Maps/de_dust2/Textures/SandTrim.png");
            var crateTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Maps/de_dust2/Textures/SandCrtLrgSd.png");
            var milCrateTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Maps/de_dust2/Textures/MltryCrteSd.png");

            var sandFloorMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Maps/de_dust2/Materials/SandRoad.mat");
            var sandWallMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Maps/de_dust2/Materials/-0csSandWall.mat");
            var crateMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Maps/de_dust2/Materials/SandCrtLrgSd.mat");

            // Ensure all de_dust2 textures have clean filtering & aniso
            if (Directory.Exists("Assets/Maps/de_dust2/Textures"))
            {
                foreach (string png in Directory.GetFiles("Assets/Maps/de_dust2/Textures", "*.png"))
                {
                    string p = png.Replace('\\', '/');
                    var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                    if (ti != null && (ti.anisoLevel < 4 || ti.filterMode == FilterMode.Point))
                    {
                        ti.filterMode = FilterMode.Bilinear;
                        ti.anisoLevel = 8;
                        ti.SaveAndReimport();
                    }
                }
            }

            // Ensure all de_dust2 materials have _MainTex synced with _BaseMap and crisp smoothness
            if (Directory.Exists("Assets/Maps/de_dust2/Materials"))
            {
                foreach (string matFile in Directory.GetFiles("Assets/Maps/de_dust2/Materials", "*.mat"))
                {
                    string mp = matFile.Replace('\\', '/');
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
                    if (mat == null) continue;
                    if (mat.HasProperty("_BaseMap") && mat.HasProperty("_MainTex"))
                    {
                        Texture baseTex = mat.GetTexture("_BaseMap");
                        if (baseTex == null) baseTex = mat.GetTexture("_MainTex");
                        if (baseTex != null)
                        {
                            if (mat.GetTexture("_BaseMap") == null)
                            {
                                mat.SetTexture("_BaseMap", baseTex);
                                EditorUtility.SetDirty(mat);
                                dirty = true;
                            }
                            if (mat.GetTexture("_MainTex") == null)
                            {
                                mat.SetTexture("_MainTex", baseTex);
                                EditorUtility.SetDirty(mat);
                                dirty = true;
                            }
                        }
                    }
                }
            }

            // 2. Also populate textures onto untextured MapMaterials (MapTactico / Map_Plantilla)
            dirty |= AssignTextureToMat("Assets/MapMaterials/MapTactico_Floor.mat", sandRoadTex, new Vector2(18f, 18f), Color.white);
            dirty |= AssignTextureToMat("Assets/MapMaterials/MapTactico_Wall.mat", sandWallTex, new Vector2(4f, 2f), Color.white);
            dirty |= AssignTextureToMat("Assets/MapMaterials/MapTactico_Trim.mat", trimTex ?? concreteTex, new Vector2(2f, 2f), Color.white);
            dirty |= AssignTextureToMat("Assets/MapMaterials/Plantilla_Step.mat", concreteTex ?? sandRoadTex, new Vector2(2f, 1f), Color.white);
            dirty |= AssignTextureToMat("Assets/MapMaterials/Plantilla_Roof.mat", trimTex ?? concreteTex, new Vector2(4f, 4f), Color.white);

            // Create a dedicated Crate material in MapMaterials if needed
            string crateMatPath = "Assets/MapMaterials/Dust2_Crate.mat";
            var crateUiMat = AssetDatabase.LoadAssetAtPath<Material>(crateMatPath);
            if (crateUiMat == null && (crateTex != null || milCrateTex != null))
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                crateUiMat = new Material(lit);
                Texture2D ct = crateTex ?? milCrateTex;
                crateUiMat.SetTexture("_BaseMap", ct);
                crateUiMat.SetTexture("_MainTex", ct);
                crateUiMat.SetColor("_BaseColor", Color.white);
                crateUiMat.SetFloat("_Smoothness", 0.25f);
                AssetDatabase.CreateAsset(crateUiMat, crateMatPath);
                dirty = true;
            }

            // 3. Inspect and fix all map roots in the active scene
            Scene activeScene = SceneManager.GetActiveScene();
            var roots = activeScene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                GameObject root = roots[r];
                string rn = root.name;
                if (rn != "Map_Dust2" && rn != "Map_Tactico" && rn != "Map_Plantilla" && rn != "mapa1") continue;

                sb.AppendLine($"=== ROOT: {rn} ===");
                foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr == null) continue;
                    string objName = mr.gameObject.name;
                    string low = objName.ToLowerInvariant();
                    var mats = mr.sharedMaterials;
                    bool mrChanged = false;

                    for (int i = 0; i < mats.Length; i++)
                    {
                        Material m = mats[i];
                        Texture tex = null;
                        if (m != null)
                        {
                            if (m.HasProperty("_BaseMap")) tex = m.GetTexture("_BaseMap");
                            if (tex == null && m.HasProperty("_MainTex")) tex = m.GetTexture("_MainTex");
                        }

                        bool isBrokenOrBlank = (m == null) ||
                            m.name.Contains("Default-Material") ||
                            m.name == "Lit" ||
                            tex == null ||
                            (rn == "Map_Dust2" && (m.name == "white" || m.name.StartsWith("MapTactico_") || m.name.StartsWith("Plantilla_")));

                        sb.AppendLine($"  [{objName}] mat[{i}]={(m != null ? m.name : "NULL")} tex={(tex != null ? tex.name : "NONE")} bounds={mr.bounds.size}");

                        if (isBrokenOrBlank && !low.Contains("site") && !low.Contains("border") && !low.Contains("borde_site") && !low.Contains("label") && !low.Contains("sign"))
                        {
                            Material replacement = PickBestMapMaterial(objName, mr.bounds.size, sandFloorMat, sandWallMat, crateMat, crateUiMat);
                            if (replacement != null)
                            {
                                mats[i] = replacement;
                                mrChanged = true;
                                sb.AppendLine($"    -> REPLACED with {replacement.name}");
                            }
                        }
                    }

                    // Also ensure boxes in Map_Tactico / Map_Plantilla get the crate texture instead of wall/floor gray
                    if ((rn == "Map_Tactico" || rn == "Map_Plantilla") && crateUiMat != null &&
                        (low.Contains("caja") || low.Contains("box") || low.Contains("crate")))
                    {
                        for (int i = 0; i < mats.Length; i++)
                        {
                            mats[i] = crateUiMat;
                        }
                        mrChanged = true;
                        sb.AppendLine($"    -> CRATE textured with {crateUiMat.name}");
                    }

                    if (mrChanged)
                    {
                        mr.sharedMaterials = mats;
                        EditorUtility.SetDirty(mr);
                        dirty = true;
                    }
                }
            }

            if (dirty)
            {
                AssetDatabase.SaveAssets();
                if (!EditorApplication.isPlaying)
                {
                    EditorSceneManager.MarkSceneDirty(activeScene);
                    EditorSceneManager.SaveScene(activeScene);
                }
            }

            if (!Directory.Exists("Logs")) Directory.CreateDirectory("Logs");
            File.WriteAllText(DoneMarkerPath, sb.ToString());
            Debug.Log("[Kereke] Revisión y texturizado de mapas completado (Logs/MapTextureReport_v1.txt).");
        }

        private static bool AssignTextureToMat(string matPath, Texture2D tex, Vector2 scale, Color tint)
        {
            if (tex == null) return false;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) return false;

            bool changed = false;
            if (mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") != tex)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetTextureScale("_BaseMap", scale);
                changed = true;
            }
            if (mat.HasProperty("_MainTex") && mat.GetTexture("_MainTex") != tex)
            {
                mat.SetTexture("_MainTex", tex);
                mat.SetTextureScale("_MainTex", scale);
                changed = true;
            }
            if (mat.HasProperty("_BaseColor") && mat.GetColor("_BaseColor") != tint)
            {
                mat.SetColor("_BaseColor", tint);
                changed = true;
            }
            if (mat.HasProperty("_Smoothness") && mat.GetFloat("_Smoothness") > 0.35f)
            {
                mat.SetFloat("_Smoothness", 0.25f);
                changed = true;
            }
            if (changed) EditorUtility.SetDirty(mat);
            return changed;
        }

        private static Material PickBestMapMaterial(string objName, Vector3 size, Material floorMat, Material wallMat, Material crateMat, Material fallbackCrate)
        {
            string low = objName.ToLowerInvariant();
            if (low.Contains("caja") || low.Contains("crate") || low.Contains("box"))
            {
                return crateMat != null ? crateMat : fallbackCrate;
            }
            if (low.Contains("piso") || low.Contains("suelo") || low.Contains("floor") || low.Contains("ground") ||
                (size.y < 1.2f && size.x > 4f && size.z > 4f))
            {
                return floorMat != null ? floorMat : wallMat;
            }
            return wallMat != null ? wallMat : floorMat;
        }
    }
}
