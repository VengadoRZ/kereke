using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace StarterAssets
{
    public enum GraphicsQualityPreset
    {
        BajoCanaima = 0,
        Medio = 1,
        Alto = 2
    }

    public enum FpsCapMode
    {
        Cap60 = 0,
        Unlimited = 1,
        VSync = 2
    }

    /// <summary>
    /// Administra los perfiles gráficos (Bajo Canaima / Medio / Alto), VSync/FPS y optimizaciones
    /// de URP, iluminación, sombras, post-procesado y partículas en tiempo real.
    /// </summary>
    public static class TacticalGraphicsSettings
    {
        private const string PrefQualityKey = "Kereke_GraphicsQuality";
        private const string PrefFpsCapKey = "Kereke_FpsCap";

        private static bool _initialized;
        private static GraphicsQualityPreset _preset = GraphicsQualityPreset.Alto;
        private static FpsCapMode _fpsCap = FpsCapMode.Cap60;
        private static bool _autoDetectedLowEnd;

        private static readonly Dictionary<Light, LightShadows> OriginalLightShadows = new Dictionary<Light, LightShadows>();
        private static readonly Dictionary<Camera, float> OriginalCamFarClip = new Dictionary<Camera, float>();

        public static GraphicsQualityPreset CurrentPreset
        {
            get
            {
                EnsureInitialized();
                return _preset;
            }
        }

        public static FpsCapMode CurrentFpsCap
        {
            get
            {
                EnsureInitialized();
                return _fpsCap;
            }
        }

        public static bool IsLowQuality => CurrentPreset == GraphicsQualityPreset.BajoCanaima;
        public static bool IsMediumQuality => CurrentPreset == GraphicsQualityPreset.Medio;
        public static bool WasAutoDetectedLowEnd => _autoDetectedLowEnd;

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            _autoDetectedLowEnd = DetectLowEndHardware();
            if (PlayerPrefs.HasKey(PrefQualityKey))
            {
                _preset = (GraphicsQualityPreset)Mathf.Clamp(PlayerPrefs.GetInt(PrefQualityKey, 2), 0, 2);
            }
            else
            {
                _preset = DetectRecommendedPreset();
            }

            if (PlayerPrefs.HasKey(PrefFpsCapKey))
            {
                _fpsCap = (FpsCapMode)Mathf.Clamp(PlayerPrefs.GetInt(PrefFpsCapKey, 0), 0, 2);
            }
            else
            {
                _fpsCap = _preset == GraphicsQualityPreset.Alto ? FpsCapMode.Unlimited : FpsCapMode.Cap60;
            }
        }

        private static bool DetectLowEndHardware()
        {
            string gpu = (SystemInfo.graphicsDeviceName ?? string.Empty).ToLowerInvariant();
            bool isBasicIntel = gpu.Contains("intel") && !gpu.Contains("arc") && !gpu.Contains("iris");
            bool isLowVram = SystemInfo.graphicsMemorySize > 0 && SystemInfo.graphicsMemorySize <= 1536;
            bool isWeakCpu = SystemInfo.processorCount <= 4 && SystemInfo.graphicsMemorySize <= 2048;
            return isBasicIntel || isLowVram || isWeakCpu;
        }

        private static GraphicsQualityPreset DetectRecommendedPreset()
        {
            if (DetectLowEndHardware()) return GraphicsQualityPreset.BajoCanaima;
            if (SystemInfo.graphicsMemorySize >= 4096 && SystemInfo.processorCount >= 6)
            {
                return GraphicsQualityPreset.Alto;
            }
            return GraphicsQualityPreset.Medio;
        }

        public static void SetPreset(GraphicsQualityPreset preset, bool save = true)
        {
            EnsureInitialized();
            _preset = preset;
            if (save)
            {
                PlayerPrefs.SetInt(PrefQualityKey, (int)_preset);
                PlayerPrefs.Save();
            }
            ApplyAll();
        }

        public static void SetFpsCap(FpsCapMode mode, bool save = true)
        {
            EnsureInitialized();
            _fpsCap = mode;
            if (save)
            {
                PlayerPrefs.SetInt(PrefFpsCapKey, (int)_fpsCap);
                PlayerPrefs.Save();
            }
            ApplyFpsAndVsync();
        }

        public static string GetPresetLabel(GraphicsQualityPreset preset)
        {
            switch (preset)
            {
                case GraphicsQualityPreset.BajoCanaima: return "Bajo";
                case GraphicsQualityPreset.Medio: return "Medio";
                default: return "Alto";
            }
        }

        public static string GetFpsCapLabel(FpsCapMode mode)
        {
            switch (mode)
            {
                case FpsCapMode.Cap60: return "60 FPS";
                case FpsCapMode.VSync: return "VSync";
                default: return "Sin límite";
            }
        }

        public static void ApplyAll()
        {
            EnsureInitialized();

            // Índice en ProjectSettings/QualitySettings:
            // 0 = Very Low (usa Mobile_RPAsset sin SSAO)
            // 2 = Medium (usa Mobile_RPAsset sin SSAO)
            // 5 = Ultra (usa PC_RPAsset con SSAO, HDR y sombras completas)
            int targetQualityIdx = _preset == GraphicsQualityPreset.BajoCanaima
                ? 0
                : (_preset == GraphicsQualityPreset.Medio ? 2 : 5);
            if (QualitySettings.GetQualityLevel() != targetQualityIdx)
            {
                QualitySettings.SetQualityLevel(targetQualityIdx, true);
            }

            if (_preset == GraphicsQualityPreset.BajoCanaima)
            {
                QualitySettings.shadows = UnityEngine.ShadowQuality.Disable;
                QualitySettings.shadowResolution = UnityEngine.ShadowResolution.Low;
                QualitySettings.shadowDistance = 0f;
                QualitySettings.skinWeights = SkinWeights.TwoBones;
                QualitySettings.globalTextureMipmapLimit = 0;
                QualitySettings.antiAliasing = 0;
                QualitySettings.softParticles = false;
                QualitySettings.realtimeReflectionProbes = false;
                QualitySettings.lodBias = 0.65f;
                QualitySettings.pixelLightCount = 1;
                QualitySettings.particleRaycastBudget = 16;
            }
            else if (_preset == GraphicsQualityPreset.Medio)
            {
                QualitySettings.shadows = UnityEngine.ShadowQuality.HardOnly;
                QualitySettings.shadowResolution = UnityEngine.ShadowResolution.Low;
                QualitySettings.shadowDistance = 28f;
                QualitySettings.skinWeights = SkinWeights.TwoBones;
                QualitySettings.globalTextureMipmapLimit = 0;
                QualitySettings.antiAliasing = 0;
                QualitySettings.softParticles = false;
                QualitySettings.realtimeReflectionProbes = false;
                QualitySettings.lodBias = 0.9f;
                QualitySettings.pixelLightCount = 2;
                QualitySettings.particleRaycastBudget = 64;
            }
            else
            {
                QualitySettings.shadows = UnityEngine.ShadowQuality.All;
                QualitySettings.shadowResolution = UnityEngine.ShadowResolution.High;
                QualitySettings.shadowDistance = 50f;
                QualitySettings.skinWeights = SkinWeights.FourBones;
                QualitySettings.globalTextureMipmapLimit = 0;
                QualitySettings.antiAliasing = 0;
                QualitySettings.softParticles = true;
                QualitySettings.realtimeReflectionProbes = true;
                QualitySettings.lodBias = 1.5f;
                QualitySettings.pixelLightCount = 4;
                QualitySettings.particleRaycastBudget = 256;
            }

#if !UNITY_EDITOR
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                if (_preset == GraphicsQualityPreset.BajoCanaima)
                {
                    urp.renderScale = 0.72f;
                    urp.supportsHDR = false;
                    urp.msaaSampleCount = 1;
                    urp.shadowDistance = 0f;
                    urp.shadowCascadeCount = 1;
                }
                else if (_preset == GraphicsQualityPreset.Medio)
                {
                    urp.renderScale = 0.85f;
                    urp.supportsHDR = false;
                    urp.msaaSampleCount = 1;
                    urp.shadowDistance = 28f;
                    urp.shadowCascadeCount = 1;
                }
                else
                {
                    urp.renderScale = 1.0f;
                    urp.supportsHDR = true;
                    urp.msaaSampleCount = 1;
                    urp.shadowDistance = 50f;
                    urp.shadowCascadeCount = 4;
                }
            }
#endif

            ApplyFpsAndVsync();
            ApplySceneLightingAndCameras();
        }

        private static void ApplyFpsAndVsync()
        {
            switch (_fpsCap)
            {
                case FpsCapMode.VSync:
                    QualitySettings.vSyncCount = 1;
                    Application.targetFrameRate = -1;
                    break;
                case FpsCapMode.Cap60:
                    QualitySettings.vSyncCount = 0;
                    Application.targetFrameRate = 60;
                    break;
                default:
                    QualitySettings.vSyncCount = 0;
                    Application.targetFrameRate = -1;
                    break;
            }
        }

        public static void ApplySceneLightingAndCameras()
        {
            EnsureInitialized();
            bool isLow = _preset == GraphicsQualityPreset.BajoCanaima;
            bool isHigh = _preset == GraphicsQualityPreset.Alto;

            var cameras = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera cam = cameras[i];
                if (cam == null) continue;

                if (!OriginalCamFarClip.TryGetValue(cam, out float origFar))
                {
                    origFar = cam.farClipPlane;
                    OriginalCamFarClip[cam] = origFar;
                }

                cam.allowHDR = isHigh;
                cam.allowMSAA = false;
                cam.farClipPlane = isLow ? Mathf.Min(origFar, 220f) : (_preset == GraphicsQualityPreset.Medio ? Mathf.Min(origFar, 340f) : origFar);

                var camData = cam.GetComponent<UniversalAdditionalCameraData>();
                if (camData != null)
                {
                    camData.renderPostProcessing = isHigh;
                    camData.renderShadows = !isLow;
                    camData.antialiasing = AntialiasingMode.None;
                    camData.requiresDepthOption = isHigh ? CameraOverrideOption.UsePipelineSettings : CameraOverrideOption.Off;
                    camData.requiresColorOption = isHigh ? CameraOverrideOption.UsePipelineSettings : CameraOverrideOption.Off;
                }
            }

            var volumes = Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < volumes.Length; i++)
            {
                if (volumes[i] != null) volumes[i].enabled = isHigh;
            }

            var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                Light l = lights[i];
                if (l == null) continue;

                if (!OriginalLightShadows.TryGetValue(l, out LightShadows origShadows))
                {
                    origShadows = l.shadows;
                    OriginalLightShadows[l] = origShadows;
                }

                if (isLow)
                {
                    l.shadows = LightShadows.None;
                }
                else if (_preset == GraphicsQualityPreset.Medio)
                {
                    l.shadows = origShadows == LightShadows.None ? LightShadows.None : LightShadows.Hard;
                }
                else
                {
                    l.shadows = origShadows;
                }
            }
        }
    }
}
