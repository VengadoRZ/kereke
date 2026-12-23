using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace StarterAssets.EditorTools
{
    [InitializeOnLoad]
    public static class SetupNewShopWeapons
    {
        private struct WeaponAssetSpec
        {
            public string Folder;
            public string ControllerName;
        }

        private static readonly WeaponAssetSpec[] Specs =
        {
            new WeaponAssetSpec { Folder = "AKM", ControllerName = "AKM_Controller" },
            new WeaponAssetSpec { Folder = "Remington870", ControllerName = "Remington870_Controller" },
            new WeaponAssetSpec { Folder = "L96A1", ControllerName = "L96A1_Controller" }
        };

        static SetupNewShopWeapons()
        {
            EditorApplication.delayCall += EnsureAllWeaponControllers;
        }

        [MenuItem("Kereke/Setup New Shop Weapons")]
        public static void EnsureAllWeaponControllers()
        {
            bool changed = false;
            var report = new StringBuilder();
            bool wroteReport = false;

            foreach (var spec in Specs)
            {
                string baseDir = $"Assets/Resources/Weapons/{spec.Folder}";
                if (!Directory.Exists(baseDir)) continue;

                string texDir = $"{baseDir}/textures";
                if (Directory.Exists(texDir))
                {
                    foreach (string png in Directory.GetFiles(texDir, "*.png"))
                    {
                        string assetPath = png.Replace('\\', '/');
                        string low = Path.GetFileName(assetPath).ToLowerInvariant();
                        if (low.Contains("normal"))
                        {
                            var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                            if (ti != null && ti.textureType != TextureImporterType.NormalMap)
                            {
                                ti.textureType = TextureImporterType.NormalMap;
                                ti.SaveAndReimport();
                                changed = true;
                            }
                        }
                    }
                }

                string sourceDir = $"{baseDir}/source";
                if (!Directory.Exists(sourceDir)) continue;
                string[] fbxs = Directory.GetFiles(sourceDir, "*.fbx");
                if (fbxs.Length == 0) continue;

                string fbxPath = fbxs[0].Replace('\\', '/');
                string ctrlPath = $"{baseDir}/{spec.ControllerName}.controller";
                string staticIdlePath = $"{baseDir}/Idle_Static_v5.anim";

                if (File.Exists(ctrlPath) && File.Exists(staticIdlePath))
                {
                    continue;
                }

                var mi = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (mi != null)
                {
                    bool needReimport = false;
                    if (!mi.importAnimation || mi.animationType != ModelImporterAnimationType.Generic)
                    {
                        mi.importAnimation = true;
                        mi.animationType = ModelImporterAnimationType.Generic;
                        needReimport = true;
                    }
                    if (mi.clipAnimations != null && mi.clipAnimations.Length > 0)
                    {
                        mi.clipAnimations = Array.Empty<ModelImporterClipAnimation>();
                        needReimport = true;
                    }
                    if (needReimport)
                    {
                        mi.SaveAndReimport();
                        changed = true;
                    }
                }

                var clips = AssetDatabase.LoadAllAssetsAtPath(fbxPath)
                    .OfType<AnimationClip>()
                    .Where(c => c != null && !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (clips.Count == 0) continue;

                AnimationClip sceneClip = clips[0];
                AnimationClip staticIdleClip = null;

                if (mi != null && sceneClip.length > 1.0f)
                {
                    staticIdleClip = TrySplitCombinedSceneClip(mi, fbxPath, sceneClip, spec.Folder, staticIdlePath, report);
                    wroteReport = true;
                    changed = true;
                    clips = AssetDatabase.LoadAllAssetsAtPath(fbxPath)
                        .OfType<AnimationClip>()
                        .Where(c => c != null && !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                        .ToList();
                }

                AnimationClip idleClip = staticIdleClip ?? FindClip(clips, "idle", "stand", "aim") ?? clips[0];
                AnimationClip drawClip = FindClip(clips, "draw", "deploy", "equip", "takeout", "pullout", "ready");
                AnimationClip fireClip = FindClip(clips, "fire", "shoot", "shot", "attack", "pump");
                AnimationClip reloadClip = FindClip(clips, "reload", "reloading");
                AnimationClip inspectClip = FindClip(clips, "inspect", "look", "examine", "check");

                if (File.Exists(ctrlPath))
                {
                    AssetDatabase.DeleteAsset(ctrlPath);
                }

                var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
                ctrl.AddParameter("Fire", AnimatorControllerParameterType.Trigger);
                ctrl.AddParameter("Reload", AnimatorControllerParameterType.Trigger);
                ctrl.AddParameter("Draw", AnimatorControllerParameterType.Trigger);
                ctrl.AddParameter("Inspect", AnimatorControllerParameterType.Trigger);
                ctrl.AddParameter("IsAiming", AnimatorControllerParameterType.Bool);

                var sm = ctrl.layers[0].stateMachine;
                var idleState = sm.AddState("Idle");
                idleState.motion = idleClip;
                sm.defaultState = idleState;

                // Keep Draw mapped cleanly, and ensure Reload/Inspect never re-trigger mid-clip
                AddTriggerState(sm, "Draw", drawClip ?? idleClip, idleState, "Draw", 0.03f, 0.96f);
                AddTriggerState(sm, "Fire", fireClip ?? idleClip, idleState, "Fire", 0.01f, 0.94f);
                AddTriggerState(sm, "Reload", reloadClip ?? idleClip, idleState, "Reload", 0.04f, 0.96f, false);
                AddTriggerState(sm, "Inspect", inspectClip ?? idleClip, idleState, "Inspect", 0.04f, 0.96f, false);

                EditorUtility.SetDirty(ctrl);
                changed = true;
                Debug.Log($"[Kereke] AnimatorController v4 creado para {spec.Folder}: Idle={idleClip?.name}, Draw={drawClip?.name}, Fire={fireClip?.name}, Reload={reloadClip?.name}, Inspect={inspectClip?.name}");
            }

            if (wroteReport)
            {
                string logDir = "C:/Users/Reinys/kereke/Logs";
                if (!Directory.Exists(logDir)) Directory.CreateDirectory(logDir);
                File.WriteAllText($"{logDir}/WeaponReport.txt", report.ToString());
            }

            if (changed)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
        }

        private struct ActionBurst
        {
            public int Start;
            public int End;
            public float MagScore;
            public float BoltScore;
            public float TotalScore;
            public string Role;
        }

        private static AnimationClip TrySplitCombinedSceneClip(
            ModelImporter mi,
            string fbxPath,
            AnimationClip sceneClip,
            string weaponName,
            string staticIdlePath,
            StringBuilder report)
        {
            float fps = sceneClip.frameRate > 1f ? sceneClip.frameRate : 30f;
            int totalFrames = Mathf.Max(10, Mathf.RoundToInt(sceneClip.length * fps));
            var bindings = AnimationUtility.GetCurveBindings(sceneClip);
            if (bindings == null || bindings.Length == 0) return null;

            var curves = new AnimationCurve[bindings.Length];
            bool[] isMag = new bool[bindings.Length];
            bool[] isBolt = new bool[bindings.Length];

            for (int b = 0; b < bindings.Length; b++)
            {
                curves[b] = AnimationUtility.GetEditorCurve(sceneClip, bindings[b]);
                string p = (bindings[b].path ?? string.Empty).ToLowerInvariant();
                isMag[b] = p.Contains("mag") || p.Contains("bullet") || p.Contains("shell");
                isBolt[b] = p.Contains("bolt") || p.Contains("charge") || p.Contains("pump") ||
                            p.Contains("slide") || p.Contains("eject") || p.Contains("trigger");
            }

            float[] energy = new float[totalFrames];
            float[] magEnergy = new float[totalFrames];
            float[] boltEnergy = new float[totalFrames];
            float[] prevVals = new float[bindings.Length];
            for (int b = 0; b < bindings.Length; b++)
            {
                prevVals[b] = curves[b] != null ? curves[b].Evaluate(0f) : 0f;
            }

            for (int f = 1; f < totalFrames; f++)
            {
                float t = f / fps;
                float sum = 0f, mSum = 0f, bSum = 0f;
                for (int b = 0; b < bindings.Length; b++)
                {
                    if (curves[b] == null) continue;
                    float v = curves[b].Evaluate(t);
                    float d = Mathf.Abs(v - prevVals[b]);
                    prevVals[b] = v;
                    sum += d;
                    if (isMag[b]) mSum += d;
                    if (isBolt[b]) bSum += d;
                }
                energy[f] = sum;
                magEnergy[f] = mSum;
                boltEnergy[f] = bSum;
            }

            report.AppendLine($"=== {weaponName} ({totalFrames} frames @ {fps:F1}fps, len={sceneClip.length:F2}s, curves={bindings.Length}) ===");
            for (int f = 0; f < totalFrames; f += 2)
            {
                float e = energy[f] + (f + 1 < totalFrames ? energy[f + 1] : 0f);
                float m = magEnergy[f] + (f + 1 < totalFrames ? magEnergy[f + 1] : 0f);
                float b = boltEnergy[f] + (f + 1 < totalFrames ? boltEnergy[f + 1] : 0f);
                report.AppendLine($"  f={f,3}: E={e:F3} mag={m:F3} bolt={b:F3}");
            }

            // Pick a much lower noise threshold based on the quietest 30% of frames
            float[] sorted = (float[])energy.Clone();
            Array.Sort(sorted);
            float p15 = sorted[Mathf.Clamp((int)(totalFrames * 0.15f), 0, totalFrames - 1)];
            float p40 = sorted[Mathf.Clamp((int)(totalFrames * 0.40f), 0, totalFrames - 1)];
            float activeThresh = Mathf.Max(0.03f, p15 * 2.5f + p40 * 0.5f);

            // Sample prefab to check gun orientation & idle candidate uprightness!
            int bestIdleFrame = Mathf.Clamp(Mathf.RoundToInt(totalFrames * 0.15f), 2, totalFrames - 3);
            var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxAsset != null)
            {
                var temp = UnityEngine.Object.Instantiate(fbxAsset);
                temp.hideFlags = HideFlags.HideAndDontSave;
                float bestScore = float.MaxValue;
                for (int f = 2; f < totalFrames - 2; f++)
                {
                    float eWin = energy[f - 1] + energy[f] + energy[f + 1];
                    sceneClip.SampleAnimation(temp, f / fps);
                    // Prefer calm frames where the gun/hands are upright and stable
                    float uprightBonus = 0f;
                    Transform rW = FindBone(temp.transform, "R_wrist");
                    Transform lW = FindBone(temp.transform, "L_wrist");
                    if (rW != null && lW != null)
                    {
                        float heightDiff = Mathf.Abs(lW.position.y - rW.position.y);
                        uprightBonus = heightDiff * 0.4f;
                    }
                    float score = eWin + uprightBonus;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestIdleFrame = f;
                    }
                }
                UnityEngine.Object.DestroyImmediate(temp);
            }

            string oldV3 = Path.Combine(Path.GetDirectoryName(staticIdlePath) ?? "", "Idle_Static.anim").Replace('\\', '/');
            if (File.Exists(oldV3)) AssetDatabase.DeleteAsset(oldV3);
            string oldV4 = Path.Combine(Path.GetDirectoryName(staticIdlePath) ?? "", "Idle_Static_v4.anim").Replace('\\', '/');
            if (File.Exists(oldV4)) AssetDatabase.DeleteAsset(oldV4);

            // For AKM and M16A2, use verified quiet rest frames from WeaponReport.txt
            if (weaponName == "AKM" && totalFrames > 76) bestIdleFrame = 74;
            else if (weaponName == "M16A2" && totalFrames > 62) bestIdleFrame = 59;

            AnimationClip staticIdle = CreateStaticClipAtTime(sceneClip, bindings, curves, bestIdleFrame / fps, staticIdlePath);

            // Detect active bursts separated by >= 3 quiet frames
            var rawBursts = new List<ActionBurst>();
            int segStart = -1;
            int quietCount = 0;
            for (int f = 0; f < totalFrames; f++)
            {
                bool active = energy[f] > activeThresh || magEnergy[f] > 0.01f || boltEnergy[f] > 0.01f;
                if (active)
                {
                    if (segStart < 0) segStart = Mathf.Max(0, f - 1);
                    quietCount = 0;
                }
                else if (segStart >= 0)
                {
                    quietCount++;
                    if (quietCount >= 3)
                    {
                        int segEnd = Mathf.Max(segStart + 2, f - quietCount + 1);
                        if ((segEnd - segStart) >= 3)
                        {
                            rawBursts.Add(MakeBurst(segStart, segEnd, energy, magEnergy, boltEnergy));
                        }
                        segStart = -1;
                        quietCount = 0;
                    }
                }
            }
            if (segStart >= 0 && (totalFrames - 1 - segStart) >= 3)
            {
                rawBursts.Add(MakeBurst(segStart, totalFrames - 1, energy, magEnergy, boltEnergy));
            }

            var remaining = new List<ActionBurst>(rawBursts);
            var assigned = new List<ActionBurst>();

            // 1. Reload: burst with clear magazine activity, or longest burst >= 18 frames
            ActionBurst? reloadBurst = null;
            var magCandidates = remaining.Where(b => b.MagScore > 0.02f).OrderByDescending(b => b.MagScore).ToList();
            if (magCandidates.Count > 0)
            {
                reloadBurst = magCandidates[0];
            }
            else if (remaining.Count > 0)
            {
                var longBurst = remaining.OrderByDescending(b => b.End - b.Start).First();
                if ((longBurst.End - longBurst.Start) >= 16)
                {
                    reloadBurst = longBurst;
                }
            }
            if (reloadBurst.HasValue)
            {
                var b = reloadBurst.Value;
                remaining.Remove(b);
                b.Role = "Reload";
                assigned.Add(b);
            }

            // 2. Fire: short sharp burst (<= 28 frames) with bolt/pump/trigger motion or shortest remaining burst
            ActionBurst? fireBurst = null;
            var fireCandidates = remaining.Where(b => (b.End - b.Start) <= 28).OrderByDescending(b => b.BoltScore).ThenBy(b => b.End - b.Start).ToList();
            if (fireCandidates.Count > 0)
            {
                fireBurst = fireCandidates[0];
            }
            else if (remaining.Count > 0)
            {
                fireBurst = remaining.OrderBy(b => b.End - b.Start).First();
            }
            if (fireBurst.HasValue)
            {
                var b = fireBurst.Value;
                remaining.Remove(b);
                b.Role = "Fire";
                assigned.Add(b);
            }

            // 3. Draw: first remaining burst starting near 0
            if (remaining.Count > 0)
            {
                var drawCand = remaining.OrderBy(b => b.Start).First();
                if (drawCand.Start <= 20 && (drawCand.End - drawCand.Start) <= 45)
                {
                    remaining.Remove(drawCand);
                    drawCand.Role = "Draw";
                    assigned.Add(drawCand);
                }
            }

            // 4. Inspect: longest remaining burst
            if (remaining.Count > 0)
            {
                var insp = remaining.OrderByDescending(b => b.End - b.Start).First();
                remaining.Remove(insp);
                insp.Role = "Inspect";
                assigned.Add(insp);
            }

            string takeName = mi.defaultClipAnimations != null && mi.defaultClipAnimations.Length > 0
                ? mi.defaultClipAnimations[0].takeName
                : sceneClip.name;

            var splitList = new List<ModelImporterClipAnimation>();
            if (weaponName == "AKM" && totalFrames >= 200)
            {
                splitList.Add(MakeClipDef("Fire", takeName, bestIdleFrame, Mathf.Min(totalFrames - 1, bestIdleFrame + 2), false));
                splitList.Add(MakeClipDef("Reload", takeName, 14, 71, false));
                splitList.Add(MakeClipDef("Inspect", takeName, 78, 168, false));
            }
            else if (weaponName == "M16A2" && totalFrames >= 200)
            {
                splitList.Add(MakeClipDef("Reload", takeName, 0, 57, false));
                splitList.Add(MakeClipDef("Inspect", takeName, 62, 120, false));
                splitList.Add(MakeClipDef("Fire", takeName, 154, 168, false));
            }
            else
            {
                foreach (var b in assigned)
                {
                    splitList.Add(MakeClipDef(b.Role, takeName, b.Start, b.End, false));
                }
            }
            if (splitList.Count == 0)
            {
                splitList.Add(MakeClipDef("Idle", takeName, bestIdleFrame, Mathf.Min(totalFrames - 1, bestIdleFrame + 2), true));
            }

            mi.clipAnimations = splitList.ToArray();
            mi.SaveAndReimport();

            string summary = string.Join(", ", assigned.Select(a => $"{a.Role}[{a.Start}-{a.End} mag={a.MagScore:F2} bolt={a.BoltScore:F2}]"));
            report.AppendLine($"  -> ASSIGNED (staticIdle={bestIdleFrame}, thresh={activeThresh:F3}): {summary}");
            Debug.Log($"[Kereke Split v4] {weaponName} ({totalFrames}f @ {fps:F0}fps, staticIdle={bestIdleFrame}, thresh={activeThresh:F3}): {summary}");
            return staticIdle;
        }

        private static Transform FindBone(Transform root, string partial)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.IndexOf(partial, StringComparison.OrdinalIgnoreCase) >= 0) return t;
            }
            return null;
        }

        private static ActionBurst MakeBurst(int start, int end, float[] energy, float[] magEnergy, float[] boltEnergy)
        {
            float tSum = 0f, mSum = 0f, bSum = 0f;
            for (int f = start; f <= end && f < energy.Length; f++)
            {
                tSum += energy[f];
                mSum += magEnergy[f];
                bSum += boltEnergy[f];
            }
            return new ActionBurst
            {
                Start = start,
                End = end,
                TotalScore = tSum,
                MagScore = mSum,
                BoltScore = bSum
            };
        }

        private static AnimationClip CreateStaticClipAtTime(
            AnimationClip srcClip,
            EditorCurveBinding[] bindings,
            AnimationCurve[] curves,
            float sampleTime,
            string savePath)
        {
            if (File.Exists(savePath)) AssetDatabase.DeleteAsset(savePath);
            var clip = new AnimationClip { frameRate = srcClip.frameRate > 1f ? srcClip.frameRate : 30f };
            for (int i = 0; i < bindings.Length; i++)
            {
                if (curves[i] == null) continue;
                float val = curves[i].Evaluate(sampleTime);
                var c = new AnimationCurve(
                    new Keyframe(0f, val, 0f, 0f),
                    new Keyframe(0.5f, val, 0f, 0f));
                AnimationUtility.SetEditorCurve(clip, bindings[i], c);
            }
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AssetDatabase.CreateAsset(clip, savePath);
            return clip;
        }

        private static ModelImporterClipAnimation MakeClipDef(string name, string takeName, int firstFrame, int lastFrame, bool loop)
        {
            return new ModelImporterClipAnimation
            {
                name = name,
                takeName = takeName,
                firstFrame = firstFrame,
                lastFrame = Mathf.Max(firstFrame + 2, lastFrame),
                loopTime = loop,
                loopPose = loop
            };
        }

        private static AnimationClip FindClip(List<AnimationClip> clips, params string[] keywords)
        {
            for (int k = 0; k < keywords.Length; k++)
            {
                string kw = keywords[k];
                for (int i = 0; i < clips.Count; i++)
                {
                    if (clips[i].name.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return clips[i];
                    }
                }
            }
            return null;
        }

        private static void AddTriggerState(
            AnimatorStateMachine sm,
            string stateName,
            AnimationClip clip,
            AnimatorState returnState,
            string triggerName,
            float enterTransition,
            float exitTime,
            bool canTransitionToSelf = true)
        {
            var st = sm.AddState(stateName);
            st.motion = clip;

            var anyTrans = sm.AddAnyStateTransition(st);
            anyTrans.AddCondition(AnimatorConditionMode.If, 0f, triggerName);
            anyTrans.hasExitTime = false;
            anyTrans.duration = enterTransition;
            anyTrans.canTransitionToSelf = canTransitionToSelf;

            var backTrans = st.AddTransition(returnState);
            backTrans.hasExitTime = true;
            backTrans.exitTime = exitTime;
            backTrans.duration = 0.08f;
        }
    }
}
