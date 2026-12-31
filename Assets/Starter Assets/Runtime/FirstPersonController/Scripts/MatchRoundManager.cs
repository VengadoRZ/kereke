using System.Collections;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;

using UnityEngine.SceneManagement;

namespace StarterAssets
{
    public interface ICombatant
    {
        PlayerTeam Team { get; }
        bool IsAlive { get; }
        Transform Transform { get; }
        Vector3 AimOrigin { get; }
        string DisplayName { get; }
        int Kills { get; }
        int Deaths { get; }
        int Assists { get; }
        int TotalDamage { get; }
        int RoundKills { get; }
        int RoundDamage { get; }
        int MvpCount { get; }
        int CurrentMoney { get; }
        string EquippedWeaponLabel { get; }
        void RecordKill();
        void RecordDeath();
        void RecordAssist();
        void AddRoundDamage(int dmg);
        void RecordMvp();
        void ResetRoundStats();
        void ResetMatchStats();
        void ReceiveDamage(float rawDamage, Vector3 hitPoint, Vector3 hitNormal, bool isHeadshot, ICombatant attacker);
        void ReceiveExplosionDamage(float rawDamage, float distance);
    }

    public struct KillFeedEntry
    {
        public string killerName;
        public PlayerTeam? killerTeam;
        public string victimName;
        public PlayerTeam victimTeam;
        public string weaponName;
        public bool isHeadshot;
        public float timestamp;
    }

    public class DamageHitbox : MonoBehaviour
    {
        public Component ownerComponent;
        public bool isHead = false;
        public float damageMultiplier = 1f;

        public ICombatant Owner => ownerComponent as ICombatant;
    }

    public enum BotDifficulty
    {
        Facil,
        Normal,
        Dificil
    }

    public enum RoundPhase
    {
        BuyFreeze,
        Playing,
        RoundOver,
        MatchOver
    }

    /// <summary>
    /// Controla el bucle completo de rondas Terroristas vs Policias (spawns, bots con IA, economia, C4, marcador y reinicio).
    /// </summary>
    public class MatchRoundManager : MonoBehaviour
    {
        public static MatchRoundManager Instance { get; private set; }

        [Header("Team Counts (Includes Player)")]
        public int terroristsTargetCount = 3;
        public int ctsTargetCount = 3;
        public BotDifficulty botDifficulty = BotDifficulty.Normal;
        public bool startMatchPausedInMenu = true;

        [Header("Round Timing")]
        public float buyFreezeDuration = 15f;
        public float roundDuration = 90f;
        public float roundEndDelay = 4.0f;
        public float buyDuration = 15f;

        [Header("Match Rules (MR12 + Overtime 15 + Halftime Swap)")]
        public int targetWinsStandard = 12;
        public int targetWinsOvertime = 15;
        public int overtimeTriggerTieWins = 11;
        public int halftimeAfterRounds = 6;

        [Header("Scene Points")]
        public Transform terroristSpawn;
        public Transform ctSpawn;
        public Transform bombSiteA;
        public Transform bombSiteB;
        public const float BombSiteHalfExtent = 2.4f;
        public bool IsTacticalMap { get; private set; } = true;
        public CustomMapConfig ActiveCustomMap { get; private set; }

        [Header("Bot Assets")]
        public RuntimeAnimatorController botAnimatorController;
        public AudioClip botShootClip;
        public AudioClip[] botFootstepClips;

        public RoundPhase Phase { get; private set; } = RoundPhase.BuyFreeze;
        public bool IsMatchStarted { get; private set; }
        public bool IsBuyFreezeActive => IsMatchStarted && Phase == RoundPhase.BuyFreeze;
        public int TerroristScore { get; private set; }
        public int CTScore { get; private set; }
        public float RoundTimeRemaining { get; private set; }
        public float BuyWindowRemaining { get; private set; }
        public float BuyFreezeRemaining { get; private set; }
        public int AliveTerrorists { get; private set; }
        public int AliveCTs { get; private set; }
        public string RoundBannerTitle { get; private set; } = string.Empty;
        public string RoundBannerSubtitle { get; private set; } = string.Empty;
        public string LastRoundMvpSummary { get; private set; } = string.Empty;
        public string PlayerDeathReport { get; private set; } = string.Empty;
        public Transform RoundAttackSite { get; private set; }
        public float PlayingStartTime { get; private set; }
        public bool RoundIsFakePush { get; private set; }
        public PlayerTeam? RoundWinner { get; private set; }
        public int RoundNumber { get; private set; }
        public int CurrentTargetWins { get; private set; } = 12;
        public bool IsOvertime { get; private set; }
        public bool HasSwappedSides { get; private set; }
        public bool IsMatchOver { get; private set; }
        public PlayerTeam? MatchWinner { get; private set; }
        public bool IsTutorialMode { get; private set; }
        public bool TutorialMoved { get; private set; }
        public bool TutorialShot { get; private set; }
        public bool TutorialSwitchedWeapon { get; private set; }
        public bool TutorialThrewSmoke { get; private set; }
        public bool TutorialOpenedShop { get; private set; }
        public bool TutorialKilledBot { get; private set; }
        private Vector3 _tutorialStartPos;
        private float _tutorialGrenadeRefillAt;
        private readonly List<Vector3> _tutorialBotHomes = new List<Vector3>();
        private bool _isHalftimeRound;

        private struct CombatDamageEntry
        {
            public float Damage;
            public int Hits;
        }
        private readonly Dictionary<(ICombatant victim, ICombatant attacker), CombatDamageEntry> _roundDamageLog =
            new Dictionary<(ICombatant victim, ICombatant attacker), CombatDamageEntry>();
        private ICombatant _roundPlanter;
        private ICombatant _roundDefuser;

        private readonly List<ICombatant> _combatants = new List<ICombatant>();
        private readonly List<BotAgent> _bots = new List<BotAgent>();
        private readonly List<KillFeedEntry> _killFeed = new List<KillFeedEntry>();
        private readonly List<string> _matchBotNames = new List<string>();
        private static readonly string[] FunnyBotNames =
        {
            "Yusmaryelin",
            "Yurbisley",
            "Yilberkys",
            "Yuleisi Yoleidy",
            "Katiuska del Valle",
            "Yusbely",
            "Yosmery",
            "Yarisma",
            "Zuleidy",
            "Oneyder",
            "Dolar",
            "Yender",
            "Yorbin",
            "Yenderzon",
            "Yosniel",
            "Yorman",
            "Yilber",
            "Yefry",
            "Sailor Moon",
            "Mikasa Ackerman",
            "Sakura Haruno",
            "Hinata Hyuga",
            "Nami",
            "Nico Robin",
            "Bulma",
            "Nezuko Kamado",
            "Shinobu Kocho",
            "Asuka Langley Soryu",
            "Rei Ayanami",
            "Asuna Yuuki",
            "Rem",
            "Hatsune Miku",
            "Yor Forger",
            "Anya Forger",
            "Makima",
            "Power",
            "Zero Two",
            "Frieren"
        };
        public IReadOnlyList<ICombatant> Combatants => _combatants;
        public IReadOnlyList<KillFeedEntry> KillFeed => _killFeed;

        private GameObject _arenaMapRoot;
        private GameObject _tacticoMapRoot;
        private readonly List<CustomMapConfig> _customMaps = new List<CustomMapConfig>();

        private WeaponManager _playerWm;
        private GameObject _terroristTemplate;
        private GameObject _ctTemplate;
        private GameObject _gunVisualTemplate;
        private GameObject _akmVisualTemplate;
        private GameObject _shotgunVisualTemplate;
        private GameObject _sniperVisualTemplate;
        private GameObject _pistolVisualTemplate;
        private GameObject _knifeVisualTemplate;
        private GameObject _c4VisualTemplate;
        private GameObject _heVisualTemplate;
        private GameObject _flashVisualTemplate;
        private GameObject _smokeVisualTemplate;
        private Coroutine _roundEndRoutine;
        private Light _sunLight;
        private Material _runtimeSkybox;
        private bool _initialized;
        private bool _playerDiedLastRound;
        private int _lossStreakT;
        private int _lossStreakCT;
        private float _startBannerUntil;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            buyFreezeDuration = 15f;
            buyDuration = 15f;
            _playerWm = FindAnyObjectByType<WeaponManager>();
            EnsureSceneAnchorsAndNavMesh();
            BuildTemplates();
        }

        private void Start()
        {
            if (GetComponent<KerekeNetworkManager>() == null)
            {
                gameObject.AddComponent<KerekeNetworkManager>();
            }
            if (GetComponent<GameMenuUI>() == null)
            {
                gameObject.AddComponent<GameMenuUI>();
            }
            InitializeMatch();
        }

        private void InitializeMatch()
        {
            if (_initialized) return;
            _initialized = true;

            if (_playerWm == null) _playerWm = FindAnyObjectByType<WeaponManager>();
            if (_terroristTemplate == null && _ctTemplate == null)
            {
                EnsureSceneAnchorsAndNavMesh();
                BuildTemplates();
            }

            if (startMatchPausedInMenu)
            {
                IsMatchStarted = false;
                Time.timeScale = 0f;
                WeaponManager.IsGameMenuBlockingInput = true;
                var inp = _playerWm != null ? _playerWm.GetComponent<StarterAssetsInputs>() : null;
                if (inp != null) inp.SetCursorState(false);
            }
            else
            {
                PlayerTeam initTeam = _playerWm != null ? _playerWm.playerTeam : PlayerTeam.Terrorist;
                StartMatchFromMenu(initTeam, Mathf.Max(1, terroristsTargetCount), botDifficulty, "Complejo Táctico");
            }
        }

        public void StartMatchFromMenu(PlayerTeam team, int playersPerTeam, BotDifficulty difficulty, string mapName)
        {
            IsTutorialMode = false;
            for (int i = 0; i < _bots.Count; i++)
            {
                _bots[i].SetTutorialDummy(false, Vector3.zero);
            }
            terroristsTargetCount = Mathf.Clamp(playersPerTeam, 1, 12);
            ctsTargetCount = Mathf.Clamp(playersPerTeam, 1, 12);
            botDifficulty = difficulty;
            IsMatchStarted = true;
            TerroristScore = 0;
            CTScore = 0;
            RoundNumber = 0;
            CurrentTargetWins = Mathf.Max(1, targetWinsStandard);
            IsOvertime = false;
            HasSwappedSides = false;
            IsMatchOver = false;
            MatchWinner = null;
            _isHalftimeRound = false;
            _lossStreakT = 0;
            _lossStreakCT = 0;
            _playerDiedLastRound = true;
            _killFeed.Clear();

            ApplyMapSelection(mapName);

            Time.timeScale = 1f;
            WeaponManager.IsGameMenuBlockingInput = false;

            if (_playerWm == null) _playerWm = FindAnyObjectByType<WeaponManager>();
            if (_playerWm != null)
            {
                _playerWm.ResetMatchStats();
                _playerWm.SetTeam(team, false);
                _playerWm.InitializeMatchEconomy(IsBombModeEnabled && team == PlayerTeam.Terrorist);
                var inp = _playerWm.GetComponent<StarterAssetsInputs>();
                if (inp != null) inp.SetCursorState(true);
            }

            for (int i = 0; i < _bots.Count; i++)
            {
                _bots[i].SetBotDisplayName(null);
                _bots[i].gameObject.name = $"Bot_{i + 1}";
                _bots[i].ResetMatchEconomy();
                _bots[i].ResetMatchStats();
            }
            ShuffleMatchBotNames();

            StartNewRound();
        }

        private void ShuffleMatchBotNames()
        {
            _matchBotNames.Clear();
            _matchBotNames.AddRange(FunnyBotNames);
            for (int i = _matchBotNames.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                string tmp = _matchBotNames[i];
                _matchBotNames[i] = _matchBotNames[j];
                _matchBotNames[j] = tmp;
            }
        }

        private string GetMatchBotName(int index)
        {
            if (_matchBotNames.Count == 0) ShuffleMatchBotNames();
            return _matchBotNames[index % _matchBotNames.Count];
        }

        public void GetMapPlayableBounds(out float minX, out float maxX, out float minZ, out float maxZ)
        {
            if (ActiveCustomMap != null)
            {
                ActiveCustomMap.ComputePlayableBounds(out minX, out maxX, out minZ, out maxZ);
                return;
            }
            if (IsTacticalMap && _tacticoMapRoot != null)
            {
                minX = -25.4f; maxX = 25.4f;
                minZ = -20.4f; maxZ = 20.4f;
            }
            else
            {
                minX = -8.8f; maxX = 8.8f;
                minZ = -8.8f; maxZ = 8.8f;
            }
        }

        private static bool IsOfficialCustomMap(CustomMapConfig cfg)
        {
            if (cfg == null) return false;
            string goName = cfg.gameObject.name;
            return string.Equals(goName, "Map_Dust2", System.StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(goName, "Map_Inferno", System.StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(goName, "Map_Mansion", System.StringComparison.OrdinalIgnoreCase);
        }

        public List<string> GetAvailableMapNames()
        {
            LocateSceneMaps();
            var list = new List<string>();
            string[] orderKeys = { "dust", "inferno", "mansion" };
            for (int k = 0; k < orderKeys.Length; k++)
            {
                for (int i = 0; i < _customMaps.Count; i++)
                {
                    var cfg = _customMaps[i];
                    if (!IsOfficialCustomMap(cfg)) continue;
                    string combined = (cfg.mapDisplayName + " " + cfg.gameObject.name).ToLowerInvariant();
                    if (!combined.Contains(orderKeys[k])) continue;
                    string n = string.IsNullOrWhiteSpace(cfg.mapDisplayName) ? cfg.gameObject.name : cfg.mapDisplayName;
                    if (!list.Contains(n)) list.Add(n);
                }
            }
            if (_tacticoMapRoot != null) list.Add("Complejo Táctico");
            if (list.Count == 0 && _arenaMapRoot != null) list.Add("Complejo Táctico");
            return list;
        }

        private void ApplyMapSelection(string mapName)
        {
            LocateSceneMaps();

            CustomMapConfig matchedCustom = null;
            if (!string.IsNullOrEmpty(mapName))
            {
                for (int i = 0; i < _customMaps.Count; i++)
                {
                    var cfg = _customMaps[i];
                    if (!IsOfficialCustomMap(cfg)) continue;
                    if (string.Equals(cfg.mapDisplayName, mapName, System.StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(cfg.gameObject.name, mapName, System.StringComparison.OrdinalIgnoreCase))
                    {
                        matchedCustom = cfg;
                        break;
                    }
                }
            }

            if (matchedCustom != null)
            {
                ActiveCustomMap = matchedCustom;
                IsTacticalMap = true;
                if (_arenaMapRoot != null) _arenaMapRoot.SetActive(false);
                if (_tacticoMapRoot != null) _tacticoMapRoot.SetActive(false);
                for (int i = 0; i < _customMaps.Count; i++)
                {
                    if (_customMaps[i] != null)
                    {
                        _customMaps[i].gameObject.SetActive(_customMaps[i] == matchedCustom);
                    }
                }
            }
            else
            {
                ActiveCustomMap = null;
                bool wantTactico = _tacticoMapRoot != null;

                IsTacticalMap = wantTactico;
                if (_arenaMapRoot != null) _arenaMapRoot.SetActive(!wantTactico);
                if (_tacticoMapRoot != null) _tacticoMapRoot.SetActive(wantTactico);
                for (int i = 0; i < _customMaps.Count; i++)
                {
                    if (_customMaps[i] != null) _customMaps[i].gameObject.SetActive(false);
                }
            }

            Physics.SyncTransforms();
            ApplyMapAtmosphere(mapName);
            EnsureSceneAnchorsAndNavMesh();
        }

        private void ApplyMapAtmosphere(string mapName)
        {
            if (_sunLight == null)
            {
                var lights = FindObjectsByType<Light>();
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i] != null && lights[i].type == LightType.Directional)
                    {
                        _sunLight = lights[i];
                        break;
                    }
                }
            }
            if (_runtimeSkybox == null && RenderSettings.skybox != null)
            {
                _runtimeSkybox = new Material(RenderSettings.skybox);
                RenderSettings.skybox = _runtimeSkybox;
            }

            string low = (mapName ?? string.Empty).ToLowerInvariant();
            bool isMansion = low.Contains("mansion");
            bool isInferno = low.Contains("inferno");
            bool isDust2 = low.Contains("dust");
            bool isTactico = low.Contains("táct") || low.Contains("tact") || low.Contains("mapa 2");

            Color sunCol;
            float sunInt;
            Vector3 sunRot;
            Color ambCol;
            bool fogOn;
            Color fogCol;
            float fogDens;
            Color skyTint;
            Color groundTint;
            float skyExp;

            if (isMansion)
            {
                // Noche con luna fría y neblina nocturna
                sunCol = new Color(0.56f, 0.70f, 0.96f);
                sunInt = 0.62f;
                sunRot = new Vector3(52f, -138f, 0f);
                ambCol = new Color(0.24f, 0.30f, 0.44f);
                fogOn = true;
                fogCol = new Color(0.08f, 0.11f, 0.19f);
                fogDens = 0.011f;
                skyTint = new Color(0.08f, 0.12f, 0.24f);
                groundTint = new Color(0.05f, 0.07f, 0.11f);
                skyExp = 0.45f;
            }
            else if (isInferno)
            {
                // Tarde dorada mediterránea
                sunCol = new Color(1.00f, 0.86f, 0.64f);
                sunInt = 1.26f;
                sunRot = new Vector3(36f, 44f, 0f);
                ambCol = new Color(0.52f, 0.56f, 0.64f);
                fogOn = true;
                fogCol = new Color(0.78f, 0.66f, 0.52f);
                fogDens = 0.0052f;
                skyTint = new Color(0.54f, 0.66f, 0.78f);
                groundTint = new Color(0.38f, 0.31f, 0.24f);
                skyExp = 1.12f;
            }
            else if (isDust2)
            {
                // Sol brillante de desierto
                sunCol = new Color(1.00f, 0.95f, 0.83f);
                sunInt = 1.38f;
                sunRot = new Vector3(48f, -32f, 0f);
                ambCol = new Color(0.58f, 0.70f, 0.84f);
                fogOn = true;
                fogCol = new Color(0.86f, 0.78f, 0.62f);
                fogDens = 0.0046f;
                skyTint = new Color(0.42f, 0.69f, 0.91f);
                groundTint = new Color(0.69f, 0.58f, 0.42f);
                skyExp = 1.24f;
            }
            else if (isTactico)
            {
                sunCol = new Color(0.96f, 0.97f, 1.00f);
                sunInt = 1.22f;
                sunRot = new Vector3(50f, -30f, 0f);
                ambCol = new Color(0.53f, 0.62f, 0.72f);
                fogOn = true;
                fogCol = new Color(0.62f, 0.69f, 0.77f);
                fogDens = 0.0035f;
                skyTint = new Color(0.46f, 0.68f, 0.90f);
                groundTint = new Color(0.37f, 0.39f, 0.42f);
                skyExp = 1.15f;
            }
            else
            {
                sunCol = new Color(1.00f, 0.93f, 0.82f);
                sunInt = 1.28f;
                sunRot = new Vector3(50f, -30f, 0f);
                ambCol = new Color(0.56f, 0.68f, 0.78f);
                fogOn = false;
                fogCol = new Color(0.75f, 0.78f, 0.82f);
                fogDens = 0.002f;
                skyTint = new Color(0.47f, 0.70f, 0.90f);
                groundTint = new Color(0.61f, 0.51f, 0.38f);
                skyExp = 1.18f;
            }

            if (_sunLight != null)
            {
                _sunLight.color = sunCol;
                _sunLight.intensity = sunInt;
                _sunLight.transform.rotation = Quaternion.Euler(sunRot);
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = ambCol;
            RenderSettings.fog = fogOn;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = fogCol;
            RenderSettings.fogDensity = fogDens;

            if (_runtimeSkybox != null)
            {
                if (_runtimeSkybox.HasProperty("_SkyTint")) _runtimeSkybox.SetColor("_SkyTint", skyTint);
                if (_runtimeSkybox.HasProperty("_GroundColor")) _runtimeSkybox.SetColor("_GroundColor", groundTint);
                if (_runtimeSkybox.HasProperty("_Exposure")) _runtimeSkybox.SetFloat("_Exposure", skyExp);
            }

            TacticalGraphicsSettings.ApplySceneLightingAndCameras();
        }

        private void LocateSceneMaps()
        {
            _customMaps.Clear();
            var roots = SceneManager.GetActiveScene().GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == "mapa1") _arenaMapRoot = roots[i];
                else if (roots[i].name == "Map_Tactico") _tacticoMapRoot = roots[i];
                var custom = roots[i].GetComponent<CustomMapConfig>();
                if (custom != null)
                {
                    if (string.Equals(custom.gameObject.name, "Map_Dust2", System.StringComparison.OrdinalIgnoreCase))
                    {
                        custom.mapDisplayName = "de_dust2";
                    }
                    else if (string.Equals(custom.gameObject.name, "Map_Inferno", System.StringComparison.OrdinalIgnoreCase))
                    {
                        custom.mapDisplayName = "de_inferno";
                    }
                    else if ((custom.gameObject.name + " " + custom.mapDisplayName).ToLowerInvariant().Contains("mansion"))
                    {
                        custom.enableBombMode = false;
                        custom.mapDisplayName = "cs_mansion";
                    }
                    _customMaps.Add(custom);
                }
            }
            FixAllMapDirectionalSigns();
        }

        private void FixAllMapDirectionalSigns()
        {
            if (_arenaMapRoot != null) FixDirectionalArrowSignsInRoot(_arenaMapRoot);
            if (_tacticoMapRoot != null) FixDirectionalArrowSignsInRoot(_tacticoMapRoot);
            for (int i = 0; i < _customMaps.Count; i++)
            {
                if (_customMaps[i] != null) FixDirectionalArrowSignsInRoot(_customMaps[i].gameObject);
            }
        }

        public static int FixDirectionalArrowSignsInRoot(GameObject mapRoot, List<string> logReport = null)
        {
            if (mapRoot == null) return 0;
            int fixedCount = 0;
            var texts = mapRoot.GetComponentsInChildren<TMPro.TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                var txt = texts[i];
                if (txt == null) continue;
                string raw = txt.text;
                if (string.IsNullOrWhiteSpace(raw)) continue;

                string trimmed = raw.Trim();
                bool isDirectionalSign =
                    trimmed.Contains("^") || trimmed.Contains("↑") || trimmed.Contains("▲") ||
                    trimmed.Contains("↓") || trimmed.Contains("▼") || trimmed.Contains("→") ||
                    trimmed.Contains("←") || trimmed.EndsWith("->") || trimmed.EndsWith("<-");

                if (!isDirectionalSign)
                {
                    // También registrar si ya fue corregido en escena previamente
                    if (txt.transform.Find("Kereke_SignArrow") != null)
                    {
                        logReport?.Add($"{mapRoot.name}/{txt.gameObject.name}: \"{trimmed}\" (arrow already built)");
                    }
                    continue;
                }

                float dirAngle = 0f; // 0 = Arriba (+Y)
                if (trimmed.Contains("↓") || trimmed.Contains("▼")) dirAngle = 180f;
                else if (trimmed.Contains("→") || trimmed.EndsWith("->")) dirAngle = -90f;
                else if (trimmed.Contains("←") || trimmed.EndsWith("<-")) dirAngle = 90f;

                string clean = trimmed
                    .Replace("->", "")
                    .Replace("<-", "")
                    .Replace("^", "")
                    .Replace("↑", "")
                    .Replace("▲", "")
                    .Replace("↓", "")
                    .Replace("▼", "")
                    .Replace("→", "")
                    .Replace("←", "")
                    .Trim();

                if (string.IsNullOrEmpty(clean)) clean = " ";
                txt.text = clean;

                Transform oldArrow = txt.transform.Find("Kereke_SignArrow");
                if (oldArrow != null) DestroySafe(oldArrow.gameObject);

                Vector2 pref = txt.GetPreferredValues(clean);
                float h = Mathf.Clamp(txt.fontSize * 0.082f, 0.14f, 1.15f);
                float rectW = txt.rectTransform != null ? txt.rectTransform.rect.width : pref.x;
                float textRightX;
                bool isCentered = false;
                if (txt.alignment == TMPro.TextAlignmentOptions.Left ||
                    txt.alignment == TMPro.TextAlignmentOptions.TopLeft ||
                    txt.alignment == TMPro.TextAlignmentOptions.BottomLeft)
                {
                    textRightX = -rectW * 0.5f + pref.x;
                }
                else if (txt.alignment == TMPro.TextAlignmentOptions.Right ||
                         txt.alignment == TMPro.TextAlignmentOptions.TopRight ||
                         txt.alignment == TMPro.TextAlignmentOptions.BottomRight)
                {
                    textRightX = rectW * 0.5f - h * 0.25f;
                }
                else
                {
                    textRightX = pref.x * 0.5f;
                    isCentered = true;
                }

                if (isCentered)
                {
                    Vector3 rightInParent = txt.transform.parent != null
                        ? txt.transform.parent.InverseTransformDirection(txt.transform.right)
                        : txt.transform.right;
                    txt.transform.localPosition += rightInParent * (-h * 0.24f * txt.transform.lossyScale.x);
                }

                var arrowGo = new GameObject("Kereke_SignArrow");
                arrowGo.transform.SetParent(txt.transform, false);
                arrowGo.transform.localPosition = new Vector3(textRightX + h * 0.72f, 0f, -0.006f);
                arrowGo.transform.localRotation = Quaternion.Euler(0f, 0f, dirAngle);

                Shader unlit = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");
                Material arrowMat = new Material(unlit) { color = txt.color };

                float w = h * 0.135f;
                float shaftLen = h * 0.80f;
                float wingLen = h * 0.44f;
                float apexY = h * 0.40f;

                var shaft = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shaft.name = "ArrowShaft";
                var sCol = shaft.GetComponent<Collider>();
                if (sCol != null) DestroySafe(sCol);
                shaft.transform.SetParent(arrowGo.transform, false);
                shaft.transform.localPosition = new Vector3(0f, apexY - shaftLen * 0.5f, 0f);
                shaft.transform.localScale = new Vector3(w, shaftLen, 0.01f);
                shaft.GetComponent<Renderer>().sharedMaterial = arrowMat;

                for (int side = -1; side <= 1; side += 2)
                {
                    var wingPivot = new GameObject(side < 0 ? "ArrowWingL_Pivot" : "ArrowWingR_Pivot");
                    wingPivot.transform.SetParent(arrowGo.transform, false);
                    wingPivot.transform.localPosition = new Vector3(0f, apexY, 0f);
                    wingPivot.transform.localRotation = Quaternion.Euler(0f, 0f, side * -42f);

                    var wing = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wing.name = side < 0 ? "ArrowWingL" : "ArrowWingR";
                    var wCol = wing.GetComponent<Collider>();
                    if (wCol != null) DestroySafe(wCol);
                    wing.transform.SetParent(wingPivot.transform, false);
                    wing.transform.localPosition = new Vector3(0f, -wingLen * 0.5f, 0f);
                    wing.transform.localScale = new Vector3(w, wingLen, 0.01f);
                    wing.GetComponent<Renderer>().sharedMaterial = arrowMat;
                }

                fixedCount++;
                logReport?.Add($"{mapRoot.name}/{txt.gameObject.name}: \"{trimmed}\" -> \"{clean}\" + 3D arrow (h={h:F2})");
            }
            return fixedCount;
        }

        private static void DestroySafe(Object obj)
        {
            if (obj == null) return;
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                DestroyImmediate(obj);
                return;
            }
#endif
            Destroy(obj);
        }

        public void NotifyTutorialShot() { if (IsTutorialMode) TutorialShot = true; }
        public void NotifyTutorialWeaponSwitch() { if (IsTutorialMode) TutorialSwitchedWeapon = true; }
        public void NotifyTutorialSmoke()
        {
            if (!IsTutorialMode) return;
            TutorialThrewSmoke = true;
            _tutorialGrenadeRefillAt = Time.time + 1.5f;
        }
        public void NotifyTutorialOpenedShop() { if (IsTutorialMode) TutorialOpenedShop = true; }
        public void NotifyTutorialBotKilled() { if (IsTutorialMode) TutorialKilledBot = true; }

        public void StartTutorialMode()
        {
            KerekeNetworkManager.Instance?.ShutdownNetworkSession(false);
            IsTutorialMode = true;
            TutorialMoved = false;
            TutorialShot = false;
            TutorialSwitchedWeapon = false;
            TutorialThrewSmoke = false;
            TutorialOpenedShop = false;
            TutorialKilledBot = false;
            _tutorialGrenadeRefillAt = 0f;

            terroristsTargetCount = 2;
            ctsTargetCount = 1;
            botDifficulty = BotDifficulty.Facil;
            IsMatchStarted = true;
            TerroristScore = 0;
            CTScore = 0;
            RoundNumber = 1;
            CurrentTargetWins = 1;
            IsOvertime = false;
            HasSwappedSides = false;
            IsMatchOver = false;
            MatchWinner = null;
            _isHalftimeRound = false;
            _killFeed.Clear();

            ApplyMapSelection("Complejo Táctico");

            Time.timeScale = 1f;
            WeaponManager.IsGameMenuBlockingInput = false;

            if (_playerWm == null) _playerWm = FindAnyObjectByType<WeaponManager>();
            CleanupSceneRoundObjects();
            _combatants.Clear();
            _tutorialBotHomes.Clear();

            Vector3 pPos = Vector3.zero;
            Quaternion pRot = Quaternion.identity;
            if (_playerWm != null)
            {
                _playerWm.SetTeam(PlayerTeam.CounterTerrorist, false);
                pPos = GetSlotSpawnPosition(ctSpawn, 0, out pRot);
                _playerWm.RespawnForNewRound(pPos, pRot, false, true);
                _playerWm.InitializeTutorialLoadout();
                _tutorialStartPos = _playerWm.transform.position;
                _combatants.Add(_playerWm);
                var inp = _playerWm.GetComponent<StarterAssetsInputs>();
                if (inp != null) inp.SetCursorState(true);
            }

            Vector3 frontCandidate = pPos + (pRot * Vector3.forward) * 14f;
            if (UnityEngine.AI.NavMesh.SamplePosition(frontCandidate, out UnityEngine.AI.NavMeshHit navHit1, 6f, UnityEngine.AI.NavMesh.AllAreas))
            {
                frontCandidate = navHit1.position;
            }
            else if (bombSiteA != null)
            {
                frontCandidate = bombSiteA.position;
            }
            Vector3 secondCandidate = bombSiteA != null ? bombSiteA.position : GetSlotSpawnPosition(terroristSpawn, 0, out _);
            if (Vector3.Distance(frontCandidate, secondCandidate) < 4f)
            {
                secondCandidate = GetSlotSpawnPosition(terroristSpawn, 0, out _);
            }
            if (UnityEngine.AI.NavMesh.SamplePosition(secondCandidate, out UnityEngine.AI.NavMeshHit navHit2, 6f, UnityEngine.AI.NavMesh.AllAreas))
            {
                secondCandidate = navHit2.position;
            }

            _tutorialBotHomes.Add(frontCandidate);
            _tutorialBotHomes.Add(secondCandidate);

            ShuffleMatchBotNames();
            for (int i = 0; i < 2; i++)
            {
                var bot = GetOrCreateBot(i, PlayerTeam.Terrorist);
                Vector3 bPos = _tutorialBotHomes[i];
                Vector3 toPlayer = pPos - bPos;
                toPlayer.y = 0f;
                Quaternion bRot = toPlayer.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(toPlayer.normalized) : Quaternion.identity;
                bot.SetTutorialDummy(true, bPos);
                bot.PrepareAndSpawnForRound(bPos, bRot, false, BotDifficulty.Facil, true);
                _combatants.Add(bot);
            }
            for (int k = 2; k < _bots.Count; k++)
            {
                _bots[k].SetTutorialDummy(false, Vector3.zero);
                _bots[k].gameObject.SetActive(false);
            }

            Phase = RoundPhase.Playing;
            BuyFreezeRemaining = 0f;
            BuyWindowRemaining = 9999f;
            RoundTimeRemaining = 9999f;
            PlayingStartTime = Time.time;
            RoundBannerTitle = "MODO TUTORIAL";
            RoundBannerSubtitle = "Muévete, dispara, prueba el humo [4] y la tienda libre [B]";
            _startBannerUntil = Time.time + 4.0f;
            RefreshAliveCounts();
        }

        private void UpdateTutorialMode()
        {
            if (_startBannerUntil > 0f && Time.time >= _startBannerUntil)
            {
                _startBannerUntil = 0f;
                RoundBannerTitle = string.Empty;
                RoundBannerSubtitle = string.Empty;
            }
            BuyWindowRemaining = 9999f;
            RoundTimeRemaining = 9999f;

            if (_playerWm != null)
            {
                if (!TutorialMoved && Vector3.Distance(_playerWm.transform.position, _tutorialStartPos) >= 2.2f)
                {
                    TutorialMoved = true;
                }
                bool refillNades = _tutorialGrenadeRefillAt > 0f && Time.time >= _tutorialGrenadeRefillAt;
                if (refillNades) _tutorialGrenadeRefillAt = 0f;
                _playerWm.RefillTutorialResources(refillNades);
            }

            for (int i = 0; i < 2 && i < _bots.Count; i++)
            {
                var bot = _bots[i];
                if (bot != null && bot.IsTutorialDummy && !bot.IsAlive && bot.TutorialRespawnAt > 0f && Time.time >= bot.TutorialRespawnAt)
                {
                    Vector3 bPos = i < _tutorialBotHomes.Count ? _tutorialBotHomes[i] : bot.transform.position;
                    Vector3 toPlayer = _playerWm != null ? (_playerWm.transform.position - bPos) : Vector3.forward;
                    toPlayer.y = 0f;
                    Quaternion bRot = toPlayer.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(toPlayer.normalized) : Quaternion.identity;
                    bot.TutorialRespawnAt = 0f;
                    bot.PrepareAndSpawnForRound(bPos, bRot, false, BotDifficulty.Facil, true);
                }
            }
            RefreshAliveCounts();
        }

        public void ReturnToMainMenu()
        {
            IsTutorialMode = false;
            KerekeNetworkManager.Instance?.ShutdownNetworkSession(false);
            if (_roundEndRoutine != null)
            {
                StopCoroutine(_roundEndRoutine);
                _roundEndRoutine = null;
            }
            IsMatchStarted = false;
            CleanupSceneRoundObjects();
            for (int i = 0; i < _bots.Count; i++)
            {
                _bots[i].SetTutorialDummy(false, Vector3.zero);
                _bots[i].gameObject.SetActive(false);
            }
            Time.timeScale = 0f;
            WeaponManager.IsGameMenuBlockingInput = true;
            var inp = _playerWm != null ? _playerWm.GetComponent<StarterAssetsInputs>() : null;
            if (inp != null) inp.SetCursorState(false);
        }

        private void EnsureSceneAnchorsAndNavMesh()
        {
            LocateSceneMaps();
            GameObject activeMap = ActiveCustomMap != null
                ? ActiveCustomMap.gameObject
                : (IsTacticalMap && _tacticoMapRoot != null ? _tacticoMapRoot : _arenaMapRoot);
            if (activeMap == null) activeMap = _tacticoMapRoot ?? _arenaMapRoot;

            if (ActiveCustomMap != null)
            {
                ActiveCustomMap.ResolveDefaultChildAnchors();
                terroristSpawn = ActiveCustomMap.spawnT;
                ctSpawn = ActiveCustomMap.spawnCT;
                if (IsBombModeEnabled)
                {
                    bombSiteA = ActiveCustomMap.bombSiteA;
                    bombSiteB = ActiveCustomMap.bombSiteB;
                }
                else
                {
                    bombSiteA = null;
                    bombSiteB = null;
                    if (ActiveCustomMap.bombSiteA != null) ActiveCustomMap.bombSiteA.gameObject.SetActive(false);
                    if (ActiveCustomMap.bombSiteB != null) ActiveCustomMap.bombSiteB.gameObject.SetActive(false);
                }
            }
            else if (_tacticoMapRoot != null && (activeMap == _tacticoMapRoot))
            {
                terroristSpawn = _tacticoMapRoot.transform.Find("Tactic_Spawn_T");
                ctSpawn = _tacticoMapRoot.transform.Find("Tactic_Spawn_CT");
                bombSiteA = _tacticoMapRoot.transform.Find("Tactic_Site_A");
                bombSiteB = _tacticoMapRoot.transform.Find("Tactic_Site_B");
            }
            else if (_arenaMapRoot != null)
            {
                terroristSpawn = _arenaMapRoot.transform.Find("Spawn_T") ?? GameObject.Find("Spawn_T")?.transform;
                ctSpawn = _arenaMapRoot.transform.Find("Spawn_CT") ?? GameObject.Find("Spawn_CT")?.transform;
                bombSiteA = _arenaMapRoot.transform.Find("BombSite_A") ?? GameObject.Find("BombSite_A")?.transform;
                bombSiteB = null;
            }

            if (terroristSpawn == null)
            {
                var go = new GameObject("Spawn_T");
                go.transform.position = new Vector3(-6.5f, 0.25f, -6.5f);
                go.transform.rotation = Quaternion.LookRotation(new Vector3(1f, 0f, 1f));
                terroristSpawn = go.transform;
            }
            if (ctSpawn == null)
            {
                var go = new GameObject("Spawn_CT");
                go.transform.position = new Vector3(6.5f, 0.25f, 6.5f);
                go.transform.rotation = Quaternion.LookRotation(new Vector3(-1f, 0f, -1f));
                ctSpawn = go.transform;
            }
            if (bombSiteA == null && IsBombModeEnabled)
            {
                var go = new GameObject("BombSite_A");
                go.transform.position = new Vector3(-1.8f, 0.25f, 2.5f);
                bombSiteA = go.transform;
            }

            if (activeMap != null)
            {
                var surface = activeMap.GetComponent<NavMeshSurface>();
                if (surface == null)
                {
                    surface = activeMap.AddComponent<NavMeshSurface>();
                    surface.collectObjects = CollectObjects.Children;
                    surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
                }
                if (surface.navMeshData == null)
                {
                    surface.BuildNavMesh();
                }
            }
        }

        private void BuildTemplates()
        {
            if (_playerWm == null) return;

            if (botShootClip == null)
            {
                botShootClip = TacticalWeaponAudio.GetShootClip("M4", 1) ?? _playerWm.shootSound;
                if (botShootClip == null)
                {
                    var m4 = _playerWm.weapons.Find(w => w.slotNumber == 1);
                    if (m4 != null) botShootClip = m4.customShootSound;
                }
            }

            var solTr = _playerWm.transform.Find("SOLDADO OBJ TEXTURAS");
            if (solTr != null)
            {
                var solAnim = solTr.GetComponent<Animator>();
                if (botAnimatorController == null && solAnim != null)
                {
                    botAnimatorController = solAnim.runtimeAnimatorController;
                }
                _terroristTemplate = CloneCharacterTemplate(solTr.gameObject, "BotTemplate_Terrorist");
            }

            var swatTr = _playerWm.transform.Find("SWAT_Character");
            if (swatTr != null)
            {
                var swatAnim = swatTr.GetComponent<Animator>();
                if (botAnimatorController == null && swatAnim != null)
                {
                    botAnimatorController = swatAnim.runtimeAnimatorController;
                }
                _ctTemplate = CloneCharacterTemplate(swatTr.gameObject, "BotTemplate_SWAT");
            }

            // Asegurar que armas de tienda (incluida AKM) estén inicializadas antes de generar plantillas de bots
            _playerWm.EnsureGrenadeSlots();

            // Construir plantilla ligera del rifle M4 para que los bots lo sostengan en 3ra persona (sin brazos del viewmodel)
            var m4Weapon = _playerWm.weapons.Find(w => w.slotNumber == 1);
            if (m4Weapon != null && m4Weapon.weaponObject != null)
            {
                _gunVisualTemplate = BuildBotRifleVisual(m4Weapon.weaponObject);
            }

            // Construir plantilla ligera del AK-47 para los bots Terroristas y pickups
            var akmWeapon = _playerWm.weapons.Find(w => w.slotNumber == 1 && (w.weaponName == "AK-47" || w.weaponName == "AKM"));
            if (akmWeapon != null && akmWeapon.weaponObject != null)
            {
                _akmVisualTemplate = BuildBotAKMVisual(akmWeapon.weaponObject);
            }

            // Construir plantillas de bots y suelo para escopeta (Remington 870) y francotirador (L96A1)
            var shotgunWeapon = _playerWm.weapons.Find(w => w.slotNumber == 1 && w.weaponName.IndexOf("Remington", System.StringComparison.OrdinalIgnoreCase) >= 0);
            if (shotgunWeapon != null && shotgunWeapon.weaponObject != null)
            {
                _shotgunVisualTemplate = BuildPickupGunVisual(shotgunWeapon.weaponObject, "BotTemplate_Remington870", 0.84f, true);
            }

            var sniperWeapon = _playerWm.weapons.Find(w => w.slotNumber == 1 && w.weaponName.IndexOf("L96", System.StringComparison.OrdinalIgnoreCase) >= 0);
            if (sniperWeapon != null && sniperWeapon.weaponObject != null)
            {
                _sniperVisualTemplate = BuildPickupGunVisual(sniperWeapon.weaponObject, "BotTemplate_L96A1", 0.98f, true);
            }

            // Construir plantilla ligera de la pistola Mark23 mediante BakeMesh
            var pistolWeapon = _playerWm.weapons.Find(w => w.slotNumber == 2);
            if (pistolWeapon != null && pistolWeapon.weaponObject != null)
            {
                _pistolVisualTemplate = BuildBotPistolVisual(pistolWeapon.weaponObject);
            }

            // Plantilla 3ra persona para Cuchillo (slot 3), C4 (slot 4) y Granadas (slots 5-7)
            var knifeWeapon = _playerWm.weapons.Find(w => w.slotNumber == 3);
            if (knifeWeapon != null && knifeWeapon.weaponObject != null)
            {
                _knifeVisualTemplate = BuildPickupGunVisual(knifeWeapon.weaponObject, "BotTemplate_Knife", 0.30f, true);
            }
            if (_playerWm.c4WorldPrefab != null)
            {
                _c4VisualTemplate = BuildThirdPersonC4Visual(_playerWm.c4WorldPrefab);
            }
            _heVisualTemplate = BuildThirdPersonGrenadeVisual(GrenadeType.HE, "BotTemplate_HE");
            _flashVisualTemplate = BuildThirdPersonGrenadeVisual(GrenadeType.Flash, "BotTemplate_Flash");
            _smokeVisualTemplate = BuildThirdPersonGrenadeVisual(GrenadeType.Smoke, "BotTemplate_Smoke");
        }

        private GameObject BuildThirdPersonC4Visual(GameObject c4Prefab)
        {
            var root = new GameObject("BotTemplate_C4");
            root.transform.SetParent(transform, false);
            root.SetActive(false);

            var c4Inst = Instantiate(c4Prefab, root.transform, false);
            c4Inst.SetActive(true);
            foreach (var c in c4Inst.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
            foreach (var rb in c4Inst.GetComponentsInChildren<Rigidbody>(true)) DestroySafe(rb);
            foreach (var mb in c4Inst.GetComponentsInChildren<MonoBehaviour>(true)) DestroySafe(mb);

            Bounds b = default;
            bool hasB = false;
            foreach (var r in c4Inst.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = true;
                if (!hasB) { b = r.bounds; hasB = true; }
                else b.Encapsulate(r.bounds);
            }
            if (hasB)
            {
                Vector3 localCenter = root.transform.InverseTransformPoint(b.center);
                float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                float scale = maxDim > 1e-4f ? (0.30f / maxDim) : 1f;
                c4Inst.transform.localScale *= scale;
                c4Inst.transform.localPosition = -(localCenter * scale);
            }
            return root;
        }

        private GameObject BuildThirdPersonGrenadeVisual(GrenadeType type, string tplName)
        {
            var root = new GameObject(tplName);
            root.transform.SetParent(transform, false);
            root.SetActive(false);

            if (!ThrownGrenade.TryBuildGrenadeSkinVisual(type, root.transform, 0.20f, Vector3.zero))
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                Color col = type == GrenadeType.HE
                    ? new Color(0.24f, 0.34f, 0.18f)
                    : (type == GrenadeType.Flash ? new Color(0.75f, 0.78f, 0.82f) : new Color(0.25f, 0.32f, 0.38f));
                var prim = GameObject.CreatePrimitive(type == GrenadeType.HE ? PrimitiveType.Sphere : PrimitiveType.Cylinder);
                var pCol = prim.GetComponent<Collider>();
                if (pCol != null) DestroySafe(pCol);
                prim.transform.SetParent(root.transform, false);
                prim.transform.localScale = type == GrenadeType.HE ? new Vector3(0.095f, 0.115f, 0.095f) : new Vector3(0.075f, 0.085f, 0.075f);
                prim.GetComponent<Renderer>().sharedMaterial = new Material(lit) { color = col };
            }
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
            return root;
        }

        private GameObject CloneCharacterTemplate(GameObject src, string tplName)
        {
            var clone = Instantiate(src, transform);
            clone.name = tplName;
            clone.SetActive(false);

            // Asegurar todas las mallas visibles en 3ra persona (cabeza, torso, etc.)
            foreach (var smr in clone.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                smr.enabled = true;
            }
            return clone;
        }

        private GameObject BuildBotRifleVisual(GameObject m4Fps)
        {
            var m4Root = new GameObject("BotTemplate_M4");
            m4Root.transform.SetParent(transform, false);
            m4Root.SetActive(false);

            // Copiar unicamente las sub-mallas del arma excluyendo Hand_Mesh / brazos del viewmodel
            Transform srcMain = null;
            foreach (var t in m4Fps.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Main_j") { srcMain = t; break; }
            }
            if (srcMain == null) srcMain = m4Fps.transform;

            var gunHolder = new GameObject("GunParts");
            gunHolder.transform.SetParent(m4Root.transform, false);
            gunHolder.transform.localScale = Vector3.one * 0.78f;

            foreach (var mf in srcMain.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                string pn = mf.name;
                if (pn.Contains("Mag1") || pn.Contains("Mag2") || pn.Contains("Bullet")) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null) continue;
                var part = new GameObject(mf.name);
                part.transform.SetParent(gunHolder.transform, false);
                part.transform.localPosition = srcMain.InverseTransformPoint(mf.transform.position);
                part.transform.localRotation = Quaternion.Inverse(srcMain.rotation) * mf.transform.rotation;
                part.transform.localScale = Vector3.one;
                var pmf = part.AddComponent<MeshFilter>();
                pmf.sharedMesh = mf.sharedMesh;
                var pmr = part.AddComponent<MeshRenderer>();
                pmr.sharedMaterials = mr.sharedMaterials;
            }

            foreach (var smr in srcMain.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string n = smr.name.ToLower();
                if (n.Contains("hand") || n.Contains("eyelash")) continue;
                if (smr.sharedMesh == null) continue;
                var part = new GameObject(smr.name);
                part.transform.SetParent(gunHolder.transform, false);
                var pmf = part.AddComponent<MeshFilter>();
                pmf.sharedMesh = smr.sharedMesh;
                var pmr = part.AddComponent<MeshRenderer>();
                pmr.sharedMaterials = smr.sharedMaterials;
            }

            var muzzle = new GameObject("BotMuzzle");
            muzzle.transform.SetParent(gunHolder.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.05f, 0.56f);

            return m4Root;
        }

        private GameObject BuildBotPistolVisual(GameObject pistolFps)
        {
            var root = new GameObject("BotTemplate_Pistol");
            root.transform.SetParent(transform, false);
            root.SetActive(false);

            var holder = new GameObject("PistolParts");
            holder.transform.SetParent(root.transform, false);

            bool wasActive = pistolFps.activeSelf;
            pistolFps.SetActive(true);
            var anim = pistolFps.GetComponentInChildren<Animator>(true);
            if (anim != null)
            {
                anim.Play("Idle", 0, 0f);
                anim.Update(0f);
            }

            Transform refTr = pistolFps.transform.parent != null ? pistolFps.transform.parent : pistolFps.transform;
            Quaternion invBasis = Quaternion.Inverse(refTr.rotation);

            foreach (var smr in pistolFps.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null) continue;
                string n = smr.name.ToLowerInvariant();
                bool looksLikeGun = n.Contains("mark23") || n.Contains("slide") || n.Contains("barrel") || n.Contains("trigger") || n.Contains("mag") || n.Contains("suppressor") || n.Contains("pistol");
                bool isHands = !looksLikeGun && (n.Contains("hand") || n.Contains("arm") || n.Contains("glove") || n.Contains("sleeve") || n.Contains("eyelash") || (smr.bones != null && smr.bones.Length >= 20));
                if (!isHands && smr.sharedMaterials != null)
                {
                    for (int m = 0; m < smr.sharedMaterials.Length; m++)
                    {
                        var mat = smr.sharedMaterials[m];
                        if (mat == null) continue;
                        string mn = mat.name.ToLowerInvariant();
                        if (mn.Contains("hand") || mn.Contains("glove") || mn.Contains("arm") || mn.Contains("sleeve"))
                        {
                            isHands = true;
                            break;
                        }
                    }
                }
                if (isHands) continue;

                var baked = new Mesh();
                baked.name = smr.name + "_Baked";
                smr.BakeMesh(baked);
                var part = new GameObject(smr.name);
                part.transform.SetParent(holder.transform, false);
                part.transform.localPosition = invBasis * (smr.transform.position - pistolFps.transform.position);
                part.transform.localRotation = invBasis * smr.transform.rotation;
                part.transform.localScale = smr.transform.lossyScale;
                var pmf = part.AddComponent<MeshFilter>();
                pmf.sharedMesh = baked;
                var pmr = part.AddComponent<MeshRenderer>();
                pmr.sharedMaterials = smr.sharedMaterials;
            }

            foreach (var mf in pistolFps.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                string n = mf.name.ToLowerInvariant();
                if (n.Contains("hand") || n.Contains("arm") || n.Contains("glove") || n.Contains("sleeve") || n.Contains("eyelash")) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null) continue;
                var part = new GameObject(mf.name);
                part.transform.SetParent(holder.transform, false);
                part.transform.localPosition = invBasis * (mf.transform.position - pistolFps.transform.position);
                part.transform.localRotation = invBasis * mf.transform.rotation;
                part.transform.localScale = mf.transform.lossyScale;
                var pmf = part.AddComponent<MeshFilter>();
                pmf.sharedMesh = mf.sharedMesh;
                var pmr = part.AddComponent<MeshRenderer>();
                pmr.sharedMaterials = mr.sharedMaterials;
            }

            pistolFps.SetActive(wasActive);

            root.SetActive(true);
            Bounds combined = default;
            bool hasBounds = false;
            foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!hasBounds) { combined = r.bounds; hasBounds = true; }
                else combined.Encapsulate(r.bounds);
            }

            float muzzleZ = 0.16f;
            if (hasBounds)
            {
                float maxHoriz = Mathf.Max(combined.size.x, combined.size.z);
                float maxDim = Mathf.Max(maxHoriz, combined.size.y);
                float scale = maxDim > 1e-4f ? Mathf.Clamp(0.22f / maxDim, 0.40f, 2.0f) : 1f;
                holder.transform.localScale = Vector3.one * scale;

                // Posicionar la empuñadura superior (bajo el guardamonte) en (0,0,0) entre ambas palmas
                Vector3 rootOrigin = root.transform.position;
                Vector3 localCenter = combined.center - rootOrigin;
                Vector3 localMin = combined.min - rootOrigin;
                Vector3 localMax = combined.max - rootOrigin;
                Vector3 gripLocal = new Vector3(
                    localCenter.x,
                    localMin.y + combined.size.y * 0.50f,
                    localMin.z + combined.size.z * 0.26f);
                holder.transform.localPosition = -(gripLocal * scale);
                muzzleZ = (localMax.z * scale) + holder.transform.localPosition.z;
            }
            else
            {
                holder.transform.localPosition = new Vector3(-0.09f, -1.23f, -0.02f);
            }
            root.SetActive(false);

            var muzzle = new GameObject("BotMuzzle");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.045f, Mathf.Max(0.12f, muzzleZ));

            return root;
        }

        private GameObject BuildBotAKMVisual(GameObject akmFps)
        {
            var root = new GameObject("BotTemplate_AKM");
            root.transform.SetParent(transform, false);
            root.SetActive(false);

            var holder = new GameObject("GunParts");
            holder.transform.SetParent(root.transform, false);

            bool wasActive = akmFps.activeSelf;
            akmFps.SetActive(true);
            var akmAnim = akmFps.GetComponentInChildren<Animator>(true);
            if (akmAnim != null) akmAnim.Update(0f);

            Transform akmBase = null;
            Transform akmTrig = null;
            foreach (var t in akmFps.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "akm_base") akmBase = t;
                else if (t.name == "akm_trigger") akmTrig = t;
            }

            // Alinear el AKM exactamente con el eje +Z adelante / +Y arriba (akm_base.up es el alza superior)
            Quaternion gunBasis = akmBase != null
                ? Quaternion.LookRotation(akmBase.forward.normalized, akmBase.up.normalized)
                : akmFps.transform.rotation;
            Quaternion invBasis = Quaternion.Inverse(gunBasis);

            foreach (var smr in akmFps.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string n = smr.name.ToLowerInvariant();
                if (n.Contains("arm") || n.Contains("hand") || n.Contains("sleeve")) continue;
                var baked = new Mesh();
                baked.name = smr.name + "_Baked";
                smr.BakeMesh(baked);
                var part = new GameObject(smr.name);
                part.transform.SetParent(holder.transform, false);
                part.transform.localPosition = invBasis * (smr.transform.position - akmFps.transform.position);
                part.transform.localRotation = invBasis * smr.transform.rotation;
                part.transform.localScale = smr.transform.lossyScale;
                var pmf = part.AddComponent<MeshFilter>();
                pmf.sharedMesh = baked;
                var pmr = part.AddComponent<MeshRenderer>();
                pmr.sharedMaterials = smr.sharedMaterials;
            }
            foreach (var mf in akmFps.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                string n = mf.name.ToLowerInvariant();
                if (n.Contains("arm") || n.Contains("hand") || n.Contains("sleeve")) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null) continue;
                var part = new GameObject(mf.name);
                part.transform.SetParent(holder.transform, false);
                part.transform.localPosition = invBasis * (mf.transform.position - akmFps.transform.position);
                part.transform.localRotation = invBasis * mf.transform.rotation;
                part.transform.localScale = mf.transform.lossyScale;
                var pmf = part.AddComponent<MeshFilter>();
                pmf.sharedMesh = mf.sharedMesh;
                var pmr = part.AddComponent<MeshRenderer>();
                pmr.sharedMaterials = mr.sharedMaterials;
            }

            Vector3 trigLocal = akmTrig != null
                ? invBasis * (akmTrig.position - akmFps.transform.position)
                : Vector3.zero;
            akmFps.SetActive(wasActive);

            root.SetActive(true);
            Bounds combined = default;
            bool hasBounds = false;
            foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!hasBounds) { combined = r.bounds; hasBounds = true; }
                else combined.Encapsulate(r.bounds);
            }
            float muzzleZ = 0.56f;
            if (hasBounds)
            {
                float maxDim = Mathf.Max(combined.size.x, Mathf.Max(combined.size.y, combined.size.z));
                float scale = maxDim > 1e-4f ? (0.72f / maxDim) : 1f;
                holder.transform.localScale = Vector3.one * scale;
                Vector3 scaledTrig = trigLocal * scale;

                // Posicionar el gatillo/empuñadura en el mismo punto que M4 respecto a rGrip (PoseWeaponAndArms aplica +0.075f en Z)
                Vector3 desiredGrip = new Vector3(0f, -0.015f, -0.075f);
                holder.transform.localPosition = desiredGrip - scaledTrig;
                muzzleZ = (combined.max.z * scale) + holder.transform.localPosition.z;
            }
            root.SetActive(false);

            var muzzle = new GameObject("BotMuzzle");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.045f, Mathf.Max(0.45f, muzzleZ));

            return root;
        }

        private GameObject BuildPickupGunVisual(GameObject fpsObj, string templateName, float targetLength, bool alignGripForBot = false)
        {
            var root = new GameObject(templateName);
            root.transform.SetParent(transform, false);
            root.SetActive(false);

            var holder = new GameObject("GunParts");
            holder.transform.SetParent(root.transform, false);

            bool wasActive = fpsObj.activeSelf;
            fpsObj.SetActive(true);
            var anim = fpsObj.GetComponentInChildren<Animator>(true);
            if (anim != null) anim.Update(0f);

            // WeaponManager.RegisterShopPrimary ya alineo el modelo al forward/up del vmParent (camara)
            Transform refTr = fpsObj.transform.parent != null ? fpsObj.transform.parent : fpsObj.transform;
            Quaternion invBasis = Quaternion.Inverse(refTr.rotation);

            Transform triggerAnchor = null;
            foreach (var tr in fpsObj.GetComponentsInChildren<Transform>(true))
            {
                if (tr != null && tr.name.IndexOf("trigger", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    triggerAnchor = tr;
                    break;
                }
            }

            foreach (var smr in fpsObj.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null) continue;
                string n = smr.name.ToLowerInvariant();
                bool looksLikeGunPart = n.Contains("akm") || n.Contains("remington") || n.Contains("shotgun") ||
                    n.Contains("l96") || n.Contains("scope") || n.Contains("mag") || n.Contains("bullet") ||
                    n.Contains("gun") || n.Contains("rifle") || n.Contains("body") || n.Contains("furniture") ||
                    n.Contains("pump") || n.Contains("stock") || n.Contains("bolt") || n.Contains("trigger") || n.Contains("receiver");
                bool isArms = !looksLikeGunPart &&
                    (n.Contains("arm") || n.Contains("hand") || n.Contains("sleeve") || n.Contains("glove") || n.Contains("eyelash") || (smr.bones != null && smr.bones.Length >= 20));
                if (isArms) continue;

                var baked = new Mesh();
                baked.name = smr.name + "_PickupBaked";
                smr.BakeMesh(baked);
                var part = new GameObject(smr.name);
                part.transform.SetParent(holder.transform, false);
                part.transform.localPosition = invBasis * (smr.transform.position - fpsObj.transform.position);
                part.transform.localRotation = invBasis * smr.transform.rotation;
                part.transform.localScale = smr.transform.lossyScale;
                var pmf = part.AddComponent<MeshFilter>();
                pmf.sharedMesh = baked;
                var pmr = part.AddComponent<MeshRenderer>();
                pmr.sharedMaterials = smr.sharedMaterials;
            }

            foreach (var mf in fpsObj.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                string n = mf.name.ToLowerInvariant();
                if (n.Contains("arm") || n.Contains("hand") || n.Contains("sleeve") || n.Contains("glove") || n.Contains("eyelash")) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null) continue;

                var part = new GameObject(mf.name);
                part.transform.SetParent(holder.transform, false);
                part.transform.localPosition = invBasis * (mf.transform.position - fpsObj.transform.position);
                part.transform.localRotation = invBasis * mf.transform.rotation;
                part.transform.localScale = mf.transform.lossyScale;
                var pmf = part.AddComponent<MeshFilter>();
                pmf.sharedMesh = mf.sharedMesh;
                var pmr = part.AddComponent<MeshRenderer>();
                pmr.sharedMaterials = mr.sharedMaterials;
            }

            Vector3 trigLocal = triggerAnchor != null
                ? invBasis * (triggerAnchor.position - fpsObj.transform.position)
                : Vector3.zero;
            fpsObj.SetActive(wasActive);

            root.SetActive(true);
            Bounds combined = default;
            bool hasBounds = false;
            foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!hasBounds) { combined = r.bounds; hasBounds = true; }
                else combined.Encapsulate(r.bounds);
            }
            float muzzleZ = targetLength * 0.5f;
            if (hasBounds)
            {
                float maxDim = Mathf.Max(combined.size.x, Mathf.Max(combined.size.y, combined.size.z));
                float scale = maxDim > 1e-4f ? (targetLength / maxDim) : 1f;
                holder.transform.localScale = Vector3.one * scale;
                if (alignGripForBot)
                {
                    Vector3 anchorLocal = triggerAnchor != null ? (trigLocal * scale) : (combined.center * scale - new Vector3(0f, 0.03f, targetLength * 0.14f));
                    Vector3 desiredGrip = new Vector3(0f, -0.015f, -0.075f);
                    holder.transform.localPosition = desiredGrip - anchorLocal;
                }
                else
                {
                    holder.transform.localPosition = -combined.center * scale;
                }
                muzzleZ = (combined.max.z * scale) + holder.transform.localPosition.z;
            }
            root.SetActive(false);

            var muzzle = new GameObject("BotMuzzle");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.045f, Mathf.Max(0.45f, muzzleZ));

            return root;
        }

        public bool IsBombModeEnabled
        {
            get
            {
                if (ActiveCustomMap == null) return true;
                if (!ActiveCustomMap.enableBombMode) return false;
                string n = (ActiveCustomMap.mapDisplayName + " " + ActiveCustomMap.gameObject.name).ToLowerInvariant();
                return !n.Contains("mansion");
            }
        }

        public bool IsPositionInsideBombSite(Vector3 worldPos, out string siteName)
        {
            if (!IsBombModeEnabled)
            {
                siteName = string.Empty;
                return false;
            }
            if (IsInsideSiteAnchor(worldPos, bombSiteA))
            {
                siteName = "Zona A";
                return true;
            }
            if (IsInsideSiteAnchor(worldPos, bombSiteB))
            {
                siteName = "Zona B";
                return true;
            }
            siteName = string.Empty;
            return false;
        }

        private static bool IsInsideSiteAnchor(Vector3 worldPos, Transform siteAnchor)
        {
            if (siteAnchor == null) return false;
            float dx = Mathf.Abs(worldPos.x - siteAnchor.position.x);
            float dz = Mathf.Abs(worldPos.z - siteAnchor.position.z);
            float dy = Mathf.Abs(worldPos.y - siteAnchor.position.y);
            return dx <= BombSiteHalfExtent && dz <= BombSiteHalfExtent && dy <= 2.6f;
        }

        public bool IsC4PlantedActive()
        {
            var bomb = C4Bomb.Instance;
            return bomb != null && bomb.isPlanted && !bomb.isDefused && !bomb.isExploded;
        }

        public bool IsC4CarriedOrPlanted(ICombatant exclude = null)
        {
            if (IsC4PlantedActive()) return true;
            for (int i = 0; i < _combatants.Count; i++)
            {
                var c = _combatants[i];
                if (c == null || !c.IsAlive || c == exclude) continue;
                if (c is WeaponManager wm && wm.HasC4) return true;
                if (c is BotAgent bot && bot.CarriesC4) return true;
            }
            return false;
        }

        private int _nextPickupNetId = 1;

        public DroppedWeaponPickup SpawnDroppedWeapon(
            int slotNumber,
            string weaponName,
            int clipAmmo,
            int reserveAmmo,
            Vector3 worldPos,
            Vector3 tossForward,
            Transform droppedByActor = null,
            float ownerBlockDuration = 0.85f)
        {
            if (KerekeNetworkManager.Instance != null && KerekeNetworkManager.Instance.IsClientOnly)
            {
                NetworkMatchState.Instance?.RequestSpawnDroppedPickupRpc(
                    slotNumber, weaponName ?? string.Empty, clipAmmo, reserveAmmo, worldPos, tossForward);
                return null;
            }

            if (slotNumber == 4)
            {
                if (DroppedWeaponPickup.FindActiveDroppedC4() != null || IsC4PlantedActive())
                {
                    return null;
                }
            }

            GameObject tpl = ResolvePickupVisualTemplate(slotNumber, weaponName);
            DroppedWeaponPickup pickup = DroppedWeaponPickup.Spawn(slotNumber, weaponName, clipAmmo, reserveAmmo, tpl, worldPos, tossForward, droppedByActor, ownerBlockDuration);
            if (pickup != null && KerekeNetworkManager.Instance != null && KerekeNetworkManager.Instance.IsHostSession)
            {
                pickup.networkPickupId = _nextPickupNetId++;
                NetworkMatchState.Instance?.BroadcastSpawnDroppedPickup(pickup);
            }
            return pickup;
        }

        public void SpawnNetworkPickupClient(int networkPickupId, int slotNumber, string weaponName, int clipAmmo, int reserveAmmo, Vector3 exactPos, Quaternion exactRot, Transform droppedByActor)
        {
            GameObject tpl = ResolvePickupVisualTemplate(slotNumber, weaponName);
            DroppedWeaponPickup.SpawnAtExactPose(networkPickupId, slotNumber, weaponName, clipAmmo, reserveAmmo, tpl, exactPos, exactRot, droppedByActor, 0.85f);
        }

        public void ConsumeDroppedPickup(DroppedWeaponPickup pickup)
        {
            if (pickup == null) return;
            pickup.consumed = true;
            int netId = pickup.networkPickupId;
            Destroy(pickup.gameObject);
            if (netId > 0 && KerekeNetworkManager.Instance != null && KerekeNetworkManager.Instance.IsHostSession)
            {
                NetworkMatchState.Instance?.BroadcastConsumeDroppedPickup(netId);
            }
        }

        private GameObject ResolvePickupVisualTemplate(int slotNumber, string weaponName)
        {
            if (slotNumber == 4) return _playerWm != null ? _playerWm.c4WorldPrefab : null;
            if (slotNumber >= 5) return null; // Granadas y Kit de desactivacion construyen su propio modelo 3D
            return ResolveWeaponVisualTemplate(slotNumber, weaponName);
        }

        public RuntimeAnimatorController BotAnimatorController => botAnimatorController;
        public GameObject GetCharacterTemplate(PlayerTeam team) => team == PlayerTeam.Terrorist ? (_terroristTemplate ?? _ctTemplate) : (_ctTemplate ?? _terroristTemplate);
        public GameObject ResolveWeaponVisualTemplatePublic(int slotNumber, string weaponName) => ResolveWeaponVisualTemplate(slotNumber, weaponName);

        private GameObject ResolveWeaponVisualTemplate(int slotNumber, string weaponName)
        {
            if (slotNumber == 2) return _pistolVisualTemplate;
            if (slotNumber == 3) return _knifeVisualTemplate;
            if (slotNumber == 4) return _c4VisualTemplate;
            if (slotNumber == 5) return _heVisualTemplate;
            if (slotNumber == 6) return _flashVisualTemplate;
            if (slotNumber == 7) return _smokeVisualTemplate;
            if (!string.IsNullOrEmpty(weaponName))
            {
                if (weaponName.IndexOf("AK-47", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    weaponName.IndexOf("AKM", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (_akmVisualTemplate != null) return _akmVisualTemplate;
                }
                else if (weaponName.IndexOf("Remington", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (_shotgunVisualTemplate != null) return _shotgunVisualTemplate;
                }
                else if (weaponName.IndexOf("L96", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (_sniperVisualTemplate != null) return _sniperVisualTemplate;
                }
            }
            return _gunVisualTemplate;
        }

        public void StartNewRound()
        {
            if (_roundEndRoutine != null)
            {
                StopCoroutine(_roundEndRoutine);
                _roundEndRoutine = null;
            }

            if (IsMatchOver) return;

            bool swappedNow = false;
            if (!HasSwappedSides && halftimeAfterRounds > 0 && RoundNumber >= halftimeAfterRounds)
            {
                PerformHalftimeSwap();
                swappedNow = true;
            }
            _isHalftimeRound = swappedNow;

            RoundNumber++;
            _roundDamageLog.Clear();
            _roundPlanter = null;
            _roundDefuser = null;
            LastRoundMvpSummary = string.Empty;
            PlayerDeathReport = string.Empty;
            if (bombSiteA != null && bombSiteB != null)
            {
                RoundAttackSite = Random.value > 0.45f ? bombSiteB : bombSiteA;
                RoundIsFakePush = Random.value < 0.25f;
            }
            else
            {
                RoundAttackSite = bombSiteA != null ? bombSiteA : bombSiteB;
                RoundIsFakePush = false;
            }
            for (int i = 0; i < _combatants.Count; i++)
            {
                _combatants[i]?.ResetRoundStats();
            }
            float freezeSecs = Mathf.Max(1f, buyFreezeDuration);
            Phase = RoundPhase.BuyFreeze;
            BuyFreezeRemaining = freezeSecs;
            BuyWindowRemaining = Mathf.Max(freezeSecs, buyDuration);
            RoundTimeRemaining = ActiveCustomMap != null ? ActiveCustomMap.roundDuration : roundDuration;
            RoundWinner = null;

            if (swappedNow)
            {
                string newSideLabel = (_playerWm != null && _playerWm.playerTeam == PlayerTeam.CounterTerrorist)
                    ? "POLICÍA SWAT"
                    : "TERRORISTA";
                RoundBannerTitle = "¡CAMBIO DE BANDO!";
                RoundBannerSubtitle = $"Ahora eres {newSideLabel} • Ronda de Pistolas";
                _startBannerUntil = Time.time + 4.0f;
            }
            else
            {
                RoundBannerTitle = string.Empty;
                RoundBannerSubtitle = string.Empty;
                _startBannerUntil = 0f;
            }

            CleanupSceneRoundObjects();
            RebuildCombatantsAndSpawn();
        }

        private void PerformHalftimeSwap()
        {
            HasSwappedSides = true;

            // Intercambiar marcador y rachas de derrota junto con los equipos
            int tmpScore = TerroristScore;
            TerroristScore = CTScore;
            CTScore = tmpScore;

            int tmpLoss = _lossStreakT;
            _lossStreakT = _lossStreakCT;
            _lossStreakCT = tmpLoss;

            // Reordenar bots activos para que los que estaban en CT pasen a T y los de T pasen a CT (conservando bajas/muertes)
            var prevCTBots = new List<BotAgent>();
            var prevTBots = new List<BotAgent>();
            var inactiveBots = new List<BotAgent>();
            for (int i = 0; i < _bots.Count; i++)
            {
                var b = _bots[i];
                if (b == null) continue;
                if (!b.gameObject.activeSelf)
                {
                    inactiveBots.Add(b);
                }
                else
                {
                    b.ResetMatchEconomy();
                    if (b.Team == PlayerTeam.CounterTerrorist) prevCTBots.Add(b);
                    else prevTBots.Add(b);
                }
            }
            _bots.Clear();
            _bots.AddRange(prevCTBots);
            _bots.AddRange(prevTBots);
            _bots.AddRange(inactiveBots);

            // Cambiar bando de jugadores humanos remotos conectados
            if (KerekeNetworkManager.Instance != null && KerekeNetworkManager.Instance.IsHostSession)
            {
                for (int i = 0; i < NetworkPlayerAvatar.ActiveAvatars.Count; i++)
                {
                    var av = NetworkPlayerAvatar.ActiveAvatars[i];
                    if (av != null && !av.IsOwner && av.IsSpawned)
                    {
                        av.ServerSwapTeam();
                    }
                }
            }

            // Cambiar bando y reiniciar economia del jugador local para ronda de pistolas de la 2da mitad (manteniendo bajas/muertes)
            if (_playerWm == null) _playerWm = FindAnyObjectByType<WeaponManager>();
            if (_playerWm != null)
            {
                PlayerTeam nextTeam = _playerWm.playerTeam == PlayerTeam.Terrorist
                    ? PlayerTeam.CounterTerrorist
                    : PlayerTeam.Terrorist;
                _playerWm.SetTeam(nextTeam, false);
                _playerWm.ResetEconomyForHalf(IsBombModeEnabled && nextTeam == PlayerTeam.Terrorist);
                _playerDiedLastRound = true;
            }

            Debug.Log($"[Kereke] ¡CAMBIO DE BANDO tras Ronda {RoundNumber}! Nuevo marcador T:{TerroristScore} - CT:{CTScore}");
        }

        private void BeginActiveRound()
        {
            if (Phase != RoundPhase.BuyFreeze) return;
            Phase = RoundPhase.Playing;
            PlayingStartTime = Time.time;
            BuyFreezeRemaining = 0f;
            RoundBannerTitle = "¡COMIENZA LA RONDA!";
            RoundBannerSubtitle = (RoundNumber <= 1 || _isHalftimeRound) ? "Ronda de Pistolas — ¡A luchar!" : "¡A luchar!";
            _startBannerUntil = Time.time + 2.2f;
            TacticalWeaponAudio.PlayRadio("letsgo", 0.78f);
            if (KerekeNetworkManager.Instance != null && KerekeNetworkManager.Instance.IsHostSession && NetworkMatchState.Instance != null)
            {
                NetworkMatchState.Instance.SyncRoundBannerClientRpc(RoundBannerTitle, RoundBannerSubtitle, 2.2f);
            }
        }

        public void ApplyClientNetworkMatchStart(string mapName, int playersPerTeam, BotDifficulty difficulty)
        {
            terroristsTargetCount = Mathf.Clamp(playersPerTeam, 1, 12);
            ctsTargetCount = Mathf.Clamp(playersPerTeam, 1, 12);
            botDifficulty = difficulty;
            IsMatchStarted = true;
            IsMatchOver = false;
            MatchWinner = null;
            _killFeed.Clear();
            ApplyMapSelection(mapName);

            Time.timeScale = 1f;
            WeaponManager.IsGameMenuBlockingInput = false;
            if (_playerWm == null) _playerWm = FindAnyObjectByType<WeaponManager>();
            if (_playerWm != null)
            {
                PlayerTeam myTeam = NetworkPlayerAvatar.LocalAvatar != null ? NetworkPlayerAvatar.LocalAvatar.Team : _playerWm.playerTeam;
                _playerWm.ResetMatchStats();
                _playerWm.SetTeam(myTeam, false);
                _playerWm.InitializeMatchEconomy(false);
                var inp = _playerWm.GetComponent<StarterAssetsInputs>();
                if (inp != null) inp.SetCursorState(true);
            }
            CleanupSceneRoundObjects();
        }

        public void ReceiveClientKillFeed(string killerName, PlayerTeam? killerTeam, string victimName, PlayerTeam victimTeam, string weaponName, bool isHeadshot)
        {
            _killFeed.Insert(0, new KillFeedEntry
            {
                killerName = killerName,
                killerTeam = killerTeam,
                victimName = victimName,
                victimTeam = victimTeam,
                weaponName = weaponName,
                isHeadshot = isHeadshot,
                timestamp = Time.time
            });
            while (_killFeed.Count > 8) _killFeed.RemoveAt(_killFeed.Count - 1);
        }

        public void ApplyClientRoundBanner(string title, string subtitle, float duration)
        {
            RoundBannerTitle = title;
            RoundBannerSubtitle = subtitle;
            _startBannerUntil = Time.time + duration;
        }

        public void CleanupSceneRoundObjects()
        {
            var planted = GameObject.Find("Planted_C4");
            if (planted != null) Destroy(planted);
            if (C4Bomb.Instance != null) Destroy(C4Bomb.Instance.gameObject);

            var expSfx = GameObject.Find("C4_Explosion_SFX");
            if (expSfx != null) Destroy(expSfx);

            for (int i = DroppedWeaponPickup.ActivePickups.Count - 1; i >= 0; i--)
            {
                var p = DroppedWeaponPickup.ActivePickups[i];
                if (p != null) Destroy(p.gameObject);
            }
            DroppedWeaponPickup.ActivePickups.Clear();

            for (int i = ThrownGrenade.ActiveGrenades.Count - 1; i >= 0; i--)
            {
                var g = ThrownGrenade.ActiveGrenades[i];
                if (g != null) Destroy(g.gameObject);
            }
            ThrownGrenade.ActiveGrenades.Clear();
            ThrownGrenade.ClearActiveSmokeClouds();

            foreach (var obj in FindObjectsByType<Transform>())
            {
                if (obj.name == "BulletHole" || obj.name == "BloodImpact" ||
                    obj.name == "BulletHoleFX" || obj.name == "WorldImpactSparks" || obj.name == "BodyImpactBlood")
                {
                    Destroy(obj.gameObject);
                }
            }
        }

        private void RebuildCombatantsAndSpawn()
        {
            _combatants.Clear();

            if (_playerWm == null) _playerWm = FindAnyObjectByType<WeaponManager>();
            PlayerTeam pTeam = _playerWm != null ? _playerWm.playerTeam : PlayerTeam.Terrorist;
            bool isPistolRound = (RoundNumber <= 1 || _isHalftimeRound);

            bool bombMode = IsBombModeEnabled;
            bool c4Assigned = false;
            int humanT = 0;
            int humanCT = 0;
            if (_playerWm != null)
            {
                if (pTeam == PlayerTeam.Terrorist) humanT++;
                else humanCT++;
                bool givePlayerC4 = bombMode && pTeam == PlayerTeam.Terrorist && terroristsTargetCount > 0 && !c4Assigned;
                if (givePlayerC4) c4Assigned = true;
                Transform pAnchor = pTeam == PlayerTeam.Terrorist ? terroristSpawn : ctSpawn;
                Vector3 pPos = GetSlotSpawnPosition(pAnchor, 0, out Quaternion pRot);
                _playerWm.RespawnForNewRound(pPos, pRot, givePlayerC4, !isPistolRound && !_playerDiedLastRound);
                _combatants.Add(_playerWm);
            }
            _playerDiedLastRound = false;

            if (KerekeNetworkManager.Instance != null && KerekeNetworkManager.Instance.IsHostSession)
            {
                for (int i = 0; i < NetworkPlayerAvatar.ActiveAvatars.Count; i++)
                {
                    var av = NetworkPlayerAvatar.ActiveAvatars[i];
                    if (av == null || av.IsOwner || !av.IsSpawned) continue;
                    PlayerTeam rTeam = av.Team;
                    int slotIdx = rTeam == PlayerTeam.Terrorist ? humanT++ : humanCT++;
                    Transform rAnchor = rTeam == PlayerTeam.Terrorist ? terroristSpawn : ctSpawn;
                    Vector3 rPos = GetSlotSpawnPosition(rAnchor, slotIdx, out Quaternion rRot);
                    bool giveRemoteC4 = bombMode && rTeam == PlayerTeam.Terrorist && !c4Assigned;
                    if (giveRemoteC4) c4Assigned = true;
                    av.SpawnForRoundClientRpc(rPos, rRot, giveRemoteC4, !isPistolRound);
                    _combatants.Add(av);
                }
            }

            int botNeedT = Mathf.Max(0, terroristsTargetCount - humanT);
            int botNeedCT = Mathf.Max(0, ctsTargetCount - humanCT);

            int idx = 0;
            // Spawnear Bots Terroristas (estrictamente 1 solo C4 por ronda en todo el equipo, o sin C4 en mapas de solo eliminación)
            int nonCarrierIndex = 0;
            for (int i = 0; i < botNeedT; i++)
            {
                Vector3 pos = GetSlotSpawnPosition(terroristSpawn, i + humanT, out Quaternion rot);
                bool giveBotC4 = bombMode && !c4Assigned;
                if (giveBotC4) c4Assigned = true;
                BotAgent bot = GetOrCreateBot(idx++, PlayerTeam.Terrorist);
                bot.PrepareAndSpawnForRound(pos, rot, giveBotC4, botDifficulty, isPistolRound);

                TerroristTacticalRole role;
                float laneSign;
                if (giveBotC4)
                {
                    role = TerroristTacticalRole.Support;
                    laneSign = (i % 2 == 0) ? -1f : 1f;
                }
                else
                {
                    role = AssignTerroristRole(nonCarrierIndex, Mathf.Max(1, botNeedT - (c4Assigned ? 1 : 0)), RoundIsFakePush);
                    laneSign = (nonCarrierIndex % 3 == 0) ? -1f : (nonCarrierIndex % 3 == 1 ? 1f : 0f);
                    nonCarrierIndex++;
                }
                bot.ConfigureTerroristTactics(role, laneSign);
                _combatants.Add(bot);
            }

            // Spawnear Bots Policías (SWAT)
            for (int i = 0; i < botNeedCT; i++)
            {
                Vector3 pos = GetSlotSpawnPosition(ctSpawn, i + humanCT, out Quaternion rot);
                BotAgent bot = GetOrCreateBot(idx++, PlayerTeam.CounterTerrorist);
                bot.PrepareAndSpawnForRound(pos, rot, false, botDifficulty, isPistolRound);
                _combatants.Add(bot);
            }

            for (int k = idx; k < _bots.Count; k++)
            {
                _bots[k].gameObject.SetActive(false);
                _bots[k].NetworkAvatar?.SetServerActive(false);
            }

            RefreshAliveCounts();

            if (IsTutorialMode)
            {
                UpdateTutorialMode();
                return;
            }
        }

        private static TerroristTacticalRole AssignTerroristRole(int slotIdx, int nonCarrierTotal, bool isFakeRound)
        {
            if (nonCarrierTotal <= 1) return TerroristTacticalRole.Entry;
            if (isFakeRound && slotIdx == 1 && nonCarrierTotal >= 3)
            {
                return TerroristTacticalRole.FakePush;
            }
            int mod = slotIdx % 4;
            switch (mod)
            {
                case 0: return TerroristTacticalRole.Entry;
                case 1: return TerroristTacticalRole.MidControl;
                case 2: return nonCarrierTotal >= 3 ? TerroristTacticalRole.Lurker : TerroristTacticalRole.Entry;
                default: return TerroristTacticalRole.Support;
            }
        }

        private BotAgent GetOrCreateBot(int index, PlayerTeam team)
        {
            while (_bots.Count <= index)
            {
                var go = new GameObject($"Bot_{_bots.Count + 1}");
                var agent = go.AddComponent<BotAgent>();
                _bots.Add(agent);
            }

            BotAgent bot = _bots[index];
            bot.gameObject.SetActive(true);
            if (string.IsNullOrEmpty(bot.DisplayName) || bot.DisplayName.StartsWith("Bot_"))
            {
                bot.SetBotDisplayName(GetMatchBotName(index));
            }
            GameObject visualTpl = team == PlayerTeam.Terrorist
                ? (_terroristTemplate ?? _ctTemplate)
                : (_ctTemplate ?? _terroristTemplate);
            bot.SetAkmVisualTemplate(_akmVisualTemplate);
            bot.SetExtraPrimaryVisualTemplates(_shotgunVisualTemplate, _sniperVisualTemplate);
            bot.ConfigureForTeam(team, index + 1, this, visualTpl, _gunVisualTemplate, _pistolVisualTemplate, botShootClip,
                _playerWm != null ? _playerWm.c4WorldPrefab : null, botAnimatorController);
            if (KerekeNetworkManager.Instance != null && KerekeNetworkManager.Instance.IsHostSession)
            {
                KerekeNetworkManager.Instance.EnsureBotAvatarFor(bot);
            }
            return bot;
        }

        public void SpawnLateJoiningNetworkPlayer(NetworkPlayerAvatar av)
        {
            if (av == null || !av.IsSpawned || av.IsOwner || !IsMatchStarted) return;
            if (KerekeNetworkManager.Instance == null || !KerekeNetworkManager.Instance.IsHostSession) return;

            Transform anchor = av.Team == PlayerTeam.Terrorist ? terroristSpawn : ctSpawn;
            int slotIdx = 1 + (int)(av.OwnerClientId % 5);
            Vector3 pos = GetSlotSpawnPosition(anchor, slotIdx, out Quaternion rot);
            av.SpawnForRoundClientRpc(pos, rot, false, false);
            if (!_combatants.Contains(av)) _combatants.Add(av);
        }

        private Vector3 GetSlotSpawnPosition(Transform anchor, int slotIndex, out Quaternion rot)
        {
            GetMapPlayableBounds(out float minX, out float maxX, out float minZ, out float maxZ);
            if (anchor == null)
            {
                rot = Quaternion.identity;
                return new Vector3((slotIndex % 4 - 1.5f) * 1.85f, 0.25f, (1 - slotIndex / 4) * 1.85f);
            }
            rot = anchor.rotation;
            int col = slotIndex % 4;
            int row = slotIndex / 4;
            float sideOffset = (col - 1.5f) * 1.85f;
            float depthOffset = (1 - row) * 1.85f;
            Vector3 p = anchor.position + anchor.right * sideOffset + anchor.forward * depthOffset;
            p.x = Mathf.Clamp(p.x, minX, maxX);
            p.z = Mathf.Clamp(p.z, minZ, maxZ);
            return p;
        }

        private void Update()
        {
            if (!_initialized || !IsMatchStarted) return;

            if (KerekeNetworkManager.Instance != null && KerekeNetworkManager.Instance.IsClientOnly)
            {
                SyncClientFrameFromNetworkState();
                RefreshAliveCounts();

            if (IsTutorialMode)
            {
                UpdateTutorialMode();
                return;
            }
                if (_startBannerUntil > 0f && Time.time >= _startBannerUntil)
                {
                    _startBannerUntil = 0f;
                    RoundBannerTitle = string.Empty;
                    RoundBannerSubtitle = string.Empty;
                }
                return;
            }

            RefreshAliveCounts();

            if (IsTutorialMode)
            {
                UpdateTutorialMode();
                return;
            }

            if (Phase == RoundPhase.BuyFreeze)
            {
                if (_startBannerUntil > 0f && Time.time >= _startBannerUntil)
                {
                    _startBannerUntil = 0f;
                    RoundBannerTitle = string.Empty;
                    RoundBannerSubtitle = string.Empty;
                }
                BuyFreezeRemaining = Mathf.Max(0f, BuyFreezeRemaining - Time.deltaTime);
                if (BuyWindowRemaining > 0f)
                {
                    BuyWindowRemaining = Mathf.Max(0f, BuyWindowRemaining - Time.deltaTime);
                }
                if (BuyFreezeRemaining <= 0f)
                {
                    BeginActiveRound();
                }
                return;
            }

            if (Phase != RoundPhase.Playing) return;

            if (_startBannerUntil > 0f && Time.time >= _startBannerUntil)
            {
                _startBannerUntil = 0f;
                RoundBannerTitle = string.Empty;
                RoundBannerSubtitle = string.Empty;
            }

            if (BuyWindowRemaining > 0f)
            {
                BuyWindowRemaining = Mathf.Max(0f, BuyWindowRemaining - Time.deltaTime);
            }

            var bomb = C4Bomb.Instance;
            bool bombPlanted = bomb != null && bomb.isPlanted && !bomb.isDefused && !bomb.isExploded;

            if (bomb != null && bomb.isExploded)
            {
                EndRound(PlayerTeam.Terrorist, "¡TERRORISTAS GANAN!", "La bomba C4 explotó", true);
                return;
            }
            if (bomb != null && bomb.isDefused)
            {
                EndRound(PlayerTeam.CounterTerrorist, "¡POLICÍAS GANAN!", "La bomba C4 fue desactivada", true);
                return;
            }

            if (!bombPlanted)
            {
                RoundTimeRemaining = Mathf.Max(0f, RoundTimeRemaining - Time.deltaTime);
            }

            if (AliveCTs == 0 && (terroristsTargetCount > 0))
            {
                EndRound(PlayerTeam.Terrorist, "¡TERRORISTAS GANAN!", "Todos los policías eliminados", false);
            }
            else if (AliveTerrorists == 0 && !bombPlanted && (ctsTargetCount > 0))
            {
                EndRound(PlayerTeam.CounterTerrorist, "¡POLICÍAS GANAN!", "Todos los terroristas eliminados", false);
            }
            else if (!bombPlanted && RoundTimeRemaining <= 0f)
            {
                EndRound(PlayerTeam.CounterTerrorist, "¡POLICÍAS GANAN!", "Se agotó el tiempo de la ronda", false);
            }
        }

        private void SyncClientFrameFromNetworkState()
        {
            var net = NetworkMatchState.Instance;
            if (net != null && net.IsSpawned)
            {
                RoundNumber = net.NetRoundNumber.Value;
                TerroristScore = net.NetTerroristScore.Value;
                CTScore = net.NetCTScore.Value;
                Phase = (RoundPhase)net.NetPhase.Value;
                BuyFreezeRemaining = net.NetBuyFreezeRemaining.Value;
                BuyWindowRemaining = net.NetBuyWindowRemaining.Value;
                RoundTimeRemaining = net.NetRoundTimeRemaining.Value;
            }

            _combatants.Clear();
            if (_playerWm != null) _combatants.Add(_playerWm);
            for (int i = 0; i < NetworkPlayerAvatar.ActiveAvatars.Count; i++)
            {
                var av = NetworkPlayerAvatar.ActiveAvatars[i];
                if (av != null && !av.IsOwner) _combatants.Add(av);
            }
            for (int i = 0; i < NetworkBotAvatar.ActiveBots.Count; i++)
            {
                var b = NetworkBotAvatar.ActiveBots[i];
                if (b != null && b.IsBotActiveInMatch) _combatants.Add(b);
            }
        }

        public void RefreshAliveCounts()
        {
            int aliveT = 0;
            int aliveCT = 0;
            for (int i = 0; i < _combatants.Count; i++)
            {
                var c = _combatants[i];
                if (c == null || !c.IsAlive) continue;
                if (c.Team == PlayerTeam.Terrorist) aliveT++;
                else aliveCT++;
            }
            AliveTerrorists = aliveT;
            AliveCTs = aliveCT;
        }

        public void BroadcastNoise(Vector3 worldPos, float radius, PlayerTeam sourceTeam, ICombatant source = null)
        {
            if (!IsMatchStarted || Phase != RoundPhase.Playing || radius <= 0.1f) return;
            for (int i = 0; i < _bots.Count; i++)
            {
                var b = _bots[i];
                if (b == null || !b.gameObject.activeInHierarchy || !b.IsAlive) continue;
                if (b.Team == sourceTeam || ReferenceEquals(b, source)) continue;
                b.OnHeardNoise(worldPos, radius);
            }
        }

        public void NotifyBombPlanted(ICombatant planter)
        {
            if (_roundPlanter == null && planter != null)
            {
                _roundPlanter = planter;
            }
            TacticalWeaponAudio.PlayRadio("bombpl", 0.90f);
            if (KerekeNetworkManager.Instance != null && KerekeNetworkManager.Instance.IsHostSession && planter is BotAgent && C4Bomb.Instance != null && NetworkMatchState.Instance != null)
            {
                NetworkMatchState.Instance.BroadcastBombPlantedFromServer(C4Bomb.Instance.transform.position, C4Bomb.Instance.transform.rotation);
            }
        }

        public void NotifyBombDefused(ICombatant defuser)
        {
            if (defuser != null)
            {
                _roundDefuser = defuser;
            }
            TacticalWeaponAudio.PlayRadio("bombdef", 0.90f);
            if (KerekeNetworkManager.Instance != null && KerekeNetworkManager.Instance.IsHostSession && defuser is BotAgent && NetworkMatchState.Instance != null)
            {
                NetworkMatchState.Instance.BroadcastBombDefusedFromServer();
            }
        }

        public void RecordCombatDamage(ICombatant attacker, ICombatant victim, float damageApplied)
        {
            if (attacker == null || victim == null || attacker == victim || attacker.Team == victim.Team) return;
            if (damageApplied <= 0f) return;

            var key = (victim, attacker);
            _roundDamageLog.TryGetValue(key, out CombatDamageEntry entry);
            entry.Damage += damageApplied;
            entry.Hits++;
            _roundDamageLog[key] = entry;
            attacker.AddRoundDamage(Mathf.RoundToInt(damageApplied));
        }

        public void NotifyCombatantDied(ICombatant victim, ICombatant attacker, string weaponName = null, bool isHeadshot = false)
        {
            if (victim is WeaponManager)
            {
                _playerDiedLastRound = true;
            }
            if (victim != null)
            {
                victim.RecordDeath();
                if (attacker != null && attacker.Team != victim.Team)
                {
                    attacker.RecordKill();
                }

                // Repartir asistencias a compañeros que hicieron >= 25 de daño a esta víctima en la ronda
                foreach (var kv in _roundDamageLog)
                {
                    if (kv.Key.victim != victim) continue;
                    var assister = kv.Key.attacker;
                    if (assister == null || assister == attacker || assister.Team == victim.Team) continue;
                    if (kv.Value.Damage >= 25f)
                    {
                        assister.RecordAssist();
                    }
                }

                // Si murió el jugador local, generar resumen detallado de daño recibido e infligido
                if (victim is WeaponManager)
                {
                    string killerTxt = attacker != null ? attacker.DisplayName : "Explosión C4";
                    string wTxt = !string.IsNullOrEmpty(weaponName) ? weaponName : (attacker != null ? attacker.EquippedWeaponLabel : "C4");
                    string dealtPart = string.Empty;
                    if (attacker != null)
                    {
                        _roundDamageLog.TryGetValue((victim, attacker), out CombatDamageEntry takenEntry);
                        _roundDamageLog.TryGetValue((attacker, victim), out CombatDamageEntry givenEntry);
                        dealtPart = $"  •  Recibiste {Mathf.RoundToInt(takenEntry.Damage)} ({takenEntry.Hits} imp.)  •  Le diste {Mathf.RoundToInt(givenEntry.Damage)} ({givenEntry.Hits} imp.)";
                    }
                    else
                    {
                        dealtPart = $"  •  Daño en esta ronda: {victim.RoundDamage}";
                    }
                    PlayerDeathReport = $"Eliminado por {killerTxt} [{wTxt}]{dealtPart}";
                }

                string usedWeapon = !string.IsNullOrEmpty(weaponName)
                    ? weaponName
                    : (attacker != null ? attacker.EquippedWeaponLabel : "C4");
                string killerName = attacker != null ? attacker.DisplayName : "Explosión C4";
                PlayerTeam? killerTeam = attacker != null ? (PlayerTeam?)attacker.Team : null;

                _killFeed.Insert(0, new KillFeedEntry
                {
                    killerName = killerName,
                    killerTeam = killerTeam,
                    victimName = victim.DisplayName,
                    victimTeam = victim.Team,
                    weaponName = usedWeapon,
                    isHeadshot = isHeadshot,
                    timestamp = Time.time
                });
                while (_killFeed.Count > 8)
                {
                    _killFeed.RemoveAt(_killFeed.Count - 1);
                }
                if (KerekeNetworkManager.Instance != null && KerekeNetworkManager.Instance.IsHostSession && NetworkMatchState.Instance != null)
                {
                    int kTeamInt = killerTeam.HasValue ? ((int)killerTeam.Value + 1) : 0;
                    NetworkMatchState.Instance.SyncKillFeedClientRpc(
                        killerName ?? string.Empty,
                        kTeamInt,
                        victim.DisplayName ?? string.Empty,
                        (int)victim.Team,
                        usedWeapon ?? string.Empty,
                        isHeadshot);
                }
            }
            if (attacker != null && victim != null && attacker.Team != victim.Team)
            {
                int reward = GetWeaponKillReward(weaponName, attacker);
                if (attacker is WeaponManager awm)
                {
                    awm.AddMoney(reward);
                }
                else if (attacker is BotAgent abot)
                {
                    abot.AddMoney(reward);
                }
                else if (attacker is NetworkPlayerAvatar anav)
                {
                    anav.AddMoneyClientRpc(reward);
                }
            }
            RefreshAliveCounts();

            if (IsTutorialMode)
            {
                UpdateTutorialMode();
                return;
            }
        }

        private static int GetWeaponKillReward(string weaponName, ICombatant attacker)
        {
            string wName = !string.IsNullOrEmpty(weaponName)
                ? weaponName
                : (attacker != null ? attacker.EquippedWeaponLabel : string.Empty);
            if (attacker is WeaponManager awm && awm.CurrentWeapon != null && awm.CurrentWeapon.slotNumber == 3 && string.IsNullOrEmpty(weaponName))
            {
                return 1500;
            }
            if (!string.IsNullOrEmpty(wName))
            {
                if (wName.IndexOf("Mariposa", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    wName.IndexOf("Cuchillo", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return 1500;
                if (wName.IndexOf("Remington", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return 900;
                if (wName.IndexOf("L96", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return 100;
            }
            return 300;
        }

        private void EndRound(PlayerTeam winner, string title, string subtitle, bool objectiveWin)
        {
            if (Phase != RoundPhase.Playing && Phase != RoundPhase.BuyFreeze) return;

            TacticalWeaponAudio.PlayRadio(winner == PlayerTeam.Terrorist ? "terwin" : "ctwin", 0.90f);

            if (winner == PlayerTeam.Terrorist)
            {
                TerroristScore++;
                _lossStreakT = 0;
                _lossStreakCT = Mathf.Min(3, _lossStreakCT + 1);
            }
            else
            {
                CTScore++;
                _lossStreakCT = 0;
                _lossStreakT = Mathf.Min(3, _lossStreakT + 1);
            }

            // Calcular MVP de la ronda dentro del equipo ganador
            ICombatant mvp = null;
            float bestMvpScore = -1f;
            for (int i = 0; i < _combatants.Count; i++)
            {
                var c = _combatants[i];
                if (c == null || c.Team != winner) continue;
                float score = c.RoundKills * 2.0f +
                              (c == _roundDefuser ? 3.5f : 0f) +
                              (c == _roundPlanter && winner == PlayerTeam.Terrorist ? 2.2f : 0f) +
                              c.RoundDamage / 110f +
                              (c.IsAlive ? 0.25f : 0f);
                if (score > bestMvpScore)
                {
                    bestMvpScore = score;
                    mvp = c;
                }
            }
            if (mvp != null)
            {
                mvp.RecordMvp();
                string mvpReason = mvp == _roundDefuser
                    ? "Desactivó la C4"
                    : (mvp == _roundPlanter && winner == PlayerTeam.Terrorist
                        ? "Plantó la C4"
                        : (mvp.RoundKills > 0 ? $"{mvp.RoundKills} {(mvp.RoundKills == 1 ? "baja" : "bajas")} en la ronda" : $"{mvp.RoundDamage} de daño"));
                LastRoundMvpSummary = $"MVP: {mvp.DisplayName} ({mvpReason})";
            }

            // Si ambos equipos llegan empatados a 11 victorias, la partida se extiende hasta 15 victorias
            bool enteredOvertimeJustNow = false;
            if (!IsOvertime && TerroristScore == overtimeTriggerTieWins && CTScore == overtimeTriggerTieWins)
            {
                IsOvertime = true;
                CurrentTargetWins = Mathf.Max(CurrentTargetWins, targetWinsOvertime);
                enteredOvertimeJustNow = true;
            }

            // Comprobar si algún equipo alcanzó las victorias necesarias (12, o 15 tras empate 11-11)
            if (TerroristScore >= CurrentTargetWins || CTScore >= CurrentTargetWins)
            {
                Phase = RoundPhase.MatchOver;
                IsMatchOver = true;
                PlayerTeam matchWinTeam = TerroristScore >= CurrentTargetWins ? PlayerTeam.Terrorist : PlayerTeam.CounterTerrorist;
                MatchWinner = matchWinTeam;
                RoundWinner = winner;

                bool playerWon = (_playerWm != null && _playerWm.playerTeam == matchWinTeam);
                RoundBannerTitle = matchWinTeam == PlayerTeam.Terrorist
                    ? "¡TERRORISTAS GANAN LA PARTIDA!"
                    : "¡POLICÍAS GANAN LA PARTIDA!";
                string mvpPart = string.IsNullOrEmpty(LastRoundMvpSummary) ? string.Empty : $"  •  {LastRoundMvpSummary}";
                string tabHint = $"\nMantén [{KerekeInput.GetLabel(GameAction.Scoreboard)}] para ver la tabla final";
                RoundBannerSubtitle = $"{(playerWon ? "¡VICTORIA DE TU EQUIPO!" : "DERROTA")}  •  Final {TerroristScore} - {CTScore}{(IsOvertime ? " (Tiempo Extra 15)" : "")}{mvpPart}{tabHint}";

                if (KerekeNetworkManager.Instance != null && KerekeNetworkManager.Instance.IsHostSession && NetworkMatchState.Instance != null)
                {
                    string netSubtitle = $"Final {TerroristScore} - {CTScore}{(IsOvertime ? " (Tiempo Extra 15)" : "")}{mvpPart}{tabHint}";
                    NetworkMatchState.Instance.SyncRoundBannerClientRpc(RoundBannerTitle, netSubtitle, 10.5f);
                }

                Debug.Log($"[Kereke FIN DE PARTIDA] {RoundBannerTitle} | Marcador Final T:{TerroristScore} - CT:{CTScore}");
                _roundEndRoutine = StartCoroutine(FinishMatchAfterDelay());
                return;
            }

            Phase = RoundPhase.RoundOver;
            RoundWinner = winner;
            RoundBannerTitle = title;
            string extraNote = string.IsNullOrEmpty(LastRoundMvpSummary) ? string.Empty : $"  •  {LastRoundMvpSummary}";
            if (enteredOvertimeJustNow)
            {
                extraNote += $"  •  ¡EMPATE 11-11! SE EXTIENDE A {CurrentTargetWins} VICTORIAS";
            }
            else if (!HasSwappedSides && halftimeAfterRounds > 0 && RoundNumber >= halftimeAfterRounds)
            {
                extraNote += "  •  ¡CAMBIO DE BANDO EN LA SIGUIENTE RONDA!";
            }
            RoundBannerSubtitle = subtitle + extraNote;

            int winReward = objectiveWin ? 3500 : 3250;
            int loserStreak = winner == PlayerTeam.Terrorist ? _lossStreakCT : _lossStreakT;
            int loseReward = 1400 + Mathf.Max(0, loserStreak - 1) * 500;

            for (int i = 0; i < _combatants.Count; i++)
            {
                var c = _combatants[i];
                if (c == null) continue;
                int bonus = (c.Team == winner) ? winReward : loseReward;
                if (c is WeaponManager p) p.AddMoney(bonus);
                else if (c is BotAgent b) b.AddMoney(bonus);
                else if (c is NetworkPlayerAvatar nav && nav.IsSpawned) nav.AddMoneyClientRpc(bonus);
            }

            if (KerekeNetworkManager.Instance != null && KerekeNetworkManager.Instance.IsHostSession && NetworkMatchState.Instance != null)
            {
                NetworkMatchState.Instance.SyncRoundBannerClientRpc(RoundBannerTitle, RoundBannerSubtitle, 4.2f);
            }

            Debug.Log($"[Kereke Ronda {RoundNumber}] {title} — {subtitle} | T:{TerroristScore} - CT:{CTScore} (Meta:{CurrentTargetWins})");
            _roundEndRoutine = StartCoroutine(RestartAfterDelay());
        }

        private IEnumerator RestartAfterDelay()
        {
            yield return new WaitForSeconds(roundEndDelay);
            StartNewRound();
        }

        private IEnumerator FinishMatchAfterDelay()
        {
            yield return new WaitForSeconds(10.5f);
            ReturnToMainMenu();
            GameMenuUI.Instance?.SetScreen(MenuScreen.Lobby);
        }
    }
}
