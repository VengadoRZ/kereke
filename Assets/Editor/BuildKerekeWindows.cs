using System;
using System.IO;
using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StarterAssets.EditorTools
{
    [InitializeOnLoad]
    public static class BuildKerekeWindows
    {
        private const string FlagPath = "Temp/RunKerekeVerifyAndBuild.flag";
        private const string ReportPath = "Logs/KerekeBuildReport.txt";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string OutputExePath = "Builds/Kereke.exe";

        private static double _nextFlagCheckTime;

        static BuildKerekeWindows()
        {
            EditorApplication.update -= PollFlag;
            EditorApplication.update += PollFlag;
            if (File.Exists(FlagPath))
            {
                EditorApplication.delayCall += RunFromFlag;
            }
        }

        private static void PollFlag()
        {
            if (EditorApplication.timeSinceStartup < _nextFlagCheckTime) return;
            _nextFlagCheckTime = EditorApplication.timeSinceStartup + 1.0;
            if (!EditorApplication.isCompiling && !EditorApplication.isPlaying && File.Exists(FlagPath))
            {
                RunFromFlag();
            }
        }

        private static void RunFromFlag()
        {
            if (!File.Exists(FlagPath)) return;
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                EditorApplication.delayCall += RunFromFlag;
                return;
            }
            try
            {
                File.Delete(FlagPath);
            }
            catch { }
            VerifyMapsAndBuildExe();
        }

        [MenuItem("Kereke/Verify Maps and Build Windows EXE")]
        public static void VerifyMapsAndBuildExe()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"=== KEREKE MAP VERIFICATION & BUILD REPORT ({DateTime.Now:yyyy-MM-dd HH:mm:ss}) ===");

            try
            {
                if (EditorApplication.isPlaying)
                {
                    EditorApplication.isPlaying = false;
                }

                Scene scene = SceneManager.GetActiveScene();
                if (!scene.IsValid() || !string.Equals(scene.path, ScenePath, StringComparison.OrdinalIgnoreCase))
                {
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }

                var roots = scene.GetRootGameObjects();
                string[] officialNames = { "Map_Dust2", "Map_Inferno", "Map_Mansion", "Map_Tactico" };
                string[] deprecatedMapNames = { "mapa1", "Map_Plantilla", "de_inferno", "cs_mansion" };

                // Guardar qué mapa oficial estaba activo (o usar Map_Dust2 por defecto)
                string restoreActiveName = "Map_Dust2";
                for (int i = 0; i < roots.Length; i++)
                {
                    var r = roots[i];
                    if (Array.Exists(officialNames, n => string.Equals(n, r.name, StringComparison.OrdinalIgnoreCase)) && r.activeSelf)
                    {
                        restoreActiveName = r.name;
                        break;
                    }
                }

                // Desactivar copias viejas / no oficiales
                for (int i = 0; i < roots.Length; i++)
                {
                    var r = roots[i];
                    if (Array.Exists(deprecatedMapNames, n => string.Equals(n, r.name, StringComparison.OrdinalIgnoreCase)))
                    {
                        r.SetActive(false);
                        sb.AppendLine($"[Cleanup] Desactivado objeto duplicado/no oficial: {r.name}");
                    }
                }

                // Verificar los 4 mapas oficiales
                for (int m = 0; m < officialNames.Length; m++)
                {
                    string targetName = officialNames[m];
                    GameObject mapGo = Array.Find(roots, r => string.Equals(r.name, targetName, StringComparison.OrdinalIgnoreCase));
                    if (mapGo == null)
                    {
                        sb.AppendLine($"[ERROR] No se encontró el mapa oficial en la escena: {targetName}");
                        continue;
                    }

                    bool isMansion = string.Equals(targetName, "Map_Mansion", StringComparison.OrdinalIgnoreCase);
                    bool isTactico = string.Equals(targetName, "Map_Tactico", StringComparison.OrdinalIgnoreCase);

                    var cfg = mapGo.GetComponent<CustomMapConfig>();
                    if (cfg != null)
                    {
                        cfg.ResolveDefaultChildAnchors();
                        if (string.Equals(targetName, "Map_Dust2", StringComparison.OrdinalIgnoreCase))
                        {
                            cfg.enableBombMode = true;
                            cfg.mapDisplayName = "de_dust2 (A / B)";
                        }
                        else if (string.Equals(targetName, "Map_Inferno", StringComparison.OrdinalIgnoreCase))
                        {
                            cfg.enableBombMode = true;
                            cfg.mapDisplayName = "de_inferno (A / B)";
                        }
                        else if (isMansion)
                        {
                            cfg.enableBombMode = false;
                            cfg.mapDisplayName = "cs_mansion";
                            if (cfg.bombSiteA != null) cfg.bombSiteA.gameObject.SetActive(false);
                            if (cfg.bombSiteB != null) cfg.bombSiteB.gameObject.SetActive(false);
                        }
                    }

                    Transform spawnT = isTactico
                        ? mapGo.transform.Find("Tactic_Spawn_T")
                        : (cfg != null && cfg.spawnT != null ? cfg.spawnT : mapGo.transform.Find("Spawn_T"));
                    Transform spawnCT = isTactico
                        ? mapGo.transform.Find("Tactic_Spawn_CT")
                        : (cfg != null && cfg.spawnCT != null ? cfg.spawnCT : mapGo.transform.Find("Spawn_CT"));
                    Transform siteA = isTactico
                        ? mapGo.transform.Find("Tactic_Site_A")
                        : (cfg != null ? cfg.bombSiteA : mapGo.transform.Find("Site_A"));
                    Transform siteB = isTactico
                        ? mapGo.transform.Find("Tactic_Site_B")
                        : (cfg != null ? cfg.bombSiteB : mapGo.transform.Find("Site_B"));

                    int renderers = mapGo.GetComponentsInChildren<MeshRenderer>(true).Length;
                    int colliders = mapGo.GetComponentsInChildren<Collider>(true).Length;

                    var surface = mapGo.GetComponent<NavMeshSurface>();
                    if (surface == null)
                    {
                        surface = mapGo.AddComponent<NavMeshSurface>();
                        surface.collectObjects = CollectObjects.Children;
                        surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
                    }
                    bool rebuiltNav = false;
                    if (surface.navMeshData == null)
                    {
                        bool prevState = mapGo.activeSelf;
                        mapGo.SetActive(true);
                        Physics.SyncTransforms();
                        surface.BuildNavMesh();
                        mapGo.SetActive(prevState);
                        rebuiltNav = true;
                    }

                    sb.AppendLine(
                        $"[MAP OK] {targetName} | SpawnT={(spawnT != null)} | SpawnCT={(spawnCT != null)} | " +
                        $"BombMode={!isMansion} (A={(siteA != null && !isMansion)}, B={(siteB != null && !isMansion)}) | " +
                        $"NavMesh={(surface.navMeshData != null)}{(rebuiltNav ? " (rebuilt)" : "")} | Renderers={renderers} Colliders={colliders}");

                    var texts = mapGo.GetComponentsInChildren<TMPro.TMP_Text>(true);
                    for (int t = 0; t < texts.Length; t++)
                    {
                        var txt = texts[t];
                        if (txt == null || string.IsNullOrWhiteSpace(txt.text)) continue;
                        string trimmed = txt.text.Trim();
                        if (trimmed.Contains("^") || trimmed.Contains("RUTA", StringComparison.OrdinalIgnoreCase) || trimmed.Contains("SITIO", StringComparison.OrdinalIgnoreCase))
                        {
                            sb.AppendLine($"  [Sign] {targetName}/{txt.gameObject.name}: \"{trimmed}\" (fontSize={txt.fontSize:F1}, align={txt.alignment})");
                        }
                    }

                    string bspCandidate = string.Equals(targetName, "Map_Inferno", StringComparison.OrdinalIgnoreCase)
                        ? "Assets/Maps/de_inferno/maps/de_inferno.bsp"
                        : (isMansion ? "Assets/Maps/cs_mansion/maps/cs_mansion.bsp" : null);
                    if (!string.IsNullOrEmpty(bspCandidate))
                    {
                        var ladLogs = new System.Collections.Generic.List<string>();
                        int ladCount = ImportBspMaps.EnsureBspLadderTriggersInMap(mapGo, bspCandidate, ladLogs);
                        for (int l = 0; l < ladLogs.Count; l++)
                        {
                            sb.AppendLine($"  [Ladder] {ladLogs[l]}");
                        }
                        if (ladCount > 0) EditorUtility.SetDirty(mapGo);
                    }
                }

                // Dejar exactamente un mapa oficial activo en la escena
                for (int i = 0; i < officialNames.Length; i++)
                {
                    var go = Array.Find(roots, r => string.Equals(r.name, officialNames[i], StringComparison.OrdinalIgnoreCase));
                    if (go != null)
                    {
                        go.SetActive(string.Equals(go.name, restoreActiveName, StringComparison.OrdinalIgnoreCase));
                    }
                }

                // Configurar PlayerSettings y BuildSettings apuntando a SampleScene.unity
                EditorBuildSettings.scenes = new[]
                {
                    new EditorBuildSettingsScene(ScenePath, true)
                };
                PlayerSettings.productName = "Kereke";
                PlayerSettings.companyName = "Kereke";
                PlayerSettings.defaultScreenWidth = 1920;
                PlayerSettings.defaultScreenHeight = 1080;
                PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
                PlayerSettings.runInBackground = true;

                const string logoAssetPath = "Assets/Icons/KerekeLogo.png";
                if (File.Exists(logoAssetPath))
                {
                    AssetDatabase.ImportAsset(logoAssetPath, ImportAssetOptions.ForceUpdate);
                    var importer = AssetImporter.GetAtPath(logoAssetPath) as TextureImporter;
                    if (importer != null)
                    {
                        bool dirty = false;
                        if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; dirty = true; }
                        if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; dirty = true; }
                        if (importer.mipmapEnabled) { importer.mipmapEnabled = false; dirty = true; }
                        if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; dirty = true; }
                        if (!importer.isReadable) { importer.isReadable = true; dirty = true; }
                        if (importer.maxTextureSize < 1024) { importer.maxTextureSize = 1024; dirty = true; }
                        if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                        if (dirty) importer.SaveAndReimport();
                    }

                    var iconTex = AssetDatabase.LoadAssetAtPath<Texture2D>(logoAssetPath);
                    if (iconTex != null)
                    {
                        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { iconTex }, IconKind.Application);
                        int[] iconSizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Application);
                        int count = (iconSizes != null && iconSizes.Length > 0) ? iconSizes.Length : 1;
                        var standaloneIcons = new Texture2D[count];
                        for (int i = 0; i < count; i++) standaloneIcons[i] = iconTex;
                        PlayerSettings.SetIcons(NamedBuildTarget.Standalone, standaloneIcons, IconKind.Application);
                        sb.AppendLine($"[Icon] Aplicado {logoAssetPath} ({iconTex.width}x{iconTex.height}) como icono principal y Standalone.");
                    }
                }

                string expImportStatus = ImportExplosionGlb.EnsureImported(true);
                sb.AppendLine($"[FX] {expImportStatus}");

                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                sb.AppendLine($"[Scene] Guardada {ScenePath} y configurada como escena principal en EditorBuildSettings.");

                Directory.CreateDirectory("Builds");
                var opts = new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = OutputExePath,
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                };

                BuildReport report = BuildPipeline.BuildPlayer(opts);
                BuildSummary summary = report.summary;
                sb.AppendLine($"[Build] Result={summary.result} | Errors={summary.totalErrors} | Warnings={summary.totalWarnings} | " +
                              $"SizeMB={(summary.totalSize / (1024f * 1024f)):F2} | Time={summary.totalTime.TotalSeconds:F1}s | Output={Path.GetFullPath(OutputExePath)}");

                if (summary.result == BuildResult.Succeeded)
                {
                    if (File.Exists("steam_appid.txt"))
                    {
                        File.Copy("steam_appid.txt", Path.Combine("Builds", "steam_appid.txt"), true);
                    }
                    Debug.Log($"[Kereke] Build Windows completado: {Path.GetFullPath(OutputExePath)} ({summary.totalSize / (1024f * 1024f):F1} MB)");
                }
                else
                {
                    Debug.LogError($"[Kereke] Build Windows falló: {summary.result} ({summary.totalErrors} errores)");
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine($"[EXCEPTION] {ex}");
                Debug.LogError($"[Kereke] Excepción en VerifyMapsAndBuildExe: {ex}");
            }
            finally
            {
                Directory.CreateDirectory("Logs");
                File.WriteAllText(ReportPath, sb.ToString(), Encoding.UTF8);
            }
        }
    }
}
