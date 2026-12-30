using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StarterAssets
{
    public enum MenuScreen
    {
        MainMenu,
        Lobby,
        Options,
        Playing,
        Paused,
        BuyMenu
    }

    /// <summary>
    /// Interfaz uGUI + TextMeshPro SDF de Menú Principal, Opciones, Pausa [Esc] y Tienda de Armas [B].
    /// Escala automáticamente con CanvasScaler (1920x1080) sin texto pixelado.
    /// </summary>
    public class GameMenuUI : MonoBehaviour
    {
        public static GameMenuUI Instance { get; private set; }

        public MenuScreen CurrentScreen { get; private set; } = MenuScreen.MainMenu;

        private readonly List<string> _availableMaps = new List<string>
        {
            "Complejo Táctico"
        };
        private int _selectedMapIndex = 0;
        private PlayerTeam _selectedTeam = PlayerTeam.Terrorist;
        public PlayerTeam SelectedTeam => _selectedTeam;
        private int _playersPerTeam = 3;
        private BotDifficulty _selectedDifficulty = BotDifficulty.Normal;

        private enum LobbyPlayMode { Solo, Lan, Steam }
        private LobbyPlayMode _lobbyPlayMode = LobbyPlayMode.Solo;
        private float _nextLanUiRefreshTime = 0f;

        private float _sensitivity = 1.0f;
        private float _volume = 0.85f;
        private float _fov = 74f;
        private string _playerName = "Jugador";
        private const string PlayerNamePrefKey = "Kereke_PlayerName";
        private const string PlayerNameCustomPrefKey = "Kereke_PlayerNameCustom";

        public static string GetSavedPlayerName()
        {
            var net = KerekeNetworkManager.Instance;
            bool steamReady = net != null && net.IsSteamInitialized;
            bool inSteamSession = steamReady &&
                (net.SessionMode == NetworkSessionMode.SteamHost || net.SessionMode == NetworkSessionMode.SteamClient);

            string steamName = string.Empty;
            if (steamReady)
            {
                string rawSteam = Steamworks.SteamClient.Name;
                if (!string.IsNullOrWhiteSpace(rawSteam))
                {
                    steamName = rawSteam.Trim();
                    if (steamName.Length > 18) steamName = steamName.Substring(0, 18);
                }
            }

            if (inSteamSession && !string.IsNullOrEmpty(steamName))
            {
                return steamName;
            }

            string saved = PlayerPrefs.GetString(PlayerNamePrefKey, string.Empty);
            saved = string.IsNullOrWhiteSpace(saved) ? string.Empty : saved.Trim();
            bool hasCustom = PlayerPrefs.GetInt(PlayerNameCustomPrefKey, 0) == 1 &&
                             !string.IsNullOrEmpty(saved) &&
                             !string.Equals(saved, "Jugador", StringComparison.OrdinalIgnoreCase);

            if (!hasCustom && !string.IsNullOrEmpty(steamName))
            {
                return steamName;
            }

            if (string.IsNullOrEmpty(saved)) return "Jugador";
            return saved.Length > 18 ? saved.Substring(0, 18) : saved;
        }

        private MenuScreen _optionsReturnScreen = MenuScreen.MainMenu;
        private string _buyFeedback = string.Empty;
        private float _buyFeedbackUntil;

        private WeaponManager _wm;
        private FirstPersonController _fpc;
        private StarterAssetsInputs _inputs;

        // uGUI references
        private Canvas _canvas;
        private UnityEngine.UI.Image _menuBgPhotoImg;
        private UnityEngine.UI.Image _backdropImg;
        private GameObject _mainPanel;
        private GameObject _lobbyPanel;
        private GameObject _optionsPanel;
        private GameObject _pausePanel;
        private GameObject _buyPanel;

        // Lobby widgets
        private TextMeshProUGUI _mapBtnLbl, _lobbyMapInfoLbl;
        private UnityEngine.UI.Button _teamTBtn, _teamCTBtn;
        private TextMeshProUGUI _teamTLbl, _teamCTLbl;
        private TextMeshProUGUI _countLbl;
        private UnityEngine.UI.Button _lobbyMapBtn, _lobbyMinusBtn, _lobbyPlusBtn;
        private UnityEngine.UI.Button _diffEasyBtn, _diffNormalBtn, _diffHardBtn;
        private UnityEngine.UI.Button _modeSoloBtn, _modeLanBtn, _modeSteamBtn;
        private TextMeshProUGUI _netStatusLbl, _startMatchLbl;
        private UnityEngine.UI.Button _startMatchBtn, _netLeaveBtn, _steamInviteBtn;
        private GameObject _lanControlsRow, _steamControlsRow, _netRoomsBox;
        private TMP_InputField _lanIpInput;
        private readonly UnityEngine.UI.Button[] _netRoomBtns = new UnityEngine.UI.Button[3];
        private readonly TextMeshProUGUI[] _netRoomLbls = new TextMeshProUGUI[3];
        private readonly List<TextMeshProUGUI> _lobbyRowsT = new List<TextMeshProUGUI>();
        private readonly List<TextMeshProUGUI> _lobbyRowsCT = new List<TextMeshProUGUI>();

        // Options widgets & tabs (0: General, 1: Mira, 2: Controles)
        private int _optionsTabIndex = 0;
        private UnityEngine.UI.Button[] _optTabBtns;
        private GameObject[] _optTabPages;
        private TextMeshProUGUI _sensValLbl, _volValLbl, _shotsVolValLbl, _stepsVolValLbl, _fovValLbl;
        private UnityEngine.UI.Slider _sensSlider, _volSlider, _shotsVolSlider, _stepsVolSlider, _fovSlider;
        private TMP_InputField _playerNameInput;
        private UnityEngine.UI.Image _playerNameBoxImg;
        private Outline _playerNameBorder;
        private TextMeshProUGUI _playerNameHintLbl;
        private readonly List<(int Width, int Height)> _resolutions = new List<(int, int)>();
        private int _selectedResIndex = 0;
        private int _screenModeIndex = 1; // 0: Pantalla Completa, 1: Sin Bordes, 2: Ventana
        private TextMeshProUGUI _resValLbl, _screenModeBtnLbl;
        private UnityEngine.UI.Button _gfxLowBtn, _gfxMedBtn, _gfxHighBtn, _fpsCapBtn;
        private TextMeshProUGUI _fpsCapBtnLbl, _gfxHintLbl;
        private readonly List<UnityEngine.UI.Button> _chColorBtns = new List<UnityEngine.UI.Button>();
        private TextMeshProUGUI _chLenValLbl, _chThickValLbl, _chGapValLbl, _chDotBtnLbl, _chDynBtnLbl;
        private UnityEngine.UI.Slider _chLenSlider, _chThickSlider, _chGapSlider;
        private UnityEngine.UI.Button _chDotBtn, _chDynBtn;
        private RectTransform _chPrevLeft, _chPrevRight, _chPrevTop, _chPrevBot, _chPrevDot;

        // Rebind widgets
        private GameAction? _listeningAction;
        private int _listenArmedFrame;
        private TextMeshProUGUI _rebindHintLbl;
        private readonly Dictionary<GameAction, (UnityEngine.UI.Button Btn, TextMeshProUGUI Lbl)> _rebindWidgets =
            new Dictionary<GameAction, (UnityEngine.UI.Button, TextMeshProUGUI)>();

        private struct ShopCardUI
        {
            public int ItemId;
            public int HotkeyNum;
            public int Price;
            public string BaseTitle;
            public UnityEngine.UI.Button CardBtn;
            public UnityEngine.UI.Image BorderImg;
            public UnityEngine.UI.Image IconImg;
            public TextMeshProUGUI KeyBadgeLbl;
            public TextMeshProUGUI TitleLbl;
            public TextMeshProUGUI PriceLbl;
            public UnityEngine.UI.Button RefundBtn;
        }

        // Buy menu widgets
        private TextMeshProUGUI _buyMoneyLbl, _buyTimerLbl, _buyFeedbackLbl;
        private UnityEngine.UI.Button _buyUndoBtn;
        private TextMeshProUGUI _buyUndoLbl;
        private readonly List<ShopCardUI> _shopCards = new List<ShopCardUI>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            TacticalAudioSettings.EnsureLoaded();
            _sensitivity = PlayerPrefs.GetFloat("Kereke_Sens", 1.0f);
            _volume = TacticalAudioSettings.MasterVolume;
            _fov = PlayerPrefs.GetFloat("Kereke_FOV", 74f);
            _playerName = GetSavedPlayerName();
            TacticalGraphicsSettings.EnsureInitialized();
            InitResolutionOptions();
            TacticalUIHelper.EnsureCrosshairPrefsLoaded();
            KerekeInput.EnsureLoaded();

            TacticalUIHelper.EnsureEventSystem();
            BuildMenuUI();
        }

        private void Start()
        {
            CachePlayerRefs();
            RefreshAvailableMapsList();
            _playerName = GetSavedPlayerName();
            if (_playerNameInput != null) _playerNameInput.SetTextWithoutNotify(_playerName);
            TacticalGraphicsSettings.ApplyAll();
            ApplyUserOptions();

            var mm = MatchRoundManager.Instance;
#if !UNITY_EDITOR
            ApplyResolutionSettings(false);
#endif
            EnsureNetworkEventsSubscribed();
            if (mm != null && !mm.startMatchPausedInMenu)
            {
                SetScreen(MenuScreen.Playing);
            }
            else
            {
                SetScreen(MenuScreen.MainMenu);
            }
        }

        private void InitResolutionOptions()
        {
            _resolutions.Clear();
            var seen = new HashSet<(int, int)>();
            var presets = new (int w, int h)[]
            {
                (1024, 600),
                (1024, 768),
                (1280, 720),
                (1366, 768),
                (1600, 900),
                (1920, 1080),
                (2560, 1440)
            };
            for (int i = 0; i < presets.Length; i++)
            {
                if (seen.Add(presets[i])) _resolutions.Add(presets[i]);
            }
            var nativeList = Screen.resolutions;
            if (nativeList != null)
            {
                for (int i = 0; i < nativeList.Length; i++)
                {
                    int w = nativeList[i].width;
                    int h = nativeList[i].height;
                    if (w >= 1024 && h >= 600 && seen.Add((w, h)))
                    {
                        _resolutions.Add((w, h));
                    }
                }
            }
            _resolutions.Sort((a, b) =>
            {
                int cmp = a.Width.CompareTo(b.Width);
                return cmp != 0 ? cmp : a.Height.CompareTo(b.Height);
            });

            int defW = Screen.currentResolution.width > 0 ? Screen.currentResolution.width : 1920;
            int defH = Screen.currentResolution.height > 0 ? Screen.currentResolution.height : 1080;
            if (!PlayerPrefs.HasKey("Kereke_ResW") && TacticalGraphicsSettings.IsLowQuality)
            {
                if (defH < 720)
                {
                    defW = 1024;
                    defH = 600;
                }
                else
                {
                    defW = 1280;
                    defH = 720;
                }
            }
            int savedW = PlayerPrefs.GetInt("Kereke_ResW", defW);
            int savedH = PlayerPrefs.GetInt("Kereke_ResH", defH);
            _screenModeIndex = Mathf.Clamp(PlayerPrefs.GetInt("Kereke_ScreenMode", 1), 0, 2);

            _selectedResIndex = _resolutions.FindIndex(r => r.Width == savedW && r.Height == savedH);
            if (_selectedResIndex < 0)
            {
                _selectedResIndex = _resolutions.FindIndex(r => r.Width == 1920 && r.Height == 1080);
            }
            if (_selectedResIndex < 0) _selectedResIndex = Mathf.Max(0, _resolutions.Count - 1);
        }

        private FullScreenMode GetSelectedScreenMode()
        {
            switch (_screenModeIndex)
            {
                case 0: return FullScreenMode.ExclusiveFullScreen;
                case 2: return FullScreenMode.Windowed;
                default: return FullScreenMode.FullScreenWindow;
            }
        }

        private string GetScreenModeLabel()
        {
            switch (_screenModeIndex)
            {
                case 0: return "Pantalla Completa";
                case 2: return "Modo Ventana";
                default: return "Sin Bordes";
            }
        }

        private void ApplyResolutionSettings(bool savePrefs = true)
        {
            if (_resolutions.Count == 0) InitResolutionOptions();
            var res = _resolutions[Mathf.Clamp(_selectedResIndex, 0, _resolutions.Count - 1)];
            FullScreenMode mode = GetSelectedScreenMode();
            Screen.SetResolution(res.Width, res.Height, mode);
            if (savePrefs)
            {
                PlayerPrefs.SetInt("Kereke_ResW", res.Width);
                PlayerPrefs.SetInt("Kereke_ResH", res.Height);
                PlayerPrefs.SetInt("Kereke_ScreenMode", _screenModeIndex);
                PlayerPrefs.Save();
            }
        }

        private void CachePlayerRefs()
        {
            if (_wm == null) _wm = FindAnyObjectByType<WeaponManager>();
            if (_fpc == null && _wm != null) _fpc = _wm.GetComponent<FirstPersonController>();
            if (_inputs == null && _wm != null) _inputs = _wm.GetComponent<StarterAssetsInputs>();
        }

        private void ApplyUserOptions()
        {
            CachePlayerRefs();
            TacticalAudioSettings.SetMasterVolume(_volume, true);
            TacticalAudioSettings.SaveAll();
            if (_fpc != null) _fpc.RotationSpeed = _sensitivity;
            if (_wm != null)
            {
                _wm.normalFOV = _fov;
                if (_wm.playerCamera != null) _wm.playerCamera.fieldOfView = _fov;
            }
            PlayerPrefs.SetFloat("Kereke_Sens", _sensitivity);
            PlayerPrefs.SetFloat("Kereke_FOV", _fov);
            TacticalUIHelper.SaveCrosshairPrefs();
        }

        private Coroutine _cursorLockCoroutine;

        public void NotifySteamLobbyMode()
        {
            _lobbyPlayMode = LobbyPlayMode.Steam;
            RefreshMainMenuStates();
        }

        public void SetScreen(MenuScreen screen)
        {
            _listeningAction = null;
            CurrentScreen = screen;
            CachePlayerRefs();

            bool isGameplay = (screen == MenuScreen.Playing);
            bool isMultiplayer = KerekeNetworkManager.Instance != null && KerekeNetworkManager.Instance.IsMultiplayer;
            bool freezeTime = !isMultiplayer && (screen == MenuScreen.MainMenu || screen == MenuScreen.Lobby || screen == MenuScreen.Paused || (screen == MenuScreen.Options && _optionsReturnScreen != MenuScreen.Playing));

            Time.timeScale = freezeTime ? 0f : 1f;
            WeaponManager.IsGameMenuBlockingInput = !isGameplay;
            if (_inputs != null)
            {
                _inputs.SetCursorState(isGameplay);
            }
            if (isGameplay)
            {
                UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
                if (_cursorLockCoroutine != null) StopCoroutine(_cursorLockCoroutine);
                _cursorLockCoroutine = StartCoroutine(ReapplyCursorLockRoutine());
            }
            else if (_cursorLockCoroutine != null)
            {
                StopCoroutine(_cursorLockCoroutine);
                _cursorLockCoroutine = null;
            }

            if (_canvas != null)
            {
                _canvas.enabled = !isGameplay;
                if (_menuBgPhotoImg != null)
                {
                    bool showPhotoBg = (screen == MenuScreen.MainMenu || screen == MenuScreen.Lobby ||
                        (screen == MenuScreen.Options && _optionsReturnScreen != MenuScreen.Playing));
                    _menuBgPhotoImg.gameObject.SetActive(showPhotoBg && _menuBgPhotoImg.sprite != null);
                }
                if (_backdropImg != null)
                {
                    bool hasPhotoBg = _menuBgPhotoImg != null && _menuBgPhotoImg.gameObject.activeSelf;
                    _backdropImg.color = (screen == MenuScreen.BuyMenu)
                        ? TacticalUIHelper.BackdropBuy
                        : (hasPhotoBg ? new Color(0.02f, 0.04f, 0.06f, 0.36f) : TacticalUIHelper.BackdropDark);
                }
                if (_mainPanel != null) _mainPanel.SetActive(screen == MenuScreen.MainMenu);
                if (_lobbyPanel != null) _lobbyPanel.SetActive(screen == MenuScreen.Lobby);
                if (_optionsPanel != null) _optionsPanel.SetActive(screen == MenuScreen.Options);
                if (_pausePanel != null) _pausePanel.SetActive(screen == MenuScreen.Paused);
                if (_buyPanel != null) _buyPanel.SetActive(screen == MenuScreen.BuyMenu);
            }

            if (screen == MenuScreen.MainMenu || screen == MenuScreen.Lobby)
            {
                EnsureNetworkEventsSubscribed();
                RefreshMainMenuStates();
            }
            else if (screen == MenuScreen.Options) RefreshOptionLabels();
            else if (screen == MenuScreen.BuyMenu) RefreshBuyMenuStates();
        }

        private System.Collections.IEnumerator ReapplyCursorLockRoutine()
        {
            // Reaplicar tras fin de frame y siguientes frames para anular el desbloqueo de Escape / clics UI en Editor
            for (int i = 0; i < 3; i++)
            {
                yield return new WaitForEndOfFrame();
                if (CurrentScreen != MenuScreen.Playing) yield break;
                if (Application.isFocused)
                {
                    if (_inputs != null) _inputs.SetCursorState(true);
                    else
                    {
                        Cursor.lockState = CursorLockMode.Locked;
                        Cursor.visible = false;
                    }
                }
            }
            _cursorLockCoroutine = null;
        }

        private void Update()
        {
            if (CurrentScreen == MenuScreen.Options && _listeningAction.HasValue)
            {
                if (Time.frameCount > _listenArmedFrame)
                {
                    if (KerekeInput.TryCapturePressedInput(out KeyBind captured, out bool cancelled))
                    {
                        KerekeInput.SetBinding(_listeningAction.Value, captured);
                        _listeningAction = null;
                        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
                        RefreshOptionLabels();
                    }
                    else if (cancelled)
                    {
                        _listeningAction = null;
                        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
                        RefreshOptionLabels();
                    }
                }
                return;
            }

            bool escPressed = false;
            bool buyPressed = KerekeInput.WasPressedThisFrame(GameAction.BuyMenu);
            bool undoPressed = false;
            int numKeyPressed = 0;

#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                escPressed = Keyboard.current.escapeKey.wasPressedThisFrame;
                undoPressed = Keyboard.current.zKey.wasPressedThisFrame || Keyboard.current.backspaceKey.wasPressedThisFrame;
                if (Keyboard.current.digit1Key.wasPressedThisFrame || Keyboard.current.numpad1Key.wasPressedThisFrame) numKeyPressed = 1;
                else if (Keyboard.current.digit2Key.wasPressedThisFrame || Keyboard.current.numpad2Key.wasPressedThisFrame) numKeyPressed = 2;
                else if (Keyboard.current.digit3Key.wasPressedThisFrame || Keyboard.current.numpad3Key.wasPressedThisFrame) numKeyPressed = 3;
                else if (Keyboard.current.digit4Key.wasPressedThisFrame || Keyboard.current.numpad4Key.wasPressedThisFrame) numKeyPressed = 4;
                else if (Keyboard.current.digit5Key.wasPressedThisFrame || Keyboard.current.numpad5Key.wasPressedThisFrame) numKeyPressed = 5;
                else if (Keyboard.current.digit6Key.wasPressedThisFrame || Keyboard.current.numpad6Key.wasPressedThisFrame) numKeyPressed = 6;
                else if (Keyboard.current.digit7Key.wasPressedThisFrame || Keyboard.current.numpad7Key.wasPressedThisFrame) numKeyPressed = 7;
                else if (Keyboard.current.digit8Key.wasPressedThisFrame || Keyboard.current.numpad8Key.wasPressedThisFrame) numKeyPressed = 8;
                else if (Keyboard.current.digit9Key.wasPressedThisFrame || Keyboard.current.numpad9Key.wasPressedThisFrame) numKeyPressed = 9;
                else if (Keyboard.current.digit0Key.wasPressedThisFrame || Keyboard.current.numpad0Key.wasPressedThisFrame) numKeyPressed = 10;
                else if (Keyboard.current.kKey.wasPressedThisFrame) numKeyPressed = 11;
            }
#else
            escPressed = Input.GetKeyDown(KeyCode.Escape);
            undoPressed = Input.GetKeyDown(KeyCode.Z) || Input.GetKeyDown(KeyCode.Backspace);
            for (int k = 1; k <= 9; k++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha0 + k) || Input.GetKeyDown(KeyCode.Keypad0 + k))
                {
                    numKeyPressed = k;
                    break;
                }
            }
            if (numKeyPressed == -1 && (Input.GetKeyDown(KeyCode.Alpha0) || Input.GetKeyDown(KeyCode.Keypad0)))
            {
                numKeyPressed = 10;
            }
            else if (numKeyPressed == -1 && Input.GetKeyDown(KeyCode.K))
            {
                numKeyPressed = 11;
            }
#endif

            var mm = MatchRoundManager.Instance;

            if (CurrentScreen == MenuScreen.Playing)
            {
                if (Application.isFocused && Cursor.lockState != CursorLockMode.Locked && !escPressed)
                {
                    if (_inputs != null) _inputs.SetCursorState(true);
                    else
                    {
                        Cursor.lockState = CursorLockMode.Locked;
                        Cursor.visible = false;
                    }
                }
                if (escPressed)
                {
                    SetScreen(MenuScreen.Paused);
                }
                else if (buyPressed && _wm != null && !_wm.IsDead)
                {
                    if (mm == null || mm.BuyWindowRemaining > 0f || mm.IsTutorialMode)
                    {
                        mm?.NotifyTutorialOpenedShop();
                        _buyFeedback = string.Empty;
                        SetScreen(MenuScreen.BuyMenu);
                    }
                    else
                    {
                        _buyFeedback = "El tiempo de compra ya terminó";
                        _buyFeedbackUntil = Time.time + 2f;
                    }
                }
            }
            else if (CurrentScreen == MenuScreen.BuyMenu)
            {
                if (escPressed || buyPressed || (_wm != null && _wm.IsDead) || (mm != null && mm.BuyWindowRemaining <= 0f))
                {
                    SetScreen(MenuScreen.Playing);
                    return;
                }

                if (undoPressed) TryRefundLastItem();
                else if (numKeyPressed > 0) TryBuyByHotkey(numKeyPressed);

                RefreshBuyMenuStates();
            }
            else if (CurrentScreen == MenuScreen.Paused)
            {
                if (escPressed) SetScreen(MenuScreen.Playing);
            }
            else if (CurrentScreen == MenuScreen.Lobby)
            {
                if (_lobbyPlayMode == LobbyPlayMode.Lan && Time.realtimeSinceStartup >= _nextLanUiRefreshTime)
                {
                    _nextLanUiRefreshTime = Time.realtimeSinceStartup + 0.75f;
                    RefreshMainMenuStates();
                }
                if (escPressed)
                {
                    if (_lanIpInput != null && _lanIpInput.isFocused)
                    {
                        _lanIpInput.DeactivateInputField();
                        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
                    }
                    else
                    {
                        SetScreen(MenuScreen.MainMenu);
                    }
                }
            }
            else if (CurrentScreen == MenuScreen.Options)
            {
                if (escPressed)
                {
                    if (_playerNameInput != null && _playerNameInput.isFocused)
                    {
                        _playerNameInput.DeactivateInputField();
                        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
                    }
                    else
                    {
                        SetScreen(_optionsReturnScreen);
                    }
                }
            }
        }

        public void TryBuyItem(int id)
        {
            CachePlayerRefs();
            if (_wm == null) return;

            bool ok = false;
            bool hadWeaponBefore = false;
            if (id == 1 || id == 7 || id == 9 || id == 10)
            {
                var w1 = _wm.weapons.Find(x => x.slotNumber == 1 && x.isPossessed);
                hadWeaponBefore = w1 != null;
                if (id == 1) ok = _wm.TryBuyM4A1();
                else if (id == 7) ok = _wm.TryBuyAKM();
                else if (id == 9) ok = _wm.TryBuyRemington870();
                else if (id == 10) ok = _wm.TryBuyL96A1();
            }
            else if (id == 2)
            {
                var w2 = _wm.weapons.Find(x => x.slotNumber == 2);
                hadWeaponBefore = w2 != null && w2.isPossessed;
                ok = _wm.TryBuyPistol();
            }
            else if (id == 3) ok = _wm.TryBuyArmor();
            else if (id == 12) ok = _wm.TryBuyArmorHelmet();
            else if (id == 13) ok = _wm.TryBuyDefuseKit();
            else if (id == 4) ok = _wm.TryBuyHE();
            else if (id == 5) ok = _wm.TryBuyFlash();
            else if (id == 6) ok = _wm.TryBuySmoke();

            if (ok)
            {
                _buyFeedback = hadWeaponBefore ? "Arma anterior al suelo" : string.Empty;
                _buyFeedbackUntil = Time.time + 2.0f;
                RefreshBuyMenuStates();
            }
            else
            {
                if (id == 3 && _wm.armor >= 99.5f)
                    _buyFeedback = "Ya tienes el chaleco al 100%";
                else if (id == 12 && _wm.armor >= 99.5f && _wm.hasHelmet)
                    _buyFeedback = "Ya tienes Chaleco + Casco al 100%";
                else if (id == 13 && _wm.playerTeam != PlayerTeam.CounterTerrorist)
                    _buyFeedback = "Solo disponible para Policía SWAT";
                else if (id == 13 && _wm.hasDefuseKit)
                    _buyFeedback = "Ya tienes Kit de Desactivación";
                else if (id == 4 && _wm.HasHEGrenade)
                    _buyFeedback = "Ya tienes Granada HE";
                else if (id == 4 && _wm.BoughtHEThisRound)
                    _buyFeedback = "Solo puedes comprar 1 Granada HE por ronda";
                else if (id == 5 && _wm.HasFlashGrenade)
                    _buyFeedback = "Ya tienes Granada Flash";
                else if (id == 5 && _wm.BoughtFlashThisRound)
                    _buyFeedback = "Solo puedes comprar 1 Granada Flash por ronda";
                else if (id == 6 && _wm.HasSmokeGrenade)
                    _buyFeedback = "Ya tienes Granada de Humo";
                else if (id == 6 && _wm.BoughtSmokeThisRound)
                    _buyFeedback = "Solo puedes comprar 1 Granada de Humo por ronda";
                else
                    _buyFeedback = "Dinero insuficiente";
                _buyFeedbackUntil = Time.time + 2f;
                RefreshBuyMenuStates();
            }
        }

        public void TryRefundItem(int id)
        {
            CachePlayerRefs();
            if (_wm == null) return;

            _wm.TryRefundItem(id, out string msg);
            _buyFeedback = msg;
            _buyFeedbackUntil = Time.time + 2.4f;
            RefreshBuyMenuStates();
        }

        public void TryRefundLastItem()
        {
            CachePlayerRefs();
            if (_wm == null) return;

            _wm.TryRefundLastPurchase(out string msg);
            _buyFeedback = msg;
            _buyFeedbackUntil = Time.time + 2.4f;
            RefreshBuyMenuStates();
        }

        public void StartConfiguredMatch()
        {
            RefreshAvailableMapsList();
            string chosenMap = _availableMaps[_selectedMapIndex];
            var net = KerekeNetworkManager.Instance;

            if (_lobbyPlayMode == LobbyPlayMode.Solo)
            {
                net?.ShutdownNetworkSession(false);
                SetScreen(MenuScreen.Playing);
                MatchRoundManager.Instance?.StartMatchFromMenu(
                    _selectedTeam,
                    _playersPerTeam,
                    _selectedDifficulty,
                    chosenMap);
                return;
            }

            if (net == null) return;
            if (net.IsClientOnly) return;

            if (net.IsHostSession)
            {
                net.PendingMapName = chosenMap;
                net.PendingPlayersPerTeam = _playersPerTeam;
                net.PendingDifficulty = _selectedDifficulty;
                net.HostStartNetworkMatch();
                return;
            }

            if (_lobbyPlayMode == LobbyPlayMode.Lan)
            {
                if (net.StartLanHost(chosenMap, _selectedTeam, _playersPerTeam, _selectedDifficulty))
                {
                    net.HostStartNetworkMatch();
                }
            }
            else if (_lobbyPlayMode == LobbyPlayMode.Steam)
            {
                StartSteamHostAndMatchAsync(chosenMap);
            }
        }

        private async void StartSteamHostAndMatchAsync(string chosenMap)
        {
            var net = KerekeNetworkManager.Instance;
            if (net == null) return;
            bool ok = await net.CreateSteamLobbyAndHostAsync(chosenMap, _selectedTeam, _playersPerTeam, _selectedDifficulty);
            if (ok && net.IsHostSession)
            {
                net.HostStartNetworkMatch();
            }
        }

        private void EnsureNetworkEventsSubscribed()
        {
            var net = KerekeNetworkManager.Instance;
            if (net == null) return;
            net.OnNetworkStateChanged -= RefreshMainMenuStates;
            net.OnNetworkStateChanged += RefreshMainMenuStates;
            if (net.LanDiscovery != null)
            {
                net.LanDiscovery.OnServersChanged -= RefreshMainMenuStates;
                net.LanDiscovery.OnServersChanged += RefreshMainMenuStates;
            }
        }

        private void SelectLobbyPlayMode(LobbyPlayMode mode)
        {
            _lobbyPlayMode = mode;
            EnsureNetworkEventsSubscribed();
            var net = KerekeNetworkManager.Instance;
            if (net != null)
            {
                if (mode == LobbyPlayMode.Solo && net.IsMultiplayer)
                {
                    net.ShutdownNetworkSession();
                }
                else if (mode == LobbyPlayMode.Lan && !net.IsHostSession && !net.IsClientOnly)
                {
                    net.LanDiscovery?.StartListening();
                }
                else if (mode == LobbyPlayMode.Steam)
                {
                    net.EnsureSteamInitialized();
                    if (!net.IsHostSession && !net.IsClientOnly)
                    {
                        _ = net.RefreshSteamLobbiesAsync();
                    }
                }
            }
            RefreshMainMenuStates();
        }

        private void BuildMenuUI()
        {
            _canvas = TacticalUIHelper.CreateOverlayCanvas(transform, "MenuCanvas", 50);

            Sprite menuBgSprite = LoadMenuBackgroundSprite();
            _menuBgPhotoImg = TacticalUIHelper.CreateImageRect(_canvas.transform, "MenuBackgroundPhoto", Color.white, menuBgSprite, false, false);
            _menuBgPhotoImg.rectTransform.anchorMin = Vector2.zero;
            _menuBgPhotoImg.rectTransform.anchorMax = Vector2.one;
            _menuBgPhotoImg.rectTransform.sizeDelta = Vector2.zero;
            _menuBgPhotoImg.preserveAspect = false;
            _menuBgPhotoImg.gameObject.SetActive(menuBgSprite != null);

            _backdropImg = TacticalUIHelper.CreateImageRect(_canvas.transform, "Backdrop", TacticalUIHelper.BackdropDark, null, true, false);
            _backdropImg.rectTransform.anchorMin = Vector2.zero;
            _backdropImg.rectTransform.anchorMax = Vector2.one;
            _backdropImg.rectTransform.sizeDelta = Vector2.zero;

            BuildMainMenuPanel(_canvas.transform);
            BuildLobbyPanel(_canvas.transform);
            BuildOptionsPanel(_canvas.transform);
            BuildPausePanel(_canvas.transform);
            BuildBuyMenuPanel(_canvas.transform);
        }

        private static Sprite LoadMenuBackgroundSprite()
        {
            var sp = Resources.Load<Sprite>("UI/MenuBackground");
            if (sp != null) return sp;
            var tex = Resources.Load<Texture2D>("UI/MenuBackground");
            if (tex != null)
            {
                return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            return null;
        }

        private void BuildMainMenuPanel(Transform root)
        {
            var card = TacticalUIHelper.CreatePanelCard(root, "MainMenuPanel", new Vector2(640f, 540f), TacticalUIHelper.PanelBg, TacticalUIHelper.PanelBorder, false);
            _mainPanel = card.gameObject;

            var header = TacticalUIHelper.CreateImageRect(card.transform, "Header", TacticalUIHelper.PanelHeaderBg, TacticalUIHelper.GetRoundedSprite(), false, true);
            header.rectTransform.anchorMin = new Vector2(0f, 1f);
            header.rectTransform.anchorMax = new Vector2(1f, 1f);
            header.rectTransform.pivot = new Vector2(0.5f, 1f);
            header.rectTransform.anchoredPosition = new Vector2(0f, -2f);
            header.rectTransform.sizeDelta = new Vector2(-4f, 126f);

            var title = TacticalUIHelper.CreateLabel(header.transform, "Title", "KEREKE", 50f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Center, true, false);
            title.characterSpacing = 6f;
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(0f, -16f);
            title.rectTransform.sizeDelta = new Vector2(0f, 56f);

            var sub = TacticalUIHelper.CreateLabel(header.transform, "Subtitle", "COMBATE TÁCTICO  •  TERRORISTAS VS SWAT", 18f, TacticalUIHelper.TextMuted, TextAlignmentOptions.Center, true, false);
            sub.characterSpacing = 3f;
            sub.rectTransform.anchorMin = new Vector2(0f, 1f);
            sub.rectTransform.anchorMax = new Vector2(1f, 1f);
            sub.rectTransform.pivot = new Vector2(0.5f, 1f);
            sub.rectTransform.anchoredPosition = new Vector2(0f, -80f);
            sub.rectTransform.sizeDelta = new Vector2(0f, 28f);

            var lobbyBtn = TacticalUIHelper.CreateButton(card.transform, "EnterLobbyBtn", "ENTRAR AL LOBBY", 25f,
                TacticalUIHelper.AccentGreen, TacticalUIHelper.AccentGreenHov, TacticalUIHelper.AccentGreenPrs, () => SetScreen(MenuScreen.Lobby), out _);
            PositionTopCenter(lobbyBtn.GetComponent<RectTransform>(), -158f, 440f, 64f);

            var tutorialBtn = TacticalUIHelper.CreateButton(card.transform, "TutorialBtn", "TUTORIAL", 22f,
                TacticalUIHelper.BtnActive, TacticalUIHelper.BtnActiveHov, TacticalUIHelper.BtnActivePrs, () =>
                {
                    MatchRoundManager.Instance?.StartTutorialMode();
                    SetScreen(MenuScreen.Playing);
                }, out _);
            PositionTopCenter(tutorialBtn.GetComponent<RectTransform>(), -238f, 440f, 56f);

            var optBtn = TacticalUIHelper.CreateButton(card.transform, "OptionsBtn", "OPCIONES Y MIRA", 21f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs, () =>
                {
                    _optionsReturnScreen = MenuScreen.MainMenu;
                    SetScreen(MenuScreen.Options);
                }, out _);
            PositionTopCenter(optBtn.GetComponent<RectTransform>(), -310f, 440f, 54f);

            var quitBtn = TacticalUIHelper.CreateButton(card.transform, "QuitBtn", "SALIR", 21f,
                new Color(0.36f, 0.14f, 0.14f, 1f), new Color(0.48f, 0.18f, 0.18f, 1f), new Color(0.26f, 0.10f, 0.10f, 1f), QuitGame, out _);
            PositionTopCenter(quitBtn.GetComponent<RectTransform>(), -382f, 440f, 52f);
        }

        private void BuildLobbyPanel(Transform root)
        {
            _lobbyRowsT.Clear();
            _lobbyRowsCT.Clear();

            var card = TacticalUIHelper.CreatePanelCard(root, "LobbyPanel", new Vector2(1360f, 780f), TacticalUIHelper.PanelBg, TacticalUIHelper.GoldAccent, false);
            _lobbyPanel = card.gameObject;

            var header = TacticalUIHelper.CreateImageRect(card.transform, "Header", TacticalUIHelper.PanelHeaderBg, TacticalUIHelper.GetRoundedSprite(), false, true);
            header.rectTransform.anchorMin = new Vector2(0f, 1f);
            header.rectTransform.anchorMax = new Vector2(1f, 1f);
            header.rectTransform.pivot = new Vector2(0.5f, 1f);
            header.rectTransform.anchoredPosition = new Vector2(0f, -2f);
            header.rectTransform.sizeDelta = new Vector2(-4f, 84f);

            var title = TacticalUIHelper.CreateLabel(header.transform, "Title", "SALA DE PARTIDA", 32f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Left, true, false);
            title.characterSpacing = 3f;
            PositionTopLeft(title.rectTransform, 30f, -12f, 580f, 40f);

            var sub = TacticalUIHelper.CreateLabel(header.transform, "Sub", "Juega solo contra bots, en red local o en línea por Steam", 15f, TacticalUIHelper.TextMuted, TextAlignmentOptions.Left, false, false);
            PositionTopLeft(sub.rectTransform, 30f, -52f, 740f, 24f);

            var badgePill = TacticalUIHelper.CreateImageRect(header.transform, "RulesPill", TacticalUIHelper.CardBg, TacticalUIHelper.GetRoundedSprite(), false, true);
            PositionTopLeft(badgePill.rectTransform, 880f, -16f, 446f, 50f);
            var badgeLbl = TacticalUIHelper.CreateLabel(badgePill.transform, "RulesTxt", "MR12  •  EMPATE 15  •  CAMBIO R6  •  COMPRA 15s", 16f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Center, true, false);
            StretchFill(badgeLbl.rectTransform);

            // Barra superior de Modo: Solo vs Bots | Local | Online Steam
            var modeBar = TacticalUIHelper.CreateImageRect(card.transform, "ModeBar", TacticalUIHelper.CardBg, TacticalUIHelper.GetRoundedSprite(), false, true);
            PositionTopLeft(modeBar.rectTransform, 28f, -94f, 1304f, 46f);

            _modeSoloBtn = TacticalUIHelper.CreateButton(modeBar.transform, "ModeSolo", "SOLO VS BOTS", 15f,
                TacticalUIHelper.BtnActive, TacticalUIHelper.BtnActiveHov, TacticalUIHelper.BtnActivePrs,
                () => SelectLobbyPlayMode(LobbyPlayMode.Solo), out _);
            PositionTopLeft(_modeSoloBtn.GetComponent<RectTransform>(), 8f, -5f, 180f, 36f);

            _modeLanBtn = TacticalUIHelper.CreateButton(modeBar.transform, "ModeLan", "LOCAL", 15f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs,
                () => SelectLobbyPlayMode(LobbyPlayMode.Lan), out _);
            PositionTopLeft(_modeLanBtn.GetComponent<RectTransform>(), 196f, -5f, 180f, 36f);

            _modeSteamBtn = TacticalUIHelper.CreateButton(modeBar.transform, "ModeSteam", "STEAM", 15f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs,
                () => SelectLobbyPlayMode(LobbyPlayMode.Steam), out _);
            PositionTopLeft(_modeSteamBtn.GetComponent<RectTransform>(), 384f, -5f, 196f, 36f);

            _netStatusLbl = TacticalUIHelper.CreateLabel(modeBar.transform, "NetStatus", "Modo un jugador", 15f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Right, true, false);
            PositionTopLeft(_netStatusLbl.rectTransform, 596f, -8f, 540f, 30f);

            _netLeaveBtn = TacticalUIHelper.CreateButton(modeBar.transform, "LeaveNetBtn", "SALIR DE SALA", 13f,
                new Color(0.45f, 0.14f, 0.14f, 1f), new Color(0.58f, 0.18f, 0.18f, 1f), new Color(0.32f, 0.10f, 0.10f, 1f),
                () => { KerekeNetworkManager.Instance?.ShutdownNetworkSession(); RefreshMainMenuStates(); }, out _);
            PositionTopLeft(_netLeaveBtn.GetComponent<RectTransform>(), 1148f, -5f, 148f, 36f);
            _netLeaveBtn.gameObject.SetActive(false);

            // Barra de acciones rápidas LAN
            var lanRow = TacticalUIHelper.CreateImageRect(card.transform, "LanControlsRow", TacticalUIHelper.PanelHeaderBg, TacticalUIHelper.GetRoundedSprite(), false, true);
            _lanControlsRow = lanRow.gameObject;
            PositionTopLeft(lanRow.rectTransform, 28f, -146f, 1304f, 46f);

            var lanHostBtn = TacticalUIHelper.CreateButton(lanRow.transform, "LanHostBtn", "CREAR SALA LAN", 15f,
                TacticalUIHelper.AccentGreen, TacticalUIHelper.AccentGreenHov, TacticalUIHelper.AccentGreenPrs, () =>
                {
                    RefreshAvailableMapsList();
                    KerekeNetworkManager.Instance?.StartLanHost(_availableMaps[_selectedMapIndex], _selectedTeam, _playersPerTeam, _selectedDifficulty);
                }, out _);
            PositionTopLeft(lanHostBtn.GetComponent<RectTransform>(), 8f, -5f, 210f, 36f);

            var ipBoxImg = TacticalUIHelper.CreateImageRect(lanRow.transform, "LanIpBox", TacticalUIHelper.CardBg, TacticalUIHelper.GetRoundedSprite(), false, true);
            PositionTopLeft(ipBoxImg.rectTransform, 234f, -5f, 260f, 36f);
            var ipArea = TacticalUIHelper.CreateRect(ipBoxImg.transform, "Area", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            ipArea.offsetMin = new Vector2(10f, 3f);
            ipArea.offsetMax = new Vector2(-10f, -3f);
            ipArea.gameObject.AddComponent<RectMask2D>();
            var ipPh = TacticalUIHelper.CreateLabel(ipArea, "PH", "Ingresa la IP", 15f, TacticalUIHelper.TextMuted, TextAlignmentOptions.Left, false, false);
            StretchFill(ipPh.rectTransform);
            var ipTxt = TacticalUIHelper.CreateLabel(ipArea, "Txt", "127.0.0.1", 16f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Left, true, false);
            ipTxt.textWrappingMode = TextWrappingModes.NoWrap;
            StretchFill(ipTxt.rectTransform);
            _lanIpInput = ipBoxImg.gameObject.AddComponent<TMP_InputField>();
            _lanIpInput.targetGraphic = ipBoxImg;
            _lanIpInput.textViewport = ipArea;
            _lanIpInput.textComponent = ipTxt;
            _lanIpInput.placeholder = ipPh;
            _lanIpInput.fontAsset = TacticalUIHelper.GetUIFont();
            _lanIpInput.pointSize = 16f;
            _lanIpInput.characterLimit = 32;
            _lanIpInput.lineType = TMP_InputField.LineType.SingleLine;
            _lanIpInput.SetTextWithoutNotify("127.0.0.1");

            var lanJoinIpBtn = TacticalUIHelper.CreateButton(lanRow.transform, "LanJoinIpBtn", "UNIRSE POR IP", 15f,
                TacticalUIHelper.BtnActive, TacticalUIHelper.BtnActiveHov, TacticalUIHelper.BtnActivePrs, () =>
                {
                    string ip = _lanIpInput != null ? _lanIpInput.text : "127.0.0.1";
                    KerekeNetworkManager.Instance?.JoinLanMatch(ip);
                }, out _);
            PositionTopLeft(lanJoinIpBtn.GetComponent<RectTransform>(), 504f, -5f, 180f, 36f);

            var lanScanBtn = TacticalUIHelper.CreateButton(lanRow.transform, "LanScanBtn", "BUSCAR SALAS LAN", 15f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs, () =>
                {
                    KerekeNetworkManager.Instance?.LanDiscovery?.StartListening();
                    RefreshMainMenuStates();
                }, out _);
            PositionTopLeft(lanScanBtn.GetComponent<RectTransform>(), 696f, -5f, 200f, 36f);

            var lanHintLbl = TacticalUIHelper.CreateLabel(lanRow.transform, "LanHint", "1) Crea sala o únete  •  2) Pulsa INICIAR PARTIDA", 13f, TacticalUIHelper.TextMuted, TextAlignmentOptions.Right, false, false);
            PositionTopLeft(lanHintLbl.rectTransform, 908f, -10f, 384f, 26f);

            // Barra de acciones rápidas STEAM
            var steamRow = TacticalUIHelper.CreateImageRect(card.transform, "SteamControlsRow", TacticalUIHelper.PanelHeaderBg, TacticalUIHelper.GetRoundedSprite(), false, true);
            _steamControlsRow = steamRow.gameObject;
            PositionTopLeft(steamRow.rectTransform, 28f, -146f, 1304f, 46f);

            var steamHostBtn = TacticalUIHelper.CreateButton(steamRow.transform, "SteamHostBtn", "CREAR SALA STEAM", 15f,
                TacticalUIHelper.AccentGreen, TacticalUIHelper.AccentGreenHov, TacticalUIHelper.AccentGreenPrs, () =>
                {
                    RefreshAvailableMapsList();
                    _ = KerekeNetworkManager.Instance?.CreateSteamLobbyAndHostAsync(_availableMaps[_selectedMapIndex], _selectedTeam, _playersPerTeam, _selectedDifficulty);
                }, out _);
            PositionTopLeft(steamHostBtn.GetComponent<RectTransform>(), 8f, -5f, 220f, 36f);

            _steamInviteBtn = TacticalUIHelper.CreateButton(steamRow.transform, "SteamInviteBtn", "INVITAR POR STEAM", 15f,
                TacticalUIHelper.BtnActive, TacticalUIHelper.BtnActiveHov, TacticalUIHelper.BtnActivePrs, () =>
                {
                    RefreshAvailableMapsList();
                    _ = KerekeNetworkManager.Instance?.OpenSteamInviteOverlayOrCreateAsync(_availableMaps[_selectedMapIndex], _selectedTeam, _playersPerTeam, _selectedDifficulty);
                }, out _);
            PositionTopLeft(_steamInviteBtn.GetComponent<RectTransform>(), 240f, -5f, 250f, 36f);

            var steamFindBtn = TacticalUIHelper.CreateButton(steamRow.transform, "SteamFindBtn", "BUSCAR SALAS STEAM", 15f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs, () =>
                {
                    _ = KerekeNetworkManager.Instance?.RefreshSteamLobbiesAsync();
                }, out _);
            PositionTopLeft(steamFindBtn.GetComponent<RectTransform>(), 502f, -5f, 230f, 36f);

            var steamHintLbl = TacticalUIHelper.CreateLabel(steamRow.transform, "SteamHint", "Con Steam abierto: Crea sala, invita amigos y pulsa INICIAR PARTIDA", 13f, TacticalUIHelper.TextMuted, TextAlignmentOptions.Right, false, false);
            PositionTopLeft(steamHintLbl.rectTransform, 742f, -10f, 550f, 26f);

            // Columna izquierda: Configuración de partida
            var cfgBox = TacticalUIHelper.CreateImageRect(card.transform, "SetupCard", TacticalUIHelper.CardBg, TacticalUIHelper.GetRoundedSprite(), false, true);
            PositionTopLeft(cfgBox.rectTransform, 28f, -200f, 536f, 498f);

            var cfgTitle = TacticalUIHelper.CreateLabel(cfgBox.transform, "CfgHdr", "CONFIGURACIÓN DE PARTIDA", 20f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Left, true, false);
            PositionTopLeft(cfgTitle.rectTransform, 24f, -14f, 460f, 28f);

            float y = -54f;
            float step = 72f;

            AddRowLabel(cfgBox.transform, "Mapa:", 24f, y);
            _lobbyMapBtn = TacticalUIHelper.CreateButton(cfgBox.transform, "LobbyMapBtn", _availableMaps[_selectedMapIndex], 18f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs, () =>
                {
                    RefreshAvailableMapsList();
                    _selectedMapIndex = (_selectedMapIndex + 1) % Mathf.Max(1, _availableMaps.Count);
                    KerekeNetworkManager.Instance?.UpdateHostLobbyMetadata(_availableMaps[_selectedMapIndex], _playersPerTeam, _selectedDifficulty);
                    RefreshMainMenuStates();
                }, out _mapBtnLbl);
            PositionTopLeft(_lobbyMapBtn.GetComponent<RectTransform>(), 200f, y, 312f, 44f);
            y -= step;

            AddRowLabel(cfgBox.transform, "Tu Bando:", 24f, y);
            _teamTBtn = TacticalUIHelper.CreateButton(cfgBox.transform, "TeamTBtn", "TERRORISTA", 17f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs, () =>
                {
                    _selectedTeam = PlayerTeam.Terrorist;
                    NetworkPlayerAvatar.LocalAvatar?.RequestSetTeamRpc((int)_selectedTeam);
                    RefreshMainMenuStates();
                }, out _teamTLbl);
            PositionTopLeft(_teamTBtn.GetComponent<RectTransform>(), 200f, y, 150f, 44f);

            _teamCTBtn = TacticalUIHelper.CreateButton(cfgBox.transform, "TeamCTBtn", "POLICÍA", 17f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs, () =>
                {
                    _selectedTeam = PlayerTeam.CounterTerrorist;
                    NetworkPlayerAvatar.LocalAvatar?.RequestSetTeamRpc((int)_selectedTeam);
                    RefreshMainMenuStates();
                }, out _teamCTLbl);
            PositionTopLeft(_teamCTBtn.GetComponent<RectTransform>(), 362f, y, 150f, 44f);
            y -= step;

            AddRowLabel(cfgBox.transform, "Jugadores:", 24f, y);
            _lobbyMinusBtn = TacticalUIHelper.CreateButton(cfgBox.transform, "MinusBtn", "-", 26f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs, () =>
                {
                    _playersPerTeam = Mathf.Max(1, _playersPerTeam - 1);
                    KerekeNetworkManager.Instance?.UpdateHostLobbyMetadata(_availableMaps[_selectedMapIndex], _playersPerTeam, _selectedDifficulty);
                    RefreshMainMenuStates();
                }, out _);
            PositionTopLeft(_lobbyMinusBtn.GetComponent<RectTransform>(), 200f, y, 56f, 44f);

            var countBg = TacticalUIHelper.CreateImageRect(cfgBox.transform, "CountBg", TacticalUIHelper.PanelHeaderBg, TacticalUIHelper.GetRoundedSprite(), false, true);
            PositionTopLeft(countBg.rectTransform, 266f, y, 180f, 44f);
            _countLbl = TacticalUIHelper.CreateLabel(countBg.transform, "CountText", "3 vs 3", 23f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Center, true, false);
            StretchFill(_countLbl.rectTransform);

            _lobbyPlusBtn = TacticalUIHelper.CreateButton(cfgBox.transform, "PlusBtn", "+", 26f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs, () =>
                {
                    _playersPerTeam = Mathf.Min(12, _playersPerTeam + 1);
                    KerekeNetworkManager.Instance?.UpdateHostLobbyMetadata(_availableMaps[_selectedMapIndex], _playersPerTeam, _selectedDifficulty);
                    RefreshMainMenuStates();
                }, out _);
            PositionTopLeft(_lobbyPlusBtn.GetComponent<RectTransform>(), 456f, y, 56f, 44f);
            y -= step;

            AddRowLabel(cfgBox.transform, "Dificultad:", 24f, y);
            float dw = 98f;
            _diffEasyBtn = TacticalUIHelper.CreateButton(cfgBox.transform, "DiffEasy", "Fácil", 17f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs, () =>
                {
                    _selectedDifficulty = BotDifficulty.Facil;
                    KerekeNetworkManager.Instance?.UpdateHostLobbyMetadata(_availableMaps[_selectedMapIndex], _playersPerTeam, _selectedDifficulty);
                    RefreshMainMenuStates();
                }, out _);
            PositionTopLeft(_diffEasyBtn.GetComponent<RectTransform>(), 200f, y, dw, 44f);

            _diffNormalBtn = TacticalUIHelper.CreateButton(cfgBox.transform, "DiffNormal", "Normal", 17f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs, () =>
                {
                    _selectedDifficulty = BotDifficulty.Normal;
                    KerekeNetworkManager.Instance?.UpdateHostLobbyMetadata(_availableMaps[_selectedMapIndex], _playersPerTeam, _selectedDifficulty);
                    RefreshMainMenuStates();
                }, out _);
            PositionTopLeft(_diffNormalBtn.GetComponent<RectTransform>(), 307f, y, dw, 44f);

            _diffHardBtn = TacticalUIHelper.CreateButton(cfgBox.transform, "DiffHard", "Difícil", 17f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs, () =>
                {
                    _selectedDifficulty = BotDifficulty.Dificil;
                    KerekeNetworkManager.Instance?.UpdateHostLobbyMetadata(_availableMaps[_selectedMapIndex], _playersPerTeam, _selectedDifficulty);
                    RefreshMainMenuStates();
                }, out _);
            PositionTopLeft(_diffHardBtn.GetComponent<RectTransform>(), 414f, y, dw, 44f);

            // Panel inferior izquierdo: Resumen del mapa (Solo/Conectado) o Salas detectadas (LAN/Steam)
            var mapInfoCard = TacticalUIHelper.CreateImageRect(cfgBox.transform, "MapSummary", TacticalUIHelper.PanelHeaderBg, TacticalUIHelper.GetRoundedSprite(), false, true);
            PositionTopLeft(mapInfoCard.rectTransform, 24f, -342f, 488f, 142f);
            _lobbyMapInfoLbl = TacticalUIHelper.CreateLabel(mapInfoCard.transform, "MapInfoTxt", "", 15f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.TopLeft, false, false);
            StretchFill(_lobbyMapInfoLbl.rectTransform);
            _lobbyMapInfoLbl.rectTransform.offsetMin = new Vector2(16f, 12f);
            _lobbyMapInfoLbl.rectTransform.offsetMax = new Vector2(-16f, -12f);

            var roomsContainer = TacticalUIHelper.CreateRect(mapInfoCard.transform, "NetRoomsBox", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _netRoomsBox = roomsContainer.gameObject;
            var roomsHdr = TacticalUIHelper.CreateLabel(roomsContainer, "RoomsHdr", "SALAS DISPONIBLES:", 13f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Left, true, false);
            PositionTopLeft(roomsHdr.rectTransform, 14f, -8f, 460f, 20f);
            for (int r = 0; r < 3; r++)
            {
                int rIdx = r;
                var rb = TacticalUIHelper.CreateButton(roomsContainer, $"NetRoomBtn_{r}", "", 14f,
                    TacticalUIHelper.CardBg, TacticalUIHelper.BtnActiveHov, TacticalUIHelper.BtnActivePrs,
                    () => JoinDiscoveredRoomByIndex(rIdx), out _netRoomLbls[r]);
                PositionTopLeft(rb.GetComponent<RectTransform>(), 14f, -34f - r * 38f, 460f, 34f);
                _netRoomBtns[r] = rb;
            }
            _netRoomsBox.SetActive(false);

            // Columna derecha: Alineación en vivo T vs CT (hasta 12v12)
            var rosterCard = TacticalUIHelper.CreateImageRect(card.transform, "RosterCard", TacticalUIHelper.CardBg, TacticalUIHelper.GetRoundedSprite(), false, true);
            PositionTopLeft(rosterCard.rectTransform, 588f, -200f, 744f, 498f);

            var rTitle = TacticalUIHelper.CreateLabel(rosterCard.transform, "RosterHdr", "EQUIPOS EN SALA", 20f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Left, true, false);
            PositionTopLeft(rTitle.rectTransform, 22f, -16f, 360f, 30f);

            var swapBtn = TacticalUIHelper.CreateButton(rosterCard.transform, "SwapTeamBtn", "CAMBIAR DE BANDO", 15f,
                TacticalUIHelper.BtnActive, TacticalUIHelper.BtnActiveHov, TacticalUIHelper.BtnActivePrs, () =>
                {
                    _selectedTeam = _selectedTeam == PlayerTeam.Terrorist ? PlayerTeam.CounterTerrorist : PlayerTeam.Terrorist;
                    NetworkPlayerAvatar.LocalAvatar?.RequestSetTeamRpc((int)_selectedTeam);
                    RefreshMainMenuStates();
                }, out _);
            PositionTopLeft(swapBtn.GetComponent<RectTransform>(), 506f, -12f, 214f, 36f);

            BuildLobbyTeamColumn(rosterCard.transform, "TERRORISTAS", TacticalUIHelper.TeamTColor, 22f, _lobbyRowsT);
            BuildLobbyTeamColumn(rosterCard.transform, "POLICÍAS SWAT", TacticalUIHelper.TeamCTColor, 384f, _lobbyRowsCT);

            // Botonera inferior
            var backMainBtn = TacticalUIHelper.CreateButton(card.transform, "BackMainBtn", "MENÚ PRINCIPAL", 19f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs, () => SetScreen(MenuScreen.MainMenu), out _);
            PositionTopLeft(backMainBtn.GetComponent<RectTransform>(), 28f, -710f, 260f, 54f);

            var lobbyOptBtn = TacticalUIHelper.CreateButton(card.transform, "LobbyOptBtn", "OPCIONES Y MIRA", 19f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs, () =>
                {
                    _optionsReturnScreen = MenuScreen.Lobby;
                    SetScreen(MenuScreen.Options);
                }, out _);
            PositionTopLeft(lobbyOptBtn.GetComponent<RectTransform>(), 310f, -710f, 280f, 54f);

            _startMatchBtn = TacticalUIHelper.CreateButton(card.transform, "StartMatchBtn", "INICIAR PARTIDA", 24f,
                TacticalUIHelper.AccentGreen, TacticalUIHelper.AccentGreenHov, TacticalUIHelper.AccentGreenPrs, StartConfiguredMatch, out _startMatchLbl);
            PositionTopLeft(_startMatchBtn.GetComponent<RectTransform>(), 860f, -708f, 472f, 56f);

            RefreshMainMenuStates();
        }

        private void JoinDiscoveredRoomByIndex(int index)
        {
            var net = KerekeNetworkManager.Instance;
            if (net == null) return;
            if (_lobbyPlayMode == LobbyPlayMode.Lan)
            {
                var list = net.LanDiscovery.DiscoveredServers;
                if (index >= 0 && index < list.Count)
                {
                    net.JoinLanMatch(list[index].IpAddress, list[index].Port);
                }
            }
            else if (_lobbyPlayMode == LobbyPlayMode.Steam)
            {
                if (index >= 0 && index < net.FoundSteamLobbies.Count)
                {
                    _ = net.JoinSteamLobbyAsync(net.FoundSteamLobbies[index].Lobby);
                }
            }
        }

        private static void BuildLobbyTeamColumn(Transform parent, string title, Color col, float x, List<TextMeshProUGUI> targetRows)
        {
            var hdr = TacticalUIHelper.CreateLabel(parent, "Col_" + title, title, 15f, col, TextAlignmentOptions.Left, true, false);
            PositionTopLeft(hdr.rectTransform, x, -58f, 340f, 24f);

            for (int i = 0; i < 12; i++)
            {
                var rowBg = TacticalUIHelper.CreateImageRect(parent, $"Slot_{title}_{i}", new Color(0.06f, 0.08f, 0.11f, 0.90f), TacticalUIHelper.GetRoundedSprite(), false, true);
                PositionTopLeft(rowBg.rectTransform, x, -86f - i * 33f, 338f, 29f);
                var lbl = TacticalUIHelper.CreateLabel(rowBg.transform, "Lbl", "", 15f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Left, true, false);
                lbl.textWrappingMode = TextWrappingModes.NoWrap;
                lbl.overflowMode = TextOverflowModes.Truncate;
                StretchFill(lbl.rectTransform);
                lbl.rectTransform.offsetMin = new Vector2(12f, 0f);
                lbl.rectTransform.offsetMax = new Vector2(-12f, 0f);
                targetRows.Add(lbl);
            }
        }

        private void BuildOptionsPanel(Transform root)
        {
            _chColorBtns.Clear();
            _rebindWidgets.Clear();
            var card = TacticalUIHelper.CreatePanelCard(root, "OptionsPanel", new Vector2(940f, 890f), TacticalUIHelper.PanelBg, TacticalUIHelper.GoldAccent, false);
            _optionsPanel = card.gameObject;

            var header = TacticalUIHelper.CreateImageRect(card.transform, "Header", TacticalUIHelper.PanelHeaderBg, TacticalUIHelper.GetRoundedSprite(), false, true);
            header.rectTransform.anchorMin = new Vector2(0f, 1f);
            header.rectTransform.anchorMax = new Vector2(1f, 1f);
            header.rectTransform.pivot = new Vector2(0.5f, 1f);
            header.rectTransform.anchoredPosition = new Vector2(0f, -2f);
            header.rectTransform.sizeDelta = new Vector2(-4f, 80f);

            var title = TacticalUIHelper.CreateLabel(header.transform, "Title", "OPCIONES", 34f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Center, true, false);
            title.characterSpacing = 4f;
            StretchFill(title.rectTransform);

            // Pestañas superiores: General | Mira | Controles
            _optTabBtns = new UnityEngine.UI.Button[3];
            _optTabPages = new GameObject[3];
            string[] tabTitles = { "GENERAL", "MIRA", "CONTROLES" };
            for (int i = 0; i < 3; i++)
            {
                int cap = i;
                var tb = TacticalUIHelper.CreateButton(card.transform, $"OptTab_{i}", tabTitles[i], 17f,
                    TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs, () => SelectOptionsTab(cap), out _);
                PositionTopLeft(tb.GetComponent<RectTransform>(), 34f + i * 296f, -96f, 280f, 42f);
                _optTabBtns[i] = tb;
            }

            // Tab 0: General
            var genPage = TacticalUIHelper.CreateRect(card.transform, "Page_General", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -152f), new Vector2(0f, 640f));
            _optTabPages[0] = genPage.gameObject;
            BuildPlayerNameRow(genPage, -10f, 840f);
            float y = -102f;
            BuildSliderRow(genPage, "Sensibilidad del ratón", y, 0.2f, 4.0f, _sensitivity,
                v => { _sensitivity = v; ApplyUserOptions(); RefreshOptionLabels(); }, out _sensSlider, out _sensValLbl, 840f);
            y -= 76f;
            BuildSliderRow(genPage, "Volumen general", y, 0f, 1f, _volume,
                v => { _volume = v; ApplyUserOptions(); RefreshOptionLabels(); }, out _volSlider, out _volValLbl, 840f);
            y -= 76f;
            BuildSliderRow(genPage, "Volumen de disparos", y, 0f, 1f, TacticalAudioSettings.ShotsVolume,
                v => { TacticalAudioSettings.SetShotsVolume(v, true); TacticalAudioSettings.SaveAll(); RefreshOptionLabels(); }, out _shotsVolSlider, out _shotsVolValLbl, 402f, 40f);
            BuildSliderRow(genPage, "Volumen de pasos", y, 0f, 1f, TacticalAudioSettings.StepsVolume,
                v => { TacticalAudioSettings.SetStepsVolume(v, true); TacticalAudioSettings.SaveAll(); RefreshOptionLabels(); }, out _stepsVolSlider, out _stepsVolValLbl, 402f, 478f);
            y -= 76f;
            BuildSliderRow(genPage, "Campo de visión", y, 60f, 100f, _fov,
                v => { _fov = v; ApplyUserOptions(); RefreshOptionLabels(); }, out _fovSlider, out _fovValLbl, 840f);
            BuildResolutionRow(genPage, -414f, 840f);
            BuildGraphicsQualityRow(genPage, -514f, 840f);

            // Tab 1: Mira (Crosshair) + Vista previa en vivo
            var chPage = TacticalUIHelper.CreateRect(card.transform, "Page_Crosshair", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -152f), new Vector2(0f, 640f));
            _optTabPages[1] = chPage.gameObject;

            var colorCap = TacticalUIHelper.CreateLabel(chPage, "CHColorCap", "Color de mira:", 20f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Left, true, false);
            PositionTopLeft(colorCap.rectTransform, 40f, -14f, 220f, 32f);
            for (int c = 0; c < TacticalUIHelper.CrosshairPalette.Length; c++)
            {
                int capColor = c;
                Color pal = TacticalUIHelper.CrosshairPalette[c];
                var cBtn = TacticalUIHelper.CreateButton(chPage, $"CHCol_{c}", TacticalUIHelper.CrosshairColorNames[c], 15f,
                    new Color(pal.r * 0.42f, pal.g * 0.42f, pal.b * 0.42f, 1f),
                    new Color(pal.r * 0.62f, pal.g * 0.62f, pal.b * 0.62f, 1f),
                    TacticalUIHelper.BtnNeutralPrs, () =>
                    {
                        TacticalUIHelper.CrosshairColorIndex = capColor;
                        TacticalUIHelper.SaveCrosshairPrefs();
                        RefreshOptionLabels();
                    }, out _);
                PositionTopLeft(cBtn.GetComponent<RectTransform>(), 40f + c * 102f, -50f, 94f, 38f);
                _chColorBtns.Add(cBtn);
            }

            BuildSliderRow(chPage, "Longitud de líneas", -104f, 4f, 22f, TacticalUIHelper.CrosshairLength,
                v => { TacticalUIHelper.CrosshairLength = Mathf.Round(v); TacticalUIHelper.SaveCrosshairPrefs(); RefreshOptionLabels(); }, out _chLenSlider, out _chLenValLbl, 504f);
            BuildSliderRow(chPage, "Grosor de líneas", -186f, 2f, 6f, TacticalUIHelper.CrosshairThickness,
                v => { TacticalUIHelper.CrosshairThickness = Mathf.Round(v * 2f) * 0.5f; TacticalUIHelper.SaveCrosshairPrefs(); RefreshOptionLabels(); }, out _chThickSlider, out _chThickValLbl, 504f);
            BuildSliderRow(chPage, "Apertura central", -268f, 2f, 14f, TacticalUIHelper.CrosshairGap,
                v => { TacticalUIHelper.CrosshairGap = Mathf.Round(v); TacticalUIHelper.SaveCrosshairPrefs(); RefreshOptionLabels(); }, out _chGapSlider, out _chGapValLbl, 504f);

            _chDotBtn = TacticalUIHelper.CreateButton(chPage, "CHDotBtn", "Punto central: NO", 16f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs, () =>
                {
                    TacticalUIHelper.CrosshairCenterDot = !TacticalUIHelper.CrosshairCenterDot;
                    TacticalUIHelper.SaveCrosshairPrefs();
                    RefreshOptionLabels();
                }, out _chDotBtnLbl);
            PositionTopLeft(_chDotBtn.GetComponent<RectTransform>(), 40f, -354f, 240f, 44f);

            _chDynBtn = TacticalUIHelper.CreateButton(chPage, "CHDynBtn", "Dinámica: SÍ", 16f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs, () =>
                {
                    TacticalUIHelper.CrosshairDynamic = !TacticalUIHelper.CrosshairDynamic;
                    TacticalUIHelper.SaveCrosshairPrefs();
                    RefreshOptionLabels();
                }, out _chDynBtnLbl);
            PositionTopLeft(_chDynBtn.GetComponent<RectTransform>(), 296f, -354f, 248f, 44f);

            // Caja de vista previa de mira en vivo
            var prevBox = TacticalUIHelper.CreateImageRect(chPage, "CrosshairPreviewBox", new Color(0.14f, 0.17f, 0.21f, 1f), TacticalUIHelper.GetRoundedSprite(), false, true);
            PositionTopLeft(prevBox.rectTransform, 606f, -48f, 290f, 290f);
            var prevTitle = TacticalUIHelper.CreateLabel(prevBox.transform, "PrevLbl", "VISTA PREVIA", 14f, TacticalUIHelper.TextMuted, TextAlignmentOptions.Center, true, false);
            prevTitle.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            prevTitle.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            prevTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            prevTitle.rectTransform.anchoredPosition = new Vector2(0f, -12f);
            prevTitle.rectTransform.sizeDelta = new Vector2(240f, 24f);
            _chPrevLeft = CreatePreviewTick(prevBox.transform, "PrevL");
            _chPrevRight = CreatePreviewTick(prevBox.transform, "PrevR");
            _chPrevTop = CreatePreviewTick(prevBox.transform, "PrevT");
            _chPrevBot = CreatePreviewTick(prevBox.transform, "PrevB");
            _chPrevDot = CreatePreviewTick(prevBox.transform, "PrevDot");

            // Tab 2: Controles interactivos reconfigurables
            var ctrlPage = TacticalUIHelper.CreateRect(card.transform, "Page_Controls", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -152f), new Vector2(0f, 640f));
            _optTabPages[2] = ctrlPage.gameObject;
            BuildControlsGuidePage(ctrlPage);

            var backBtn = TacticalUIHelper.CreateButton(card.transform, "BackBtn", "VOLVER [Esc]", 22f,
                TacticalUIHelper.AccentGreen, TacticalUIHelper.AccentGreenHov, TacticalUIHelper.AccentGreenPrs, () => SetScreen(_optionsReturnScreen), out _);
            PositionTopCenter(backBtn.GetComponent<RectTransform>(), -814f, 340f, 54f);

            SelectOptionsTab(0);
            RefreshOptionLabels();
        }

        private static RectTransform CreatePreviewTick(Transform parent, string name)
        {
            var img = TacticalUIHelper.CreateImageRect(parent, name, TacticalUIHelper.HudGreen, null, false, false);
            var outline = img.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.92f);
            outline.effectDistance = new Vector2(1f, -1f);
            return img.rectTransform;
        }

        private void BuildControlsGuidePage(Transform parent)
        {
            KerekeInput.EnsureLoaded();
            var defs = KerekeInput.AllActions;
            for (int i = 0; i < defs.Length; i++)
            {
                var def = defs[i];
                int col = i / 11;
                int row = i % 11;
                float x = col == 0 ? 34f : 482f;
                float topY = -8f - row * 43f;

                var rowCard = TacticalUIHelper.CreateImageRect(parent, $"CtrlRow_{i}", TacticalUIHelper.CardBg, TacticalUIHelper.GetRoundedSprite(), false, true);
                PositionTopLeft(rowCard.rectTransform, x, topY, 424f, 38f);

                var aLbl = TacticalUIHelper.CreateLabel(rowCard.transform, "A", def.Label, 15f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Left, false, false);
                aLbl.textWrappingMode = TextWrappingModes.NoWrap;
                aLbl.overflowMode = TextOverflowModes.Truncate;
                PositionTopLeft(aLbl.rectTransform, 14f, -3f, 240f, 32f);

                GameAction capturedAct = def.Action;
                var bindBtn = TacticalUIHelper.CreateButton(rowCard.transform, $"BindBtn_{def.Action}", KerekeInput.GetLabel(def.Action), 14f,
                    TacticalUIHelper.PanelHeaderBg, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnActivePrs, () =>
                    {
                        _listeningAction = capturedAct;
                        _listenArmedFrame = Time.frameCount;
                        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
                        RefreshOptionLabels();
                    }, out var bindLbl);
                PositionTopLeft(bindBtn.GetComponent<RectTransform>(), 262f, -4f, 152f, 30f);
                _rebindWidgets[capturedAct] = (bindBtn, bindLbl);
            }

            // Botón restaurar por defecto al pie de la segunda columna
            var resetBtn = TacticalUIHelper.CreateButton(parent, "ResetBindsBtn", "RESTAURAR PREDETERMINADOS", 15f,
                new Color(0.36f, 0.16f, 0.14f, 1f), new Color(0.50f, 0.22f, 0.18f, 1f), new Color(0.26f, 0.10f, 0.10f, 1f), () =>
                {
                    _listeningAction = null;
                    KerekeInput.ResetDefaults();
                    RefreshOptionLabels();
                }, out _);
            PositionTopLeft(resetBtn.GetComponent<RectTransform>(), 482f, -8f - 10 * 43f, 424f, 38f);

            _rebindHintLbl = TacticalUIHelper.CreateLabel(parent, "RebindHint", "Haz clic en un botón para reasignar la tecla o botón de ratón", 15f, TacticalUIHelper.TextMuted, TextAlignmentOptions.Center, false, false);
            PositionTopLeft(_rebindHintLbl.rectTransform, 34f, -490f, 872f, 30f);
        }

        private void SelectOptionsTab(int index)
        {
            _listeningAction = null;
            _optionsTabIndex = Mathf.Clamp(index, 0, 2);
            for (int i = 0; i < 3; i++)
            {
                bool active = (i == _optionsTabIndex);
                if (_optTabPages != null && _optTabPages[i] != null) _optTabPages[i].SetActive(active);
                if (_optTabBtns != null && _optTabBtns[i] != null)
                {
                    TacticalUIHelper.SetButtonTheme(_optTabBtns[i],
                        active ? TacticalUIHelper.BtnActive : TacticalUIHelper.BtnNeutral,
                        active ? TacticalUIHelper.BtnActiveHov : TacticalUIHelper.BtnNeutralHov,
                        TacticalUIHelper.BtnActivePrs);
                }
            }
            RefreshOptionLabels();
        }

        private static bool IsPlayerNameLockedInMatch()
        {
            var mm = MatchRoundManager.Instance;
            return mm != null && mm.IsMatchStarted;
        }

        private void BuildPlayerNameRow(Transform parent, float topY, float totalWidth)
        {
            var cap = TacticalUIHelper.CreateLabel(parent, "PlayerName_Cap", "Nombre en partida", 20f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Left, true, false);
            PositionTopLeft(cap.rectTransform, 40f, topY, 320f, 32f);

            _playerNameHintLbl = TacticalUIHelper.CreateLabel(parent, "PlayerName_Hint", "Se muestra en el lobby, marcador, bajas y MVP", 14f, TacticalUIHelper.TextMuted, TextAlignmentOptions.Right, false, false);
            PositionTopLeft(_playerNameHintLbl.rectTransform, 40f + 330f, topY + 2f, totalWidth - 330f, 28f);

            _playerNameBoxImg = TacticalUIHelper.CreateImageRect(parent, "PlayerNameBox", TacticalUIHelper.CardBg, TacticalUIHelper.GetRoundedSprite(), false, true);
            PositionTopLeft(_playerNameBoxImg.rectTransform, 40f, topY - 36f, totalWidth, 46f);
            _playerNameBorder = _playerNameBoxImg.gameObject.AddComponent<Outline>();
            _playerNameBorder.effectColor = new Color(TacticalUIHelper.GoldAccent.r, TacticalUIHelper.GoldAccent.g, TacticalUIHelper.GoldAccent.b, 0.45f);
            _playerNameBorder.effectDistance = new Vector2(1.5f, -1.5f);

            var textArea = TacticalUIHelper.CreateRect(_playerNameBoxImg.transform, "Text Area", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            textArea.offsetMin = new Vector2(14f, 4f);
            textArea.offsetMax = new Vector2(-14f, -4f);
            textArea.gameObject.AddComponent<RectMask2D>();

            var ph = TacticalUIHelper.CreateLabel(textArea, "Placeholder", "Escribe tu nombre...", 20f, new Color(0.65f, 0.72f, 0.80f, 0.55f), TextAlignmentOptions.Left, false, false);
            ph.fontStyle = FontStyles.Italic;
            StretchFill(ph.rectTransform);

            var txt = TacticalUIHelper.CreateLabel(textArea, "Text", _playerName, 21f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Left, true, false);
            txt.textWrappingMode = TextWrappingModes.NoWrap;
            StretchFill(txt.rectTransform);

            _playerNameInput = _playerNameBoxImg.gameObject.AddComponent<TMP_InputField>();
            _playerNameInput.targetGraphic = _playerNameBoxImg;
            _playerNameInput.textViewport = textArea;
            _playerNameInput.textComponent = txt;
            _playerNameInput.placeholder = ph;
            _playerNameInput.fontAsset = TacticalUIHelper.GetUIFont();
            _playerNameInput.pointSize = 21f;
            _playerNameInput.characterLimit = 18;
            _playerNameInput.lineType = TMP_InputField.LineType.SingleLine;
            _playerNameInput.customCaretColor = true;
            _playerNameInput.caretColor = TacticalUIHelper.GoldAccent;
            _playerNameInput.selectionColor = new Color(TacticalUIHelper.GoldAccent.r, TacticalUIHelper.GoldAccent.g, TacticalUIHelper.GoldAccent.b, 0.30f);
            _playerNameInput.SetTextWithoutNotify(_playerName);

            _playerNameInput.onValueChanged.AddListener(val =>
            {
                if (IsPlayerNameLockedInMatch() || _optionsReturnScreen == MenuScreen.Paused || _optionsReturnScreen == MenuScreen.Playing)
                {
                    _playerNameInput.SetTextWithoutNotify(_playerName);
                    return;
                }
                string clean = string.IsNullOrWhiteSpace(val) ? string.Empty : val.Trim();
                if (string.IsNullOrEmpty(clean) || string.Equals(clean, "Jugador", StringComparison.OrdinalIgnoreCase))
                {
                    PlayerPrefs.DeleteKey(PlayerNameCustomPrefKey);
                    PlayerPrefs.DeleteKey(PlayerNamePrefKey);
                    _playerName = GetSavedPlayerName();
                }
                else
                {
                    _playerName = clean.Length > 18 ? clean.Substring(0, 18) : clean;
                    PlayerPrefs.SetString(PlayerNamePrefKey, _playerName);
                    PlayerPrefs.SetInt(PlayerNameCustomPrefKey, 1);
                }
                RefreshMainMenuStates();
            });
            _playerNameInput.onEndEdit.AddListener(val =>
            {
                if (IsPlayerNameLockedInMatch() || _optionsReturnScreen == MenuScreen.Paused || _optionsReturnScreen == MenuScreen.Playing)
                {
                    _playerNameInput.SetTextWithoutNotify(_playerName);
                    return;
                }
                string clean = string.IsNullOrWhiteSpace(val) ? string.Empty : val.Trim();
                if (clean.Length > 18) clean = clean.Substring(0, 18);
                if (string.IsNullOrEmpty(clean) || string.Equals(clean, "Jugador", StringComparison.OrdinalIgnoreCase))
                {
                    PlayerPrefs.DeleteKey(PlayerNameCustomPrefKey);
                    PlayerPrefs.DeleteKey(PlayerNamePrefKey);
                    _playerName = GetSavedPlayerName();
                }
                else
                {
                    _playerName = clean;
                    PlayerPrefs.SetString(PlayerNamePrefKey, clean);
                    PlayerPrefs.SetInt(PlayerNameCustomPrefKey, 1);
                }
                _playerNameInput.SetTextWithoutNotify(_playerName);
                PlayerPrefs.Save();
                RefreshMainMenuStates();
            });
        }

        private void BuildResolutionRow(Transform parent, float topY, float totalWidth)
        {
            var resCap = TacticalUIHelper.CreateLabel(parent, "Res_Cap", "Resolución de pantalla", 20f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Left, true, false);
            PositionTopLeft(resCap.rectTransform, 40f, topY, 470f, 30f);

            var modeCap = TacticalUIHelper.CreateLabel(parent, "Mode_Cap", "Modo de pantalla", 20f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Left, true, false);
            PositionTopLeft(modeCap.rectTransform, 546f, topY, totalWidth - 506f, 30f);

            float ctrlY = topY - 36f;
            var prevBtn = TacticalUIHelper.CreateButton(parent, "ResPrevBtn", "<", 22f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs, () =>
                {
                    if (_resolutions.Count > 0)
                    {
                        _selectedResIndex = (_selectedResIndex - 1 + _resolutions.Count) % _resolutions.Count;
                        ApplyResolutionSettings(true);
                        RefreshOptionLabels();
                    }
                }, out _);
            PositionTopLeft(prevBtn.GetComponent<RectTransform>(), 40f, ctrlY, 54f, 46f);

            var resBox = TacticalUIHelper.CreateImageRect(parent, "ResValBg", TacticalUIHelper.CardBg, TacticalUIHelper.GetRoundedSprite(), false, true);
            PositionTopLeft(resBox.rectTransform, 102f, ctrlY, 344f, 46f);
            _resValLbl = TacticalUIHelper.CreateLabel(resBox.transform, "ResValTxt", "1920 x 1080", 20f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Center, true, false);
            StretchFill(_resValLbl.rectTransform);

            var nextBtn = TacticalUIHelper.CreateButton(parent, "ResNextBtn", ">", 22f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs, () =>
                {
                    if (_resolutions.Count > 0)
                    {
                        _selectedResIndex = (_selectedResIndex + 1) % _resolutions.Count;
                        ApplyResolutionSettings(true);
                        RefreshOptionLabels();
                    }
                }, out _);
            PositionTopLeft(nextBtn.GetComponent<RectTransform>(), 454f, ctrlY, 54f, 46f);

            var modeBtn = TacticalUIHelper.CreateButton(parent, "ScreenModeBtn", GetScreenModeLabel(), 19f,
                TacticalUIHelper.BtnActive, TacticalUIHelper.BtnActiveHov, TacticalUIHelper.BtnActivePrs, () =>
                {
                    _screenModeIndex = (_screenModeIndex + 1) % 3;
                    ApplyResolutionSettings(true);
                    RefreshOptionLabels();
                }, out _screenModeBtnLbl);
            PositionTopLeft(modeBtn.GetComponent<RectTransform>(), 546f, ctrlY, 334f, 46f);
        }

        private void BuildGraphicsQualityRow(Transform parent, float topY, float totalWidth)
        {
            var gfxCap = TacticalUIHelper.CreateLabel(parent, "Gfx_Cap", "Calidad gráfica", 20f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Left, true, false);
            PositionTopLeft(gfxCap.rectTransform, 40f, topY, 470f, 30f);

            var fpsCap = TacticalUIHelper.CreateLabel(parent, "Fps_Cap", "Límite de FPS", 20f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Left, true, false);
            PositionTopLeft(fpsCap.rectTransform, 546f, topY, totalWidth - 506f, 30f);

            float ctrlY = topY - 36f;
            _gfxLowBtn = TacticalUIHelper.CreateButton(parent, "GfxLowBtn", "Bajo", 17f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs, () =>
                {
                    TacticalGraphicsSettings.SetPreset(GraphicsQualityPreset.BajoCanaima, true);
                    RefreshOptionLabels();
                }, out _);
            PositionTopLeft(_gfxLowBtn.GetComponent<RectTransform>(), 40f, ctrlY, 150f, 44f);

            _gfxMedBtn = TacticalUIHelper.CreateButton(parent, "GfxMedBtn", "Medio", 17f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs, () =>
                {
                    TacticalGraphicsSettings.SetPreset(GraphicsQualityPreset.Medio, true);
                    RefreshOptionLabels();
                }, out _);
            PositionTopLeft(_gfxMedBtn.GetComponent<RectTransform>(), 199f, ctrlY, 150f, 44f);

            _gfxHighBtn = TacticalUIHelper.CreateButton(parent, "GfxHighBtn", "Alto", 17f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs, () =>
                {
                    TacticalGraphicsSettings.SetPreset(GraphicsQualityPreset.Alto, true);
                    RefreshOptionLabels();
                }, out _);
            PositionTopLeft(_gfxHighBtn.GetComponent<RectTransform>(), 358f, ctrlY, 150f, 44f);

            _fpsCapBtn = TacticalUIHelper.CreateButton(parent, "FpsCapBtn", TacticalGraphicsSettings.GetFpsCapLabel(TacticalGraphicsSettings.CurrentFpsCap), 18f,
                TacticalUIHelper.BtnActive, TacticalUIHelper.BtnActiveHov, TacticalUIHelper.BtnActivePrs, () =>
                {
                    int next = ((int)TacticalGraphicsSettings.CurrentFpsCap + 1) % 3;
                    TacticalGraphicsSettings.SetFpsCap((FpsCapMode)next, true);
                    RefreshOptionLabels();
                }, out _fpsCapBtnLbl);
            PositionTopLeft(_fpsCapBtn.GetComponent<RectTransform>(), 546f, ctrlY, 334f, 44f);

            _gfxHintLbl = TacticalUIHelper.CreateLabel(parent, "Gfx_Hint", "", 14f, TacticalUIHelper.TextMuted, TextAlignmentOptions.Left, false, false);
            PositionTopLeft(_gfxHintLbl.rectTransform, 40f, ctrlY - 50f, totalWidth, 26f);
        }

        private void BuildSliderRow(Transform parent, string caption, float topY, float min, float max, float val, Action<float> onChanged, out UnityEngine.UI.Slider slider, out TextMeshProUGUI valLbl, float totalWidth = 642f, float leftX = 40f)
        {
            var cap = TacticalUIHelper.CreateLabel(parent, caption + "_Cap", caption, 20f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Left, true, false);
            PositionTopLeft(cap.rectTransform, leftX, topY, totalWidth - 96f, 32f);

            valLbl = TacticalUIHelper.CreateLabel(parent, caption + "_Val", "", 20f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Right, true, false);
            PositionTopLeft(valLbl.rectTransform, leftX + totalWidth - 96f, topY, 96f, 32f);

            slider = TacticalUIHelper.CreateSlider(parent, caption + "_Slider", min, max, val, onChanged);
            PositionTopLeft(slider.GetComponent<RectTransform>(), leftX, topY - 36f, totalWidth, 30f);
        }

        private void BuildPausePanel(Transform root)
        {
            var card = TacticalUIHelper.CreatePanelCard(root, "PausePanel", new Vector2(540f, 560f), TacticalUIHelper.PanelBg, TacticalUIHelper.PanelBorder, false);
            _pausePanel = card.gameObject;

            var header = TacticalUIHelper.CreateImageRect(card.transform, "Header", TacticalUIHelper.PanelHeaderBg, TacticalUIHelper.GetRoundedSprite(), false, true);
            header.rectTransform.anchorMin = new Vector2(0f, 1f);
            header.rectTransform.anchorMax = new Vector2(1f, 1f);
            header.rectTransform.pivot = new Vector2(0.5f, 1f);
            header.rectTransform.anchoredPosition = new Vector2(0f, -2f);
            header.rectTransform.sizeDelta = new Vector2(-4f, 88f);

            var title = TacticalUIHelper.CreateLabel(header.transform, "Title", "PAUSA", 36f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Center, true, false);
            title.characterSpacing = 5f;
            StretchFill(title.rectTransform);

            var resumeBtn = TacticalUIHelper.CreateButton(card.transform, "ResumeBtn", "REANUDAR [Esc]", 22f,
                TacticalUIHelper.AccentGreen, TacticalUIHelper.AccentGreenHov, TacticalUIHelper.AccentGreenPrs, () => SetScreen(MenuScreen.Playing), out _);
            PositionTopCenter(resumeBtn.GetComponent<RectTransform>(), -118f, 380f, 58f);

            var optBtn = TacticalUIHelper.CreateButton(card.transform, "OptionsBtn", "OPCIONES / MIRA / CONTROLES", 19f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs, () =>
                {
                    _optionsReturnScreen = MenuScreen.Paused;
                    SetScreen(MenuScreen.Options);
                }, out _);
            PositionTopCenter(optBtn.GetComponent<RectTransform>(), -196f, 380f, 54f);

            var lobbyBtn = TacticalUIHelper.CreateButton(card.transform, "ReturnLobbyBtn", "VOLVER AL LOBBY", 20f,
                TacticalUIHelper.BtnActive, TacticalUIHelper.BtnActiveHov, TacticalUIHelper.BtnActivePrs, () =>
                {
                    MatchRoundManager.Instance?.ReturnToMainMenu();
                    SetScreen(MenuScreen.Lobby);
                }, out _);
            PositionTopCenter(lobbyBtn.GetComponent<RectTransform>(), -268f, 380f, 54f);

            var menuBtn = TacticalUIHelper.CreateButton(card.transform, "MainMenuBtn", "MENÚ PRINCIPAL", 20f,
                TacticalUIHelper.BtnNeutral, TacticalUIHelper.BtnNeutralHov, TacticalUIHelper.BtnNeutralPrs, () =>
                {
                    MatchRoundManager.Instance?.ReturnToMainMenu();
                    SetScreen(MenuScreen.MainMenu);
                }, out _);
            PositionTopCenter(menuBtn.GetComponent<RectTransform>(), -340f, 380f, 54f);

            var quitBtn = TacticalUIHelper.CreateButton(card.transform, "QuitBtn", "SALIR", 20f,
                new Color(0.36f, 0.14f, 0.14f, 1f), new Color(0.48f, 0.18f, 0.18f, 1f), new Color(0.26f, 0.10f, 0.10f, 1f), QuitGame, out _);
            PositionTopCenter(quitBtn.GetComponent<RectTransform>(), -412f, 380f, 54f);
        }

        private void TryBuyByHotkey(int hotkey)
        {
            for (int i = 0; i < _shopCards.Count; i++)
            {
                if (_shopCards[i].HotkeyNum == hotkey)
                {
                    TryBuyItem(_shopCards[i].ItemId);
                    return;
                }
            }
        }

        private void BuildBuyMenuPanel(Transform root)
        {
            _shopCards.Clear();
            var card = TacticalUIHelper.CreatePanelCard(
                root,
                "BuyMenuPanel",
                new Vector2(1040f, 540f),
                new Color(0.055f, 0.065f, 0.075f, 0.88f),
                new Color(0.24f, 0.29f, 0.34f, 0.65f),
                false);
            _buyPanel = card.gameObject;

            // Minimal CS2-style top bar: $Cash left | Buy Time Remaining center | Close/Start right
            var headerLine = TacticalUIHelper.CreateImageRect(card.transform, "HeaderSep", new Color(1f, 1f, 1f, 0.10f), null, false, false);
            PositionTopLeft(headerLine.rectTransform, 22f, -48f, 996f, 1f);

            _buyMoneyLbl = TacticalUIHelper.CreateLabel(card.transform, "Money", "$800", 26f, TacticalUIHelper.HudGreen, TextAlignmentOptions.Left, true, false);
            PositionTopLeft(_buyMoneyLbl.rectTransform, 26f, -10f, 220f, 34f);

            _buyTimerLbl = TacticalUIHelper.CreateLabel(card.transform, "Timer", "Tiempo de compra  00:30", 19f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Center, true, false);
            PositionTopCenter(_buyTimerLbl.rectTransform, -12f, 360f, 30f);

            _buyFeedbackLbl = TacticalUIHelper.CreateLabel(card.transform, "Feedback", "", 15f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Right, true, false);
            PositionTopLeft(_buyFeedbackLbl.rectTransform, 700f, -15f, 314f, 24f);

            // 5 clean columns matching CS2 Buy Menu
            float colW = 190f;
            float colGap = 11f;
            float startX = 24f;
            float headerY = -58f;
            float gridTopY = -88f;
            float cardH = 122f;
            float rowGap = 10f;

            string[] colNames = { "Equipo", "Pistolas", "Escopetas", "Rifles", "Granadas" };
            for (int c = 0; c < colNames.Length; c++)
            {
                float cx = startX + c * (colW + colGap);
                var hdrNum = TacticalUIHelper.CreateLabel(card.transform, $"ColNum_{c}", (c + 1).ToString(), 15f, new Color(0.55f, 0.62f, 0.68f, 0.9f), TextAlignmentOptions.Left, true, false);
                PositionTopLeft(hdrNum.rectTransform, cx + 2f, headerY, 22f, 24f);

                var hdrLbl = TacticalUIHelper.CreateLabel(card.transform, $"ColHdr_{c}", colNames[c], 18f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Center, true, false);
                PositionTopLeft(hdrLbl.rectTransform, cx + 16f, headerY - 1f, colW - 24f, 24f);
            }

            // Col 1: Equipo (Chaleco, Chaleco + Casco, Kit SWAT)
            float col1X = startX + 0 * (colW + colGap);
            _shopCards.Add(CreateCs2ShopCard(card.transform, 3, 1, "Chaleco", WeaponManager.PriceArmor,
                col1X, gridTopY, colW, cardH));
            _shopCards.Add(CreateCs2ShopCard(card.transform, 12, 10, "Chaleco + Casco", WeaponManager.PriceArmorHelmet,
                col1X, gridTopY - (cardH + rowGap), colW, cardH, "0"));
            _shopCards.Add(CreateCs2ShopCard(card.transform, 13, 11, "Kit SWAT", WeaponManager.PriceDefuseKit,
                col1X, gridTopY - 2f * (cardH + rowGap), colW, cardH, "K"));

            // Col 2: Pistolas
            _shopCards.Add(CreateCs2ShopCard(card.transform, 2, 2, "Mark 23", WeaponManager.PricePistol,
                startX + 1 * (colW + colGap), gridTopY, colW, cardH));

            // Col 3: Escopetas / Medio
            _shopCards.Add(CreateCs2ShopCard(card.transform, 9, 3, "Remington 870", WeaponManager.PriceRemington870,
                startX + 2 * (colW + colGap), gridTopY, colW, cardH));

            // Col 4: Rifles (3 rows)
            float col4X = startX + 3 * (colW + colGap);
            _shopCards.Add(CreateCs2ShopCard(card.transform, 1, 4, "M4A1", WeaponManager.PriceM4A1,
                col4X, gridTopY, colW, cardH));
            _shopCards.Add(CreateCs2ShopCard(card.transform, 7, 5, "AK-47", WeaponManager.PriceAKM,
                col4X, gridTopY - (cardH + rowGap), colW, cardH));
            _shopCards.Add(CreateCs2ShopCard(card.transform, 10, 6, "L96A1", WeaponManager.PriceL96A1,
                col4X, gridTopY - 2f * (cardH + rowGap), colW, cardH));

            // Col 5: Granadas (3 rows)
            float col5X = startX + 4 * (colW + colGap);
            _shopCards.Add(CreateCs2ShopCard(card.transform, 4, 7, "Granada HE", WeaponManager.PriceHE,
                col5X, gridTopY, colW, cardH));
            _shopCards.Add(CreateCs2ShopCard(card.transform, 5, 8, "Flashbang", WeaponManager.PriceFlash,
                col5X, gridTopY - (cardH + rowGap), colW, cardH));
            _shopCards.Add(CreateCs2ShopCard(card.transform, 6, 9, "Humo", WeaponManager.PriceSmoke,
                col5X, gridTopY - 2f * (cardH + rowGap), colW, cardH));

            // Minimal footer bar
            _buyUndoBtn = TacticalUIHelper.CreateButton(card.transform, "UndoBtn", "Devolver [Z]", 15f,
                new Color(0.14f, 0.16f, 0.18f, 0.9f), new Color(0.24f, 0.28f, 0.32f, 1f), new Color(0.10f, 0.12f, 0.14f, 1f),
                TryRefundLastItem, out _buyUndoLbl);
            PositionTopLeft(_buyUndoBtn.GetComponent<RectTransform>(), 24f, -484f, 220f, 38f);

            var closeBtn = TacticalUIHelper.CreateButton(card.transform, "CloseBtn", "Cerrar [B]", 15f,
                new Color(0.14f, 0.16f, 0.18f, 0.9f), new Color(0.24f, 0.28f, 0.32f, 1f), new Color(0.10f, 0.12f, 0.14f, 1f),
                () => SetScreen(MenuScreen.Playing), out _);
            PositionTopLeft(closeBtn.GetComponent<RectTransform>(), 848f, -484f, 168f, 38f);
        }

        private ShopCardUI CreateCs2ShopCard(Transform parent, int itemId, int hotkeyNum, string titleText, int price, float x, float y, float w, float h, string keyLabelOverride = null)
        {
            var cardBtn = TacticalUIHelper.CreateButton(parent, $"ShopCard_{itemId}", "", 16f,
                new Color(0.13f, 0.27f, 0.18f, 0.90f),
                new Color(0.20f, 0.42f, 0.26f, 0.96f),
                new Color(0.09f, 0.20f, 0.13f, 0.96f),
                () => TryBuyItem(itemId), out _);
            PositionTopLeft(cardBtn.GetComponent<RectTransform>(), x, y, w, h);

            var borderImg = TacticalUIHelper.CreateImageRect(cardBtn.transform, "Border", new Color(1f, 1f, 1f, 0.14f), TacticalUIHelper.GetBorderFrameSprite(), false, true);
            StretchFill(borderImg.rectTransform);

            // Top-left hotkey digit
            string keyTxt = string.IsNullOrEmpty(keyLabelOverride) ? hotkeyNum.ToString() : keyLabelOverride;
            var keyLbl = TacticalUIHelper.CreateLabel(cardBtn.transform, "Key", keyTxt, 13f, new Color(0.75f, 0.85f, 0.78f, 0.85f), TextAlignmentOptions.Left, true, false);
            PositionTopLeft(keyLbl.rectTransform, 9f, -7f, 20f, 18f);

            // Top-right clean weapon name (no stats clutter)
            var titleLbl = TacticalUIHelper.CreateLabel(cardBtn.transform, "Title", titleText, 14f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Right, true, false);
            titleLbl.textWrappingMode = TextWrappingModes.NoWrap;
            titleLbl.overflowMode = TextOverflowModes.Truncate;
            PositionTopLeft(titleLbl.rectTransform, 28f, -7f, w - 37f, 19f);

            // Center crisp silhouette directly on card
            var iconImg = TacticalUIHelper.CreateImageRect(cardBtn.transform, "Icon", Color.white, TacticalUIHelper.GetShopIconSprite(itemId), false, false);
            iconImg.preserveAspect = true;
            iconImg.rectTransform.anchorMin = new Vector2(0.14f, 0.22f);
            iconImg.rectTransform.anchorMax = new Vector2(0.86f, 0.78f);
            iconImg.rectTransform.offsetMin = Vector2.zero;
            iconImg.rectTransform.offsetMax = Vector2.zero;

            // Bottom-right price
            var priceLbl = TacticalUIHelper.CreateLabel(cardBtn.transform, "Price", $"${price}", 15f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Right, true, false);
            PositionTopLeft(priceLbl.rectTransform, w - 88f, -(h - 24f), 78f, 18f);

            // Compact bottom-left refund icon (visible only when refundable this round, like CS2's curved arrow)
            var refundBtn = TacticalUIHelper.CreateButton(cardBtn.transform, $"RefundBtn_{itemId}", "", 14f,
                new Color(0.16f, 0.18f, 0.20f, 0.90f),
                new Color(0.32f, 0.36f, 0.40f, 1f),
                new Color(0.10f, 0.12f, 0.14f, 1f),
                () => TryRefundItem(itemId), out _);
            PositionTopLeft(refundBtn.GetComponent<RectTransform>(), 7f, -(h - 29f), 26f, 22f);
            var refundIcon = TacticalUIHelper.CreateImageRect(refundBtn.transform, "Arrow", Color.white, TacticalUIHelper.GetRefundArrowSprite(), false, false);
            refundIcon.preserveAspect = true;
            refundIcon.rectTransform.anchorMin = new Vector2(0.15f, 0.12f);
            refundIcon.rectTransform.anchorMax = new Vector2(0.85f, 0.88f);
            refundIcon.rectTransform.offsetMin = Vector2.zero;
            refundIcon.rectTransform.offsetMax = Vector2.zero;
            refundBtn.gameObject.SetActive(false);

            return new ShopCardUI
            {
                ItemId = itemId,
                HotkeyNum = hotkeyNum,
                Price = price,
                BaseTitle = titleText,
                CardBtn = cardBtn,
                BorderImg = borderImg,
                IconImg = iconImg,
                KeyBadgeLbl = keyLbl,
                TitleLbl = titleLbl,
                PriceLbl = priceLbl,
                RefundBtn = refundBtn
            };
        }

        private void RefreshAvailableMapsList()
        {
            var mm = MatchRoundManager.Instance;
            if (mm == null) return;
            var names = mm.GetAvailableMapNames();
            if (names == null || names.Count == 0) return;

            string current = (_selectedMapIndex >= 0 && _selectedMapIndex < _availableMaps.Count)
                ? _availableMaps[_selectedMapIndex]
                : string.Empty;
            _availableMaps.Clear();
            _availableMaps.AddRange(names);
            int idx = _availableMaps.IndexOf(current);
            _selectedMapIndex = idx >= 0 ? idx : 0;
        }

        public void ApplyNetworkLobbyConfigFromHost(string mapName, int playersPerTeam, BotDifficulty diff)
        {
            RefreshAvailableMapsList();
            if (!string.IsNullOrEmpty(mapName) && _availableMaps.Count > 0)
            {
                int idx = _availableMaps.FindIndex(m => string.Equals(m, mapName, System.StringComparison.OrdinalIgnoreCase));
                if (idx >= 0) _selectedMapIndex = idx;
            }
            _playersPerTeam = Mathf.Clamp(playersPerTeam, 1, 12);
            _selectedDifficulty = diff;
            RefreshMainMenuStates();
        }

        private void RefreshMainMenuStates()
        {
            RefreshAvailableMapsList();
            if (_mapBtnLbl != null && _availableMaps.Count > 0) _mapBtnLbl.text = _availableMaps[_selectedMapIndex];
            if (_countLbl != null) _countLbl.text = $"{_playersPerTeam} vs {_playersPerTeam}";

            bool isT = _selectedTeam == PlayerTeam.Terrorist;
            TacticalUIHelper.SetButtonTheme(_teamTBtn,
                isT ? new Color(0.56f, 0.36f, 0.10f, 1f) : TacticalUIHelper.BtnNeutral,
                isT ? new Color(0.68f, 0.44f, 0.14f, 1f) : TacticalUIHelper.BtnNeutralHov,
                TacticalUIHelper.BtnNeutralPrs);
            TacticalUIHelper.SetButtonTheme(_teamCTBtn,
                !isT ? TacticalUIHelper.BtnActive : TacticalUIHelper.BtnNeutral,
                !isT ? TacticalUIHelper.BtnActiveHov : TacticalUIHelper.BtnNeutralHov,
                TacticalUIHelper.BtnNeutralPrs);

            if (_teamTLbl != null) _teamTLbl.text = isT ? "• TERRORISTA" : "TERRORISTA";
            if (_teamCTLbl != null) _teamCTLbl.text = !isT ? "• POLICÍA" : "POLICÍA";

            SetDifficultyBtn(_diffEasyBtn, _selectedDifficulty == BotDifficulty.Facil);
            SetDifficultyBtn(_diffNormalBtn, _selectedDifficulty == BotDifficulty.Normal);
            SetDifficultyBtn(_diffHardBtn, _selectedDifficulty == BotDifficulty.Dificil);

            string mapSelected = (_availableMaps.Count > 0 && _selectedMapIndex < _availableMaps.Count) ? _availableMaps[_selectedMapIndex] : string.Empty;
            var net = KerekeNetworkManager.Instance;
            bool inNetRoom = net != null && (net.IsHostSession || net.IsClientOnly);
            bool browsingNet = _lobbyPlayMode != LobbyPlayMode.Solo && !inNetRoom;

            SetDifficultyBtn(_modeSoloBtn, _lobbyPlayMode == LobbyPlayMode.Solo);
            SetDifficultyBtn(_modeLanBtn, _lobbyPlayMode == LobbyPlayMode.Lan);
            SetDifficultyBtn(_modeSteamBtn, _lobbyPlayMode == LobbyPlayMode.Steam);

            if (_lanControlsRow != null) _lanControlsRow.SetActive(_lobbyPlayMode == LobbyPlayMode.Lan);
            if (_steamControlsRow != null) _steamControlsRow.SetActive(_lobbyPlayMode == LobbyPlayMode.Steam);
            if (_netLeaveBtn != null) _netLeaveBtn.gameObject.SetActive(inNetRoom);
            if (_steamInviteBtn != null) _steamInviteBtn.interactable = (net != null && net.CurrentSteamLobby.HasValue);

            if (_netStatusLbl != null)
            {
                if (_lobbyPlayMode == LobbyPlayMode.Solo)
                {
                    _netStatusLbl.text = "Modo individual contra bots";
                    _netStatusLbl.color = TacticalUIHelper.TextMuted;
                }
                else if (net != null)
                {
                    string msg = !string.IsNullOrEmpty(net.NetworkStatusMessage)
                        ? net.NetworkStatusMessage
                        : (_lobbyPlayMode == LobbyPlayMode.Steam ? net.SteamStatusText : "Red Local lista");
                    _netStatusLbl.text = msg;
                    _netStatusLbl.color = inNetRoom ? TacticalUIHelper.HudGreen : TacticalUIHelper.GoldAccent;
                }
            }

            if (_startMatchBtn != null && _startMatchLbl != null)
            {
                bool isClient = net != null && net.IsClientOnly;
                if (_lobbyMapBtn != null) _lobbyMapBtn.interactable = !isClient;
                if (_lobbyMinusBtn != null) _lobbyMinusBtn.interactable = !isClient;
                if (_lobbyPlusBtn != null) _lobbyPlusBtn.interactable = !isClient;
                if (_diffEasyBtn != null) _diffEasyBtn.interactable = !isClient;
                if (_diffNormalBtn != null) _diffNormalBtn.interactable = !isClient;
                if (_diffHardBtn != null) _diffHardBtn.interactable = !isClient;

                _startMatchBtn.interactable = !isClient;
                _startMatchLbl.text = isClient
                    ? "ESPERANDO AL HOST..."
                    : (_lobbyPlayMode == LobbyPlayMode.Solo || inNetRoom ? "INICIAR PARTIDA" : "CREAR Y EMPEZAR");
            }

            if (_netRoomsBox != null) _netRoomsBox.SetActive(browsingNet);
            if (_lobbyMapInfoLbl != null)
            {
                _lobbyMapInfoLbl.gameObject.SetActive(!browsingNet);
                if (!browsingNet)
                {
                    bool isMansion = mapSelected.IndexOf("mansion", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    string modeLine = isMansion
                        ? "Modo: Eliminación por equipos"
                        : "Zonas de plantado: Zona A y Zona B señalizadas";
                    _lobbyMapInfoLbl.text =
                        $"Mapa activo: {mapSelected}\n" +
                        $"Formato: {_playersPerTeam} vs {_playersPerTeam}  •  Dificultad bots: {_selectedDifficulty}\n" +
                        $"{modeLine}\n" +
                        $"Dinero inicial: $800  •  Compra: 15s  •  Meta: 12 rondas";
                }
            }

            if (browsingNet && net != null)
            {
                for (int r = 0; r < _netRoomBtns.Length; r++)
                {
                    if (_netRoomBtns[r] == null || _netRoomLbls[r] == null) continue;
                    if (_lobbyPlayMode == LobbyPlayMode.Lan)
                    {
                        var list = net.LanDiscovery.DiscoveredServers;
                        if (r < list.Count)
                        {
                            _netRoomBtns[r].gameObject.SetActive(true);
                            _netRoomBtns[r].interactable = true;
                            _netRoomLbls[r].text = $"{list[r].HostName}  •  {list[r].MapName}  •  {list[r].PlayerCount}/{list[r].MaxPlayers}  ({list[r].IpAddress})";
                        }
                        else if (r == 0 && list.Count == 0)
                        {
                            _netRoomBtns[r].gameObject.SetActive(true);
                            _netRoomBtns[r].interactable = false;
                            _netRoomLbls[r].text = "Buscando salas LAN... o escribe la IP arriba";
                        }
                        else
                        {
                            _netRoomBtns[r].gameObject.SetActive(false);
                        }
                    }
                    else
                    {
                        var list = net.FoundSteamLobbies;
                        if (r < list.Count)
                        {
                            _netRoomBtns[r].gameObject.SetActive(true);
                            _netRoomBtns[r].interactable = true;
                            _netRoomLbls[r].text = $"{list[r].HostName}  •  {list[r].MapName}  •  {list[r].MemberCount}/{list[r].MaxMembers} [Steam]";
                        }
                        else if (r == 0 && list.Count == 0)
                        {
                            _netRoomBtns[r].gameObject.SetActive(true);
                            _netRoomBtns[r].interactable = false;
                            _netRoomLbls[r].text = net.IsSteamInitialized ? "Sin salas Steam activas — Crea una o pulsa Buscar" : "Abre Steam para buscar o crear salas";
                        }
                        else
                        {
                            _netRoomBtns[r].gameObject.SetActive(false);
                        }
                    }
                }
            }

            RefreshLobbyRosterList(_lobbyRowsT, true, isT);
            RefreshLobbyRosterList(_lobbyRowsCT, false, !isT);
        }

        private void RefreshLobbyRosterList(List<TextMeshProUGUI> rows, bool isTList, bool playerInThisTeam)
        {
            PlayerTeam teamFilter = isTList ? PlayerTeam.Terrorist : PlayerTeam.CounterTerrorist;
            var net = KerekeNetworkManager.Instance;
            bool inNetRoom = net != null && (net.IsHostSession || net.IsClientOnly);
            var netHumans = new List<NetworkPlayerAvatar>();
            if (inNetRoom)
            {
                for (int k = 0; k < NetworkPlayerAvatar.ActiveAvatars.Count; k++)
                {
                    var av = NetworkPlayerAvatar.ActiveAvatars[k];
                    if (av != null && av.Team == teamFilter) netHumans.Add(av);
                }
            }

            int visibleRows = Mathf.Clamp(Mathf.Max(_playersPerTeam, netHumans.Count), 1, rows.Count);
            int botCounter = 1;
            for (int i = 0; i < rows.Count; i++)
            {
                var lbl = rows[i];
                if (lbl == null) continue;
                var bgGo = lbl.transform.parent.gameObject;
                if (i >= visibleRows)
                {
                    bgGo.SetActive(false);
                    continue;
                }
                bgGo.SetActive(true);
                var bgImg = bgGo.GetComponent<UnityEngine.UI.Image>();

                if (inNetRoom && i < netHumans.Count)
                {
                    var av = netHumans[i];
                    string tag = av.IsOwner ? "[TÚ]" : (av.OwnerClientId == 0 ? "[HOST]" : "[JUGADOR]");
                    lbl.text = $"{tag} {av.DisplayName}  •  {(isTList ? "TERRORISTA" : "SWAT")}";
                    lbl.color = av.IsOwner ? TacticalUIHelper.GoldAccent : TacticalUIHelper.HudGreen;
                    if (bgImg != null) bgImg.color = av.IsOwner ? new Color(0.24f, 0.20f, 0.08f, 0.96f) : new Color(0.08f, 0.20f, 0.14f, 0.92f);
                }
                else if (!inNetRoom && playerInThisTeam && i == 0)
                {
                    lbl.text = $"[TÚ] {GetSavedPlayerName()}  •  {(isTList ? "TERRORISTA" : "SWAT")}";
                    lbl.color = TacticalUIHelper.GoldAccent;
                    if (bgImg != null) bgImg.color = new Color(0.24f, 0.20f, 0.08f, 0.96f);
                }
                else
                {
                    string prefix = isTList ? "Bot_T_" : "Bot_CT_";
                    lbl.text = $"{prefix}{botCounter++}  •  IA {_selectedDifficulty}";
                    lbl.color = TacticalUIHelper.TextPrimary;
                    if (bgImg != null) bgImg.color = isTList ? new Color(0.13f, 0.10f, 0.08f, 0.90f) : new Color(0.08f, 0.12f, 0.16f, 0.90f);
                }
            }
        }

        private static void SetDifficultyBtn(UnityEngine.UI.Button btn, bool active)
        {
            TacticalUIHelper.SetButtonTheme(btn,
                active ? TacticalUIHelper.BtnActive : TacticalUIHelper.BtnNeutral,
                active ? TacticalUIHelper.BtnActiveHov : TacticalUIHelper.BtnNeutralHov,
                TacticalUIHelper.BtnActivePrs);
        }

        private void RefreshOptionLabels()
        {
            TacticalUIHelper.EnsureCrosshairPrefsLoaded();
            if (_playerNameInput != null)
            {
                bool locked = IsPlayerNameLockedInMatch() || _optionsReturnScreen == MenuScreen.Paused || _optionsReturnScreen == MenuScreen.Playing;
                if (locked && _playerNameInput.isFocused) _playerNameInput.DeactivateInputField();
                _playerNameInput.interactable = !locked;
                if (!_playerNameInput.isFocused)
                {
                    _playerName = GetSavedPlayerName();
                    _playerNameInput.SetTextWithoutNotify(_playerName);
                }
                if (_playerNameInput.textComponent != null)
                {
                    _playerNameInput.textComponent.color = locked ? TacticalUIHelper.TextMuted : TacticalUIHelper.GoldAccent;
                }
                if (_playerNameBoxImg != null)
                {
                    _playerNameBoxImg.color = locked ? new Color(0.08f, 0.10f, 0.13f, 0.72f) : TacticalUIHelper.CardBg;
                }
                if (_playerNameBorder != null)
                {
                    _playerNameBorder.effectColor = locked
                        ? new Color(0.45f, 0.50f, 0.56f, 0.25f)
                        : new Color(TacticalUIHelper.GoldAccent.r, TacticalUIHelper.GoldAccent.g, TacticalUIHelper.GoldAccent.b, 0.45f);
                }
                if (_playerNameHintLbl != null)
                {
                    _playerNameHintLbl.text = locked
                        ? "Bloqueado durante la partida"
                        : "Visible en el lobby, marcador y MVP";
                    _playerNameHintLbl.color = locked ? TacticalUIHelper.HudRed : TacticalUIHelper.TextMuted;
                }
            }
            if (_sensValLbl != null) _sensValLbl.text = $"{_sensitivity:F2}";
            if (_volValLbl != null) _volValLbl.text = $"{Mathf.RoundToInt(_volume * 100f)}%";
            if (_shotsVolValLbl != null) _shotsVolValLbl.text = $"{Mathf.RoundToInt(TacticalAudioSettings.ShotsVolume * 100f)}%";
            if (_stepsVolValLbl != null) _stepsVolValLbl.text = $"{Mathf.RoundToInt(TacticalAudioSettings.StepsVolume * 100f)}%";
            if (_fovValLbl != null) _fovValLbl.text = $"{Mathf.RoundToInt(_fov)}°";
            if (_resValLbl != null && _resolutions.Count > 0)
            {
                var res = _resolutions[Mathf.Clamp(_selectedResIndex, 0, _resolutions.Count - 1)];
                _resValLbl.text = $"{res.Width} x {res.Height}";
            }
            if (_screenModeBtnLbl != null) _screenModeBtnLbl.text = GetScreenModeLabel();
            var curPreset = TacticalGraphicsSettings.CurrentPreset;
            if (_gfxLowBtn != null) SetDifficultyBtn(_gfxLowBtn, curPreset == GraphicsQualityPreset.BajoCanaima);
            if (_gfxMedBtn != null) SetDifficultyBtn(_gfxMedBtn, curPreset == GraphicsQualityPreset.Medio);
            if (_gfxHighBtn != null) SetDifficultyBtn(_gfxHighBtn, curPreset == GraphicsQualityPreset.Alto);
            if (_fpsCapBtnLbl != null) _fpsCapBtnLbl.text = TacticalGraphicsSettings.GetFpsCapLabel(TacticalGraphicsSettings.CurrentFpsCap);
            if (_gfxHintLbl != null)
            {
                if (curPreset == GraphicsQualityPreset.BajoCanaima)
                {
                    _gfxHintLbl.text = "Sin sombras dinámicas, SSAO ni HDR para máximo rendimiento.";
                    _gfxHintLbl.color = TacticalUIHelper.GoldAccent;
                }
                else if (curPreset == GraphicsQualityPreset.Medio)
                {
                    _gfxHintLbl.text = "Sombras básicas, sin SSAO ni post-procesado pesado.";
                    _gfxHintLbl.color = TacticalUIHelper.TextMuted;
                }
                else
                {
                    _gfxHintLbl.text = "Sombras suaves, SSAO, HDR y post-procesado completos.";
                    _gfxHintLbl.color = TacticalUIHelper.TextMuted;
                }
            }
            if (_sensSlider != null && !Mathf.Approximately(_sensSlider.value, _sensitivity)) _sensSlider.SetValueWithoutNotify(_sensitivity);
            if (_volSlider != null && !Mathf.Approximately(_volSlider.value, _volume)) _volSlider.SetValueWithoutNotify(_volume);
            if (_shotsVolSlider != null && !Mathf.Approximately(_shotsVolSlider.value, TacticalAudioSettings.ShotsVolume)) _shotsVolSlider.SetValueWithoutNotify(TacticalAudioSettings.ShotsVolume);
            if (_stepsVolSlider != null && !Mathf.Approximately(_stepsVolSlider.value, TacticalAudioSettings.StepsVolume)) _stepsVolSlider.SetValueWithoutNotify(TacticalAudioSettings.StepsVolume);
            if (_fovSlider != null && !Mathf.Approximately(_fovSlider.value, _fov)) _fovSlider.SetValueWithoutNotify(_fov);

            if (_chLenValLbl != null) _chLenValLbl.text = $"{TacticalUIHelper.CrosshairLength:F0} px";
            if (_chThickValLbl != null) _chThickValLbl.text = $"{TacticalUIHelper.CrosshairThickness:F1} px";
            if (_chGapValLbl != null) _chGapValLbl.text = $"{TacticalUIHelper.CrosshairGap:F0} px";
            if (_chLenSlider != null && !Mathf.Approximately(_chLenSlider.value, TacticalUIHelper.CrosshairLength)) _chLenSlider.SetValueWithoutNotify(TacticalUIHelper.CrosshairLength);
            if (_chThickSlider != null && !Mathf.Approximately(_chThickSlider.value, TacticalUIHelper.CrosshairThickness)) _chThickSlider.SetValueWithoutNotify(TacticalUIHelper.CrosshairThickness);
            if (_chGapSlider != null && !Mathf.Approximately(_chGapSlider.value, TacticalUIHelper.CrosshairGap)) _chGapSlider.SetValueWithoutNotify(TacticalUIHelper.CrosshairGap);

            if (_chDotBtnLbl != null) _chDotBtnLbl.text = $"Punto central: {(TacticalUIHelper.CrosshairCenterDot ? "SÍ" : "NO")}";
            if (_chDynBtnLbl != null) _chDynBtnLbl.text = $"Dinámica: {(TacticalUIHelper.CrosshairDynamic ? "SÍ" : "NO")}";
            if (_chDotBtn != null) SetDifficultyBtn(_chDotBtn, TacticalUIHelper.CrosshairCenterDot);
            if (_chDynBtn != null) SetDifficultyBtn(_chDynBtn, TacticalUIHelper.CrosshairDynamic);

            for (int c = 0; c < _chColorBtns.Count; c++)
            {
                Color pal = TacticalUIHelper.CrosshairPalette[c];
                bool sel = (c == TacticalUIHelper.CrosshairColorIndex);
                float mult = sel ? 0.85f : 0.36f;
                TacticalUIHelper.SetButtonTheme(_chColorBtns[c],
                    new Color(pal.r * mult, pal.g * mult, pal.b * mult, 1f),
                    new Color(pal.r * Mathf.Min(1f, mult + 0.18f), pal.g * Mathf.Min(1f, mult + 0.18f), pal.b * Mathf.Min(1f, mult + 0.18f), 1f),
                    TacticalUIHelper.BtnNeutralPrs);
            }

            if (_chPrevLeft != null)
            {
                TacticalUIHelper.ApplyCrosshairLayout(_chPrevLeft, _chPrevRight, _chPrevTop, _chPrevBot, _chPrevDot, 0.008f);
            }

            foreach (var kv in _rebindWidgets)
            {
                bool isListening = _listeningAction.HasValue && _listeningAction.Value == kv.Key;
                if (kv.Value.Lbl != null)
                {
                    kv.Value.Lbl.text = isListening ? "PULSA TECLA..." : KerekeInput.GetLabel(kv.Key);
                    kv.Value.Lbl.color = isListening ? TacticalUIHelper.TextPrimary : TacticalUIHelper.GoldAccent;
                }
                if (kv.Value.Btn != null)
                {
                    TacticalUIHelper.SetButtonTheme(kv.Value.Btn,
                        isListening ? TacticalUIHelper.BtnActive : TacticalUIHelper.PanelHeaderBg,
                        isListening ? TacticalUIHelper.BtnActiveHov : TacticalUIHelper.BtnNeutralHov,
                        TacticalUIHelper.BtnActivePrs);
                }
            }
            if (_rebindHintLbl != null)
            {
                _rebindHintLbl.text = _listeningAction.HasValue
                    ? "Esperando tecla o botón de ratón nuevo... Pulsa Esc para cancelar"
                    : "Haz clic en un botón para reasignar la tecla o botón de ratón";
                _rebindHintLbl.color = _listeningAction.HasValue ? TacticalUIHelper.GoldAccent : TacticalUIHelper.TextMuted;
            }
        }

        private void RefreshBuyMenuStates()
        {
            CachePlayerRefs();
            int money = _wm != null ? _wm.Money : 0;
            var mm = MatchRoundManager.Instance;
            float remBuy = mm != null ? mm.BuyWindowRemaining : 0f;

            if (_buyMoneyLbl != null) _buyMoneyLbl.text = $"${money}";
            if (_buyTimerLbl != null)
            {
                int totalSec = Mathf.Max(0, Mathf.CeilToInt(remBuy));
                int mins = totalSec / 60;
                int secs = totalSec % 60;
                _buyTimerLbl.text = $"Tiempo de compra  {mins:00}:{secs:00}";
            }

            bool hasM4 = false, hasPistol = false;
            if (_wm != null)
            {
                var w1 = _wm.weapons.Find(x => x.slotNumber == 1);
                var w2 = _wm.weapons.Find(x => x.slotNumber == 2);
                hasM4 = w1 != null && w1.isPossessed;
                hasPistol = w2 != null && w2.isPossessed;
            }
            float armorVal = _wm != null ? _wm.armor : 0f;
            bool fullArmor = armorVal >= 99.5f;
            bool hasHelmet = _wm != null && _wm.hasHelmet;
            bool hasKit = _wm != null && _wm.hasDefuseKit;
            bool isCT = _wm != null && _wm.playerTeam == PlayerTeam.CounterTerrorist;
            bool hasHE = _wm != null && _wm.HasHEGrenade;
            bool hasFlash = _wm != null && _wm.HasFlashGrenade;
            bool hasSmoke = _wm != null && _wm.HasSmokeGrenade;

            var primaryW = _wm != null ? _wm.weapons.Find(x => x.slotNumber == 1 && x.isPossessed) : null;
            string primaryName = primaryW != null ? primaryW.weaponName : string.Empty;

            for (int i = 0; i < _shopCards.Count; i++)
            {
                var c = _shopCards[i];
                bool owned = c.ItemId == 1 ? (hasM4 && primaryName.IndexOf("M4", System.StringComparison.OrdinalIgnoreCase) >= 0) :
                             (c.ItemId == 2 ? hasPistol :
                             (c.ItemId == 3 ? fullArmor :
                             (c.ItemId == 12 ? (fullArmor && hasHelmet) :
                             (c.ItemId == 13 ? hasKit :
                             (c.ItemId == 4 ? hasHE :
                             (c.ItemId == 5 ? hasFlash :
                             (c.ItemId == 6 ? hasSmoke :
                             (c.ItemId == 7 ? primaryName == "AK-47" :
                             (c.ItemId == 9 ? primaryName == "Remington 870" : primaryName == "L96A1")))))))));
                int effPrice = c.ItemId == 12 && _wm != null ? _wm.GetArmorHelmetBuyCost() : c.Price;
                bool allowTeam = c.ItemId != 13 || isCT;
                bool allowReplace = (c.ItemId == 1 || c.ItemId == 2 || c.ItemId == 7 || c.ItemId == 9 || c.ItemId == 10);
                bool boughtNadeLimit = !(mm != null && mm.IsTutorialMode) && _wm != null &&
                    ((c.ItemId == 4 && _wm.BoughtHEThisRound) ||
                     (c.ItemId == 5 && _wm.BoughtFlashThisRound) ||
                     (c.ItemId == 6 && _wm.BoughtSmokeThisRound));
                bool canBuy = allowTeam && money >= effPrice && !boughtNadeLimit && (!owned || allowReplace);
                bool canRefund = _wm != null && _wm.HasRefundablePurchase(c.ItemId);

                if (c.PriceLbl != null)
                {
                    if (c.ItemId == 13 && !isCT) c.PriceLbl.text = "Solo SWAT";
                    else if (!owned && boughtNadeLimit) c.PriceLbl.text = "1/ronda";
                    else c.PriceLbl.text = $"${effPrice}";
                }
                UpdateVisualShopCard(c, canBuy, owned, allowReplace, canRefund, armorVal);
            }

            int latestRefund = _wm != null ? _wm.GetLatestRefundableItemId() : -1;
            if (_buyUndoBtn != null)
            {
                bool hasUndo = latestRefund > 0;
                _buyUndoBtn.interactable = hasUndo;
                TacticalUIHelper.SetButtonTheme(_buyUndoBtn,
                    hasUndo ? new Color(0.18f, 0.24f, 0.20f, 0.95f) : new Color(0.10f, 0.12f, 0.14f, 0.75f),
                    new Color(0.26f, 0.34f, 0.28f, 1f),
                    new Color(0.12f, 0.16f, 0.14f, 1f));
                if (_buyUndoLbl != null)
                {
                    int refundPrice = _wm != null ? _wm.GetLatestRefundablePrice() : GetItemPrice(latestRefund);
                    _buyUndoLbl.text = hasUndo ? $"Devolver +${refundPrice} [Z]" : "Devolver [Z]";
                    _buyUndoLbl.color = hasUndo ? TacticalUIHelper.TextPrimary : TacticalUIHelper.TextMuted;
                }
            }

            if (_buyFeedbackLbl != null)
            {
                _buyFeedbackLbl.text = Time.time < _buyFeedbackUntil ? _buyFeedback : string.Empty;
            }
        }

        private static int GetItemPrice(int itemId)
        {
            switch (itemId)
            {
                case 1: return WeaponManager.PriceM4A1;
                case 2: return WeaponManager.PricePistol;
                case 3: return WeaponManager.PriceArmor;
                case 4: return WeaponManager.PriceHE;
                case 5: return WeaponManager.PriceFlash;
                case 6: return WeaponManager.PriceSmoke;
                case 7: return WeaponManager.PriceAKM;
                case 9: return WeaponManager.PriceRemington870;
                case 10: return WeaponManager.PriceL96A1;
                case 12: return WeaponManager.PriceArmorHelmet;
                case 13: return WeaponManager.PriceDefuseKit;
                default: return 0;
            }
        }

        private static void UpdateVisualShopCard(ShopCardUI c, bool canBuy, bool owned, bool allowReplace, bool canRefund, float armorVal)
        {
            bool damagedArmor = ((c.ItemId == 3 || c.ItemId == 12) && !owned && armorVal > 0.5f && armorVal < 99.5f);

            // CS2 visual language:
            // - Owned: dark translucent box + crisp white border + subtle dim silhouette
            // - Buyable: green-tinted card + bright mint-white silhouette
            // - Unaffordable: dark muted card + dim gray text/icon
            Color bg;
            Color hov;
            Color prs = new Color(0.09f, 0.20f, 0.13f, 0.96f);
            Color borderCol;
            Color iconCol;
            Color textCol;
            Color priceCol;

            if (owned)
            {
                bg = new Color(0.075f, 0.085f, 0.095f, 0.85f);
                hov = (canBuy && allowReplace) ? new Color(0.14f, 0.25f, 0.18f, 0.95f) : new Color(0.10f, 0.12f, 0.14f, 0.90f);
                borderCol = new Color(0.88f, 0.92f, 0.95f, 0.85f);
                iconCol = new Color(0.55f, 0.58f, 0.62f, 0.72f);
                textCol = new Color(0.75f, 0.78f, 0.82f, 1f);
                priceCol = new Color(0.75f, 0.78f, 0.82f, 1f);
            }
            else if (canBuy)
            {
                bg = new Color(0.15f, 0.34f, 0.20f, 0.88f);
                hov = new Color(0.24f, 0.52f, 0.30f, 0.96f);
                borderCol = new Color(0.45f, 0.78f, 0.52f, 0.35f);
                iconCol = new Color(0.86f, 0.98f, 0.88f, 1f);
                textCol = TacticalUIHelper.TextPrimary;
                priceCol = TacticalUIHelper.TextPrimary;
            }
            else
            {
                bg = new Color(0.08f, 0.095f, 0.11f, 0.76f);
                hov = new Color(0.10f, 0.12f, 0.14f, 0.82f);
                borderCol = new Color(1f, 1f, 1f, 0.08f);
                iconCol = new Color(0.42f, 0.45f, 0.48f, 0.55f);
                textCol = new Color(0.52f, 0.56f, 0.60f, 0.85f);
                priceCol = new Color(0.85f, 0.35f, 0.32f, 0.85f);
            }

            TacticalUIHelper.SetButtonTheme(c.CardBtn, bg, hov, prs);
            if (c.BorderImg != null) c.BorderImg.color = borderCol;
            if (c.IconImg != null) c.IconImg.color = iconCol;
            if (c.PriceLbl != null) c.PriceLbl.color = priceCol;
            if (c.TitleLbl != null)
            {
                c.TitleLbl.text = damagedArmor ? $"{c.BaseTitle} ({Mathf.RoundToInt(armorVal)}%)" : c.BaseTitle;
                c.TitleLbl.color = textCol;
            }
            if (c.KeyBadgeLbl != null) c.KeyBadgeLbl.color = textCol;
            if (c.RefundBtn != null) c.RefundBtn.gameObject.SetActive(canRefund);
        }

        private static void AddRowLabel(Transform parent, string text, float leftX, float topY)
        {
            var lbl = TacticalUIHelper.CreateLabel(parent, text, text, 22f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Left, true, false);
            PositionTopLeft(lbl.rectTransform, leftX, topY, 240f, 50f);
        }

        private static void PositionTopLeft(RectTransform rt, float x, float topY, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, topY);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void PositionTopCenter(RectTransform rt, float topY, float w, float h)
        {
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, topY);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void StretchFill(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void QuitGame()
        {
#if UNITY_EDITOR
            Time.timeScale = 1f;
            WeaponManager.IsGameMenuBlockingInput = false;
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
