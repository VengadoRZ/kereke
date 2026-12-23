using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Carga y cachea sonidos reales de Counter-Strike 1.6 desde Resources/Audio/Weapons/.
    /// </summary>
    public static class TacticalWeaponAudio
    {
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        public static AudioClip Load(string clipName)
        {
            if (string.IsNullOrEmpty(clipName)) return null;
            if (Cache.TryGetValue(clipName, out AudioClip cached)) return cached;

            AudioClip clip = Resources.Load<AudioClip>("Audio/Weapons/" + clipName);
            Cache[clipName] = clip;
            return clip;
        }

        public static AudioClip GetShootClip(string weaponName, int slotNumber)
        {
            if (slotNumber == 2) return Load("usp_unsil-1") ?? Load("usp1");
            if (!string.IsNullOrEmpty(weaponName))
            {
                if (weaponName.IndexOf("AK-47", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    weaponName.IndexOf("AKM", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return Load("ak47-2");
                }
                if (weaponName.IndexOf("Remington", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return Load("m3-1");
                }
                if (weaponName.IndexOf("L96", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return Load("awp1");
                }
            }
            return Load("m4a1_unsil-1") ?? Load("m4a1_unsil-2") ?? Load("m4a1-1");
        }

        public static AudioClip GetPostShotCycleClip(string weaponName, out float delay)
        {
            delay = 0f;
            if (string.IsNullOrEmpty(weaponName)) return null;
            if (weaponName.IndexOf("Remington", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                delay = 0.28f;
                return Load("m3_pump");
            }
            if (weaponName.IndexOf("L96", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                delay = 0.42f;
                return Load("boltpull1");
            }
            return null;
        }

        public static AudioClip GetDrawClip(string weaponName, int slotNumber)
        {
            if (slotNumber == 3) return Load("knife_deploy1");
            if (slotNumber == 2) return Load("sliderelease1");
            if (slotNumber >= 4) return null;
            if (!string.IsNullOrEmpty(weaponName))
            {
                if (weaponName.IndexOf("AK-47", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    weaponName.IndexOf("AKM", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return Load("boltpull1");
                }
                if (weaponName.IndexOf("Remington", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return Load("m3_pump");
                }
                if (weaponName.IndexOf("L96", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return Load("awp_deploy");
                }
            }
            return Load("m4a1_deploy");
        }

        public static (string clipName, float delay)[] GetReloadSteps(string weaponName, int slotNumber)
        {
            if (slotNumber == 2)
            {
                return new[] { ("usp_clipout", 0.25f), ("clipin1", 1.00f), ("usp_slideback", 1.60f) };
            }
            if (!string.IsNullOrEmpty(weaponName))
            {
                if (weaponName.IndexOf("AK-47", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    weaponName.IndexOf("AKM", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return new[] { ("ak47_clipout", 0.35f), ("ak47_clipin", 1.25f), ("ak47_boltpull", 1.85f) };
                }
                if (weaponName.IndexOf("Remington", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return new[] { ("m3_insertshell", 0.22f), ("m3_insertshell", 0.68f), ("m3_pump", 1.12f) };
                }
                if (weaponName.IndexOf("L96", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return new[] { ("awp_clipout", 0.35f), ("awp_clipin", 1.35f), ("boltpull1", 2.20f) };
                }
            }
            return new[] { ("m4a1_clipout", 0.35f), ("m4a1_clipin", 1.15f), ("m4a1_boltpull", 1.95f) };
        }

        private static AudioSource _radioSource;
        private static float _lastFireInHoleTime = -10f;
        private static readonly Dictionary<string, AudioClip> RadioFallbackCache = new Dictionary<string, AudioClip>();

        private static string[] GetRadioCandidateNames(string radioEvent)
        {
            switch (radioEvent)
            {
                case "bombpl": return new[] { "bombpl", "bomb_planted", "sp_bombpl", "planted" };
                case "bombdef": return new[] { "bombdef", "bomb_defused", "sp_bombdef", "defused" };
                case "terwin": return new[] { "terwin", "terrorists_win", "sp_terwin", "twin" };
                case "ctwin": return new[] { "ctwin", "ct_win", "counter_terrorists_win", "sp_ctwin" };
                case "fireinhole": return new[] { "fireinhole", "fire_in_the_hole", "ct_fireinhole", "sp_fireinhole" };
                case "letsgo": return new[] { "letsgo", "com_go", "go", "moveout", "sp_letsgo" };
                default: return new[] { radioEvent };
            }
        }

        public static AudioClip LoadRadioClip(string radioEvent)
        {
            if (string.IsNullOrEmpty(radioEvent)) return null;
            string[] candidates = GetRadioCandidateNames(radioEvent);
            for (int i = 0; i < candidates.Length; i++)
            {
                string key = "Radio/" + candidates[i];
                if (Cache.TryGetValue(key, out AudioClip cached) && cached != null) return cached;
                AudioClip clip = Resources.Load<AudioClip>("Audio/Radio/" + candidates[i])
                    ?? Resources.Load<AudioClip>("Audio/Weapons/" + candidates[i]);
                if (clip != null)
                {
                    Cache[key] = clip;
                    return clip;
                }
            }
            return GetOrCreateRadioSquelchFallback(radioEvent);
        }

        public static void PlayRadio(string radioEvent, float volume = 0.82f)
        {
            if (string.IsNullOrEmpty(radioEvent)) return;
            if (radioEvent == "fireinhole")
            {
                if (Time.time - _lastFireInHoleTime < 1.2f) return;
                _lastFireInHoleTime = Time.time;
            }

            AudioClip clip = LoadRadioClip(radioEvent);
            if (clip == null) return;

            if (_radioSource == null)
            {
                var go = new GameObject("Kereke_RadioAudio_2D");
                Object.DontDestroyOnLoad(go);
                _radioSource = go.AddComponent<AudioSource>();
                _radioSource.spatialBlend = 0f;
                _radioSource.playOnAwake = false;
            }
            _radioSource.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        private static AudioClip GetOrCreateRadioSquelchFallback(string radioEvent)
        {
            if (RadioFallbackCache.TryGetValue(radioEvent, out AudioClip cached) && cached != null) return cached;

            const int sr = 44100;
            float dur = (radioEvent == "terwin" || radioEvent == "ctwin" || radioEvent == "bombpl" || radioEvent == "bombdef") ? 0.24f : 0.16f;
            int len = Mathf.RoundToInt(sr * dur);
            float[] samples = new float[len];

            float f1 = radioEvent == "terwin" ? 520f : (radioEvent == "ctwin" ? 740f : (radioEvent == "bombpl" ? 880f : (radioEvent == "bombdef" ? 980f : 660f)));
            float f2 = radioEvent == "terwin" ? 660f : (radioEvent == "ctwin" ? 980f : (radioEvent == "bombpl" ? 620f : (radioEvent == "bombdef" ? 1320f : 820f)));

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float u = t / dur;
                float freq = u < 0.45f ? f1 : f2;
                float squelch = (u < 0.14f || u > 0.86f) ? (Mathf.PerlinNoise(t * 2400f, 0.3f) * 2f - 1f) * 0.22f : 0f;
                float tone = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.18f;
                float env = Mathf.Sin(Mathf.PI * u);
                samples[i] = Mathf.Clamp((tone + squelch) * env, -1f, 1f);
            }

            var clip = AudioClip.Create($"RadioFallback_{radioEvent}", len, 1, sr, false);
            clip.SetData(samples, 0);
            RadioFallbackCache[radioEvent] = clip;
            return clip;
        }
    }
}
