using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Controla los volúmenes individuales (General, Disparos y Pasos) persistidos en PlayerPrefs.
    /// </summary>
    public static class TacticalAudioSettings
    {
        private const string PrefMasterKey = "Kereke_Vol";
        private const string PrefShotsKey = "Kereke_VolShots";
        private const string PrefStepsKey = "Kereke_VolSteps";

        private static bool _loaded;
        private static float _master = 0.85f;
        private static float _shots = 0.85f;
        private static float _steps = 1.0f;

        public static float MasterVolume
        {
            get { EnsureLoaded(); return _master; }
        }

        public static float ShotsVolume
        {
            get { EnsureLoaded(); return _shots; }
        }

        public static float StepsVolume
        {
            get { EnsureLoaded(); return _steps; }
        }

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            _master = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMasterKey, 0.85f));
            _shots = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefShotsKey, 0.85f));
            _steps = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefStepsKey, 1.0f));
            AudioListener.volume = _master;
        }

        public static void SetMasterVolume(float v, bool save = true)
        {
            EnsureLoaded();
            _master = Mathf.Clamp01(v);
            AudioListener.volume = _master;
            if (save) PlayerPrefs.SetFloat(PrefMasterKey, _master);
        }

        public static void SetShotsVolume(float v, bool save = true)
        {
            EnsureLoaded();
            _shots = Mathf.Clamp01(v);
            if (save) PlayerPrefs.SetFloat(PrefShotsKey, _shots);
        }

        public static void SetStepsVolume(float v, bool save = true)
        {
            EnsureLoaded();
            _steps = Mathf.Clamp01(v);
            if (save) PlayerPrefs.SetFloat(PrefStepsKey, _steps);
        }

        public static void SaveAll()
        {
            EnsureLoaded();
            PlayerPrefs.SetFloat(PrefMasterKey, _master);
            PlayerPrefs.SetFloat(PrefShotsKey, _shots);
            PlayerPrefs.SetFloat(PrefStepsKey, _steps);
            PlayerPrefs.Save();
        }
    }
}
