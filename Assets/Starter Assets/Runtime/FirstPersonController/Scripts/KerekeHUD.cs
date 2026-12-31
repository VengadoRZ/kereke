using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StarterAssets
{
    /// <summary>
    /// KerekeHUD v4 - HUD táctica estilo Counter-Strike con uGUI + TextMeshPro SDF (sin pixelado).
    /// </summary>
    public class KerekeHUD : MonoBehaviour
    {
        public bool ForceShowScoreboardForTest { get; set; }

        private struct KillFeedRow
        {
            public GameObject Root;
            public UnityEngine.UI.Image Bg;
            public TextMeshProUGUI Label;
        }

        private struct ScoreboardRowUI
        {
            public GameObject Root;
            public UnityEngine.UI.Image Bg;
            public TextMeshProUGUI NameLbl;
            public TextMeshProUGUI WeaponLbl;
            public TextMeshProUGUI MoneyLbl;
            public TextMeshProUGUI KillsLbl;
            public TextMeshProUGUI AssistsLbl;
            public TextMeshProUGUI DeathsLbl;
            public TextMeshProUGUI DamageLbl;
            public TextMeshProUGUI MvpLbl;
        }

        private WeaponManager _wm;
        private FirstPersonController _fpc;

        private Canvas _canvas;
        private GameObject _centerContainer;

        // Radar & Site Markers
        private RectTransform _radarRect;
        private readonly List<UnityEngine.UI.Image> _radarBlips = new List<UnityEngine.UI.Image>();
        private TextMeshProUGUI _radarSiteALbl, _radarSiteBLbl;

        // Top Scoreboard & Banners (CS2 Compact Header + Player Pips)
        private TextMeshProUGUI _scoreTLbl, _scoreRoundLbl, _scoreCTLbl, _aliveSummaryLbl;
        private readonly List<UnityEngine.UI.Image> _topPipsT = new List<UnityEngine.UI.Image>();
        private readonly List<UnityEngine.UI.Image> _topPipsCT = new List<UnityEngine.UI.Image>();
        private GameObject _buyFreezeBannerObj, _bombPlantedBannerObj;
        private TextMeshProUGUI _buyFreezeTitleLbl, _buyFreezeSubLbl, _bombPlantedLbl;

        // Bottom Left ($Cash + Buy Hint)
        private GameObject _buyHintObj;
        private TextMeshProUGUI _buyHintLbl;
        private TextMeshProUGUI _moneyLbl;

        // Bottom Center (HP + Armor | Team Crest | Ammo)
        private UnityEngine.UI.Image _teamEmblemImg, _armorIconImg, _bulletIconImg, _hpBarFillImg;
        private TextMeshProUGUI _hpLbl, _armorLbl;
        private TextMeshProUGUI _timerCaptionLbl, _timerLbl;
        private TextMeshProUGUI _ammoClipLbl, _ammoDivLbl, _ammoResLbl;

        // Bottom Right (CS2 Weapon Stack: 1 Primary, 2 Pistol, 3 Knife, 4 Grenades, 5 C4)
        private GameObject _slot1Obj, _slot2Obj, _slot3Obj, _slot4Obj, _slot5Obj;
        private UnityEngine.UI.Image _slot1Icon, _slot2Icon, _slot3Icon, _slot5Icon;
        private TextMeshProUGUI _slot1Num, _slot1Name, _slot2Num, _slot2Name, _slot3Num, _slot4Num, _slot5Num;
        private readonly UnityEngine.UI.Image[] _nadeSlotIcons = new UnityEngine.UI.Image[3]; // 0=HE, 1=Flash, 2=Smoke
        private readonly TextMeshProUGUI[] _nadeSlotCountLbls = new TextMeshProUGUI[3];

        // Center Crosshair & Hitmarker
        private GameObject _crosshairObj, _hitmarkerObj;
        private RectTransform _chLeft, _chRight, _chTop, _chBottom, _chDot;
        private readonly UnityEngine.UI.Image[] _hmTicks = new UnityEngine.UI.Image[4];

        // Contextual Prompts & Bars
        private GameObject _promptObj, _progressObj;
        private TextMeshProUGUI _promptLbl, _progressLbl;
        private UnityEngine.UI.Image _progressFill;

        // Round Banner, Death & Damage FX
        private GameObject _roundBannerObj, _deathOverlayObj;
        private TextMeshProUGUI _roundBannerTitleLbl, _roundBannerSubLbl, _deathReportLbl;
        private UnityEngine.UI.Image _damageFlashImg;
        private UnityEngine.UI.Image _flashBlindImg;

        // Kill Feed (Top Right)
        private readonly List<KillFeedRow> _killFeedRows = new List<KillFeedRow>();

        // Directional Damage Indicators
        private readonly List<RectTransform> _damageIndicatorPivots = new List<RectTransform>();
        private readonly List<UnityEngine.UI.Image> _damageIndicatorBars = new List<UnityEngine.UI.Image>();

        // Spectator Banner
        private GameObject _spectatorBannerObj;
        private TextMeshProUGUI _spectatorTitleLbl, _spectatorSubLbl;

        // Tutorial Guide Panel
        private GameObject _tutorialPanelObj;
        private readonly List<(UnityEngine.UI.Image BoxBg, UnityEngine.UI.Image BoxBorder, UnityEngine.UI.Image CheckIcon, TextMeshProUGUI Label)> _tutorialRows =
            new List<(UnityEngine.UI.Image, UnityEngine.UI.Image, UnityEngine.UI.Image, TextMeshProUGUI)>();

        // Tab Scoreboard (12v12)
        private GameObject _scoreboardOverlayObj;
        private TextMeshProUGUI _sbScoreTLbl, _sbHeaderLbl, _sbScoreCTLbl;
        private readonly List<ScoreboardRowUI> _sbRowsT = new List<ScoreboardRowUI>();
        private readonly List<ScoreboardRowUI> _sbRowsCT = new List<ScoreboardRowUI>();

        private void Awake()
        {
            _wm = GetComponent<WeaponManager>();
            _fpc = GetComponent<FirstPersonController>();
            BuildHUD();
        }

        private void BuildHUD()
        {
            _canvas = TacticalUIHelper.CreateOverlayCanvas(transform, "HUDCanvas", 10);

            // Damage & Flashbang overlays (behind interactive/HUD or blinding full screen cleanly)
            _damageFlashImg = TacticalUIHelper.CreateImageRect(_canvas.transform, "DamageFlash", new Color(0.85f, 0.04f, 0.04f, 0f), null, false, false);
            Stretch(_damageFlashImg.rectTransform);
            _flashBlindImg = TacticalUIHelper.CreateImageRect(_canvas.transform, "FlashBlindOverlay", new Color(0.98f, 0.99f, 1f, 0f), null, false, false);
            Stretch(_flashBlindImg.rectTransform);

            // 1. TOP-LEFT RADAR (CS2 clean circle with A / B site markers)
            var radarImg = TacticalUIHelper.CreateImageRect(_canvas.transform, "Radar", new Color(1f, 1f, 1f, 0.92f), TacticalUIHelper.GetRadarCircleSprite(), false, false);
            _radarRect = radarImg.rectTransform;
            _radarRect.anchorMin = new Vector2(0f, 1f);
            _radarRect.anchorMax = new Vector2(0f, 1f);
            _radarRect.pivot = new Vector2(0f, 1f);
            _radarRect.anchoredPosition = new Vector2(20f, -16f);
            _radarRect.sizeDelta = new Vector2(162f, 162f);

            var centerDot = TacticalUIHelper.CreateImageRect(_radarRect, "PlayerDot", Color.white, TacticalUIHelper.GetSolidCircleSprite(), false, false);
            centerDot.rectTransform.sizeDelta = new Vector2(8f, 8f);

            _radarSiteALbl = TacticalUIHelper.CreateLabel(_radarRect, "SiteA", "A", 13f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Center, true, true);
            _radarSiteALbl.rectTransform.sizeDelta = new Vector2(20f, 20f);
            _radarSiteALbl.gameObject.SetActive(false);
            _radarSiteBLbl = TacticalUIHelper.CreateLabel(_radarRect, "SiteB", "B", 13f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Center, true, true);
            _radarSiteBLbl.rectTransform.sizeDelta = new Vector2(20f, 20f);
            _radarSiteBLbl.gameObject.SetActive(false);

            for (int i = 0; i < 16; i++)
            {
                var blip = TacticalUIHelper.CreateImageRect(_radarRect, $"Blip_{i}", TacticalUIHelper.HudGreen, TacticalUIHelper.GetSolidCircleSprite(), false, false);
                blip.rectTransform.sizeDelta = new Vector2(8f, 8f);
                blip.gameObject.SetActive(false);
                _radarBlips.Add(blip);
            }

            // 2. TOP-CENTER CS2 MATCH HEADER (Compact Timer/Score + Flanking Team Player Pips)
            var topHeader = TacticalUIHelper.CreateRect(_canvas.transform, "TopMatchHeader", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(760f, 76f));

            var centerScoreBox = TacticalUIHelper.CreateImageRect(topHeader, "CenterTimerScore", new Color(0.05f, 0.065f, 0.085f, 0.72f), TacticalUIHelper.GetRoundedSprite(), false, true);
            centerScoreBox.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            centerScoreBox.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            centerScoreBox.rectTransform.pivot = new Vector2(0.5f, 1f);
            centerScoreBox.rectTransform.anchoredPosition = Vector2.zero;
            centerScoreBox.rectTransform.sizeDelta = new Vector2(96f, 54f);

            _timerLbl = TacticalUIHelper.CreateLabel(centerScoreBox.transform, "TimerVal", "1:55", 22f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Center, true, true);
            _timerLbl.rectTransform.anchorMin = new Vector2(0f, 0.50f);
            _timerLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            _timerLbl.rectTransform.offsetMin = Vector2.zero;
            _timerLbl.rectTransform.offsetMax = new Vector2(0f, -2f);

            _timerCaptionLbl = TacticalUIHelper.CreateLabel(topHeader, "TimerCaption", "", 11f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Center, true, true);
            _timerCaptionLbl.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _timerCaptionLbl.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _timerCaptionLbl.rectTransform.pivot = new Vector2(0.5f, 1f);
            _timerCaptionLbl.rectTransform.anchoredPosition = new Vector2(0f, -68f);
            _timerCaptionLbl.rectTransform.sizeDelta = new Vector2(160f, 16f);

            _scoreTLbl = TacticalUIHelper.CreateLabel(centerScoreBox.transform, "ScoreT", "0", 19f, TacticalUIHelper.TeamTColor, TextAlignmentOptions.Center, true, true);
            _scoreTLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            _scoreTLbl.rectTransform.anchorMax = new Vector2(0.5f, 0.52f);
            _scoreTLbl.rectTransform.offsetMin = Vector2.zero;
            _scoreTLbl.rectTransform.offsetMax = Vector2.zero;

            _scoreCTLbl = TacticalUIHelper.CreateLabel(centerScoreBox.transform, "ScoreCT", "0", 19f, TacticalUIHelper.TeamCTColor, TextAlignmentOptions.Center, true, true);
            _scoreCTLbl.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            _scoreCTLbl.rectTransform.anchorMax = new Vector2(1f, 0.52f);
            _scoreCTLbl.rectTransform.offsetMin = Vector2.zero;
            _scoreCTLbl.rectTransform.offsetMax = Vector2.zero;

            _scoreRoundLbl = TacticalUIHelper.CreateLabel(topHeader, "AliveSummary", "5 vs 5", 13f, new Color(0.88f, 0.91f, 0.95f, 0.92f), TextAlignmentOptions.Center, true, true);
            _scoreRoundLbl.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _scoreRoundLbl.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _scoreRoundLbl.rectTransform.pivot = new Vector2(0.5f, 1f);
            _scoreRoundLbl.rectTransform.anchoredPosition = new Vector2(0f, -54f);
            _scoreRoundLbl.rectTransform.sizeDelta = new Vector2(120f, 16f);
            _aliveSummaryLbl = _scoreRoundLbl;

            for (int i = 0; i < 12; i++)
            {
                var pipT = TacticalUIHelper.CreateImageRect(topHeader, $"PipT_{i}", TacticalUIHelper.TeamTColor, TacticalUIHelper.GetRoundedSprite(), false, true);
                pipT.rectTransform.anchorMin = new Vector2(0.5f, 1f);
                pipT.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                pipT.rectTransform.pivot = new Vector2(1f, 1f);
                pipT.gameObject.SetActive(false);
                _topPipsT.Add(pipT);

                var pipCT = TacticalUIHelper.CreateImageRect(topHeader, $"PipCT_{i}", TacticalUIHelper.TeamCTColor, TacticalUIHelper.GetRoundedSprite(), false, true);
                pipCT.rectTransform.anchorMin = new Vector2(0.5f, 1f);
                pipCT.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                pipCT.rectTransform.pivot = new Vector2(0f, 1f);
                pipCT.gameObject.SetActive(false);
                _topPipsCT.Add(pipCT);
            }

            // 3. TOP-RIGHT KILL FEED (clean transparent rows)
            for (int i = 0; i < 5; i++)
            {
                var kfBg = TacticalUIHelper.CreateImageRect(_canvas.transform, $"KillFeed_{i}", new Color(0.03f, 0.04f, 0.06f, 0.52f), TacticalUIHelper.GetRoundedSprite(), false, true);
                kfBg.rectTransform.anchorMin = new Vector2(1f, 1f);
                kfBg.rectTransform.anchorMax = new Vector2(1f, 1f);
                kfBg.rectTransform.pivot = new Vector2(1f, 1f);
                kfBg.rectTransform.anchoredPosition = new Vector2(-22f, -14f - i * 28f);
                kfBg.rectTransform.sizeDelta = new Vector2(400f, 24f);
                var kfLbl = TacticalUIHelper.CreateLabel(kfBg.transform, "Lbl", "", 14f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Right, true, true);
                kfLbl.richText = true;
                kfLbl.textWrappingMode = TextWrappingModes.NoWrap;
                kfLbl.overflowMode = TextOverflowModes.Truncate;
                kfLbl.rectTransform.anchorMin = Vector2.zero;
                kfLbl.rectTransform.anchorMax = Vector2.one;
                kfLbl.rectTransform.offsetMin = new Vector2(10f, 0f);
                kfLbl.rectTransform.offsetMax = new Vector2(-10f, 0f);
                kfBg.gameObject.SetActive(false);
                _killFeedRows.Add(new KillFeedRow { Root = kfBg.gameObject, Bg = kfBg, Label = kfLbl });
            }

            // 4. BOTTOM-LEFT: CLEAN $CASH + SUBTLE BUY HINT (NO BOXES)
            var buyHintRoot = TacticalUIHelper.CreateRect(_canvas.transform, "BuyHint", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(28f, 62f), new Vector2(380f, 24f));
            _buyHintObj = buyHintRoot.gameObject;
            _buyHintLbl = TacticalUIHelper.CreateLabel(buyHintRoot, "BuyHintLbl", "[B] Tienda  •  [G] Soltar", 15f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Left, true, true);
            Stretch(_buyHintLbl.rectTransform);

            _moneyLbl = TacticalUIHelper.CreateLabel(_canvas.transform, "MoneyLbl", "$800", 30f, new Color(0.76f, 0.96f, 0.48f, 1f), TextAlignmentOptions.Left, true, true);
            _moneyLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            _moneyLbl.rectTransform.anchorMax = new Vector2(0f, 0f);
            _moneyLbl.rectTransform.pivot = new Vector2(0f, 0f);
            _moneyLbl.rectTransform.anchoredPosition = new Vector2(28f, 20f);
            _moneyLbl.rectTransform.sizeDelta = new Vector2(200f, 36f);

            // 5. BOTTOM-CENTER: ARMOR + HP | TEAM CREST | CLIP | RESERVE + BULLET (CS2 STYLE)
            var bottomCenter = TacticalUIHelper.CreateRect(_canvas.transform, "BottomCenterCS2", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(540f, 64f));

            _teamEmblemImg = TacticalUIHelper.CreateImageRect(bottomCenter, "TeamEmblem", Color.white, TacticalUIHelper.GetTeamEmblemSprite(true), false, false);
            _teamEmblemImg.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            _teamEmblemImg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _teamEmblemImg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _teamEmblemImg.rectTransform.anchoredPosition = new Vector2(0f, 2f);
            _teamEmblemImg.rectTransform.sizeDelta = new Vector2(52f, 52f);

            _armorIconImg = TacticalUIHelper.CreateImageRect(bottomCenter, "ArmorIcon", TacticalUIHelper.TeamTColor, TacticalUIHelper.GetArmorShieldSprite(), false, false);
            _armorIconImg.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            _armorIconImg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _armorIconImg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _armorIconImg.rectTransform.anchoredPosition = new Vector2(-186f, 2f);
            _armorIconImg.rectTransform.sizeDelta = new Vector2(20f, 20f);

            _armorLbl = TacticalUIHelper.CreateLabel(bottomCenter, "ArmorLbl", "0", 22f, TacticalUIHelper.TeamTColor, TextAlignmentOptions.Left, true, true);
            _armorLbl.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            _armorLbl.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _armorLbl.rectTransform.pivot = new Vector2(0f, 0.5f);
            _armorLbl.rectTransform.anchoredPosition = new Vector2(-171f, 1f);
            _armorLbl.rectTransform.sizeDelta = new Vector2(52f, 28f);

            _hpLbl = TacticalUIHelper.CreateLabel(bottomCenter, "HPLbl", "100", 40f, TacticalUIHelper.TeamTColor, TextAlignmentOptions.Right, true, true);
            _hpLbl.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            _hpLbl.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _hpLbl.rectTransform.pivot = new Vector2(1f, 0.5f);
            _hpLbl.rectTransform.anchoredPosition = new Vector2(-42f, 5f);
            _hpLbl.rectTransform.sizeDelta = new Vector2(96f, 44f);

            var hpBarBg = TacticalUIHelper.CreateImageRect(bottomCenter, "HPBarBg", new Color(0f, 0f, 0f, 0.45f), TacticalUIHelper.GetPillSprite(), false, true);
            hpBarBg.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            hpBarBg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            hpBarBg.rectTransform.pivot = new Vector2(1f, 0.5f);
            hpBarBg.rectTransform.anchoredPosition = new Vector2(-42f, -20f);
            hpBarBg.rectTransform.sizeDelta = new Vector2(82f, 4f);

            _hpBarFillImg = TacticalUIHelper.CreateImageRect(hpBarBg.transform, "HPBarFill", TacticalUIHelper.TeamTColor, TacticalUIHelper.GetPillSprite(), false, true);
            _hpBarFillImg.rectTransform.anchorMin = Vector2.zero;
            _hpBarFillImg.rectTransform.anchorMax = Vector2.one;
            _hpBarFillImg.rectTransform.pivot = new Vector2(0f, 0.5f);
            _hpBarFillImg.rectTransform.offsetMin = Vector2.zero;
            _hpBarFillImg.rectTransform.offsetMax = Vector2.zero;

            _ammoClipLbl = TacticalUIHelper.CreateLabel(bottomCenter, "Clip", "12", 40f, TacticalUIHelper.TeamTColor, TextAlignmentOptions.Right, true, true);
            _ammoClipLbl.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            _ammoClipLbl.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _ammoClipLbl.rectTransform.pivot = new Vector2(1f, 0.5f);
            _ammoClipLbl.rectTransform.anchoredPosition = new Vector2(106f, 4f);
            _ammoClipLbl.rectTransform.sizeDelta = new Vector2(68f, 44f);

            _ammoDivLbl = TacticalUIHelper.CreateLabel(bottomCenter, "Div", "|", 22f, new Color(0.85f, 0.88f, 0.92f, 0.5f), TextAlignmentOptions.Center, true, true);
            _ammoDivLbl.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            _ammoDivLbl.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _ammoDivLbl.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _ammoDivLbl.rectTransform.anchoredPosition = new Vector2(114f, 2f);
            _ammoDivLbl.rectTransform.sizeDelta = new Vector2(14f, 30f);

            _ammoResLbl = TacticalUIHelper.CreateLabel(bottomCenter, "Reserve", "48", 24f, new Color(0.90f, 0.92f, 0.96f, 0.88f), TextAlignmentOptions.Left, true, true);
            _ammoResLbl.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            _ammoResLbl.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _ammoResLbl.rectTransform.pivot = new Vector2(0f, 0.5f);
            _ammoResLbl.rectTransform.anchoredPosition = new Vector2(124f, 2f);
            _ammoResLbl.rectTransform.sizeDelta = new Vector2(88f, 32f);

            _bulletIconImg = TacticalUIHelper.CreateImageRect(bottomCenter, "BulletIcon", TacticalUIHelper.TeamTColor, TacticalUIHelper.GetBulletIconSprite(), false, false);
            _bulletIconImg.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            _bulletIconImg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _bulletIconImg.rectTransform.pivot = new Vector2(0f, 0.5f);
            _bulletIconImg.rectTransform.anchoredPosition = new Vector2(174f, 2f);
            _bulletIconImg.rectTransform.sizeDelta = new Vector2(18f, 18f);

            // 6. BOTTOM-RIGHT: STACKED WEAPON INVENTORY SILHOUETTES (CS2 STYLE)
            var stackRoot = TacticalUIHelper.CreateRect(_canvas.transform, "WeaponStackCS2", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-22f, 18f), new Vector2(210f, 248f));
            BuildWeaponSlotRow(stackRoot, "Slot1", 196f, 118f, 44f, "1", out _slot1Obj, out _slot1Icon, out _slot1Num, out _slot1Name);
            BuildWeaponSlotRow(stackRoot, "Slot2", 142f, 84f, 36f, "2", out _slot2Obj, out _slot2Icon, out _slot2Num, out _slot2Name);
            BuildWeaponSlotRow(stackRoot, "Slot3", 92f, 92f, 30f, "3", out _slot3Obj, out _slot3Icon, out _slot3Num, out _);

            // Slot 4: Grenades row (horizontal icons for HE / Flash / Smoke)
            var slot4Rt = TacticalUIHelper.CreateRect(stackRoot, "Slot4_Grenades", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0f, 48f), new Vector2(160f, 36f));
            _slot4Obj = slot4Rt.gameObject;
            _slot4Num = TacticalUIHelper.CreateLabel(slot4Rt, "Num", "4", 12f, Color.white, TextAlignmentOptions.Right, true, true);
            _slot4Num.rectTransform.anchorMin = new Vector2(1f, 1f);
            _slot4Num.rectTransform.anchorMax = new Vector2(1f, 1f);
            _slot4Num.rectTransform.pivot = new Vector2(1f, 1f);
            _slot4Num.rectTransform.anchoredPosition = Vector2.zero;
            _slot4Num.rectTransform.sizeDelta = new Vector2(16f, 14f);
            int[] nadeShopIds = { 4, 5, 6 };
            for (int i = 0; i < 3; i++)
            {
                var ni = TacticalUIHelper.CreateImageRect(slot4Rt, $"Nade_{i}", Color.white, TacticalUIHelper.GetShopIconSprite(nadeShopIds[i]), false, false);
                ni.preserveAspect = true;
                ni.rectTransform.anchorMin = new Vector2(1f, 0.5f);
                ni.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                ni.rectTransform.pivot = new Vector2(1f, 0.5f);
                ni.rectTransform.anchoredPosition = new Vector2(-14f - i * 36f, 0f);
                ni.rectTransform.sizeDelta = new Vector2(30f, 30f);
                _nadeSlotIcons[i] = ni;

                var cntLbl = TacticalUIHelper.CreateLabel(ni.transform, "Count", "x2", 11f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.BottomRight, true, true);
                cntLbl.rectTransform.anchorMin = Vector2.zero;
                cntLbl.rectTransform.anchorMax = Vector2.one;
                cntLbl.rectTransform.offsetMin = Vector2.zero;
                cntLbl.rectTransform.offsetMax = new Vector2(2f, -1f);
                cntLbl.gameObject.SetActive(false);
                _nadeSlotCountLbls[i] = cntLbl;
            }

            // Slot 5: C4 Bomb
            var slot5Rt = TacticalUIHelper.CreateRect(stackRoot, "Slot5_C4", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0f, 4f), new Vector2(64f, 38f));
            _slot5Obj = slot5Rt.gameObject;
            _slot5Num = TacticalUIHelper.CreateLabel(slot5Rt, "Num", "5", 12f, Color.white, TextAlignmentOptions.Right, true, true);
            _slot5Num.rectTransform.anchorMin = new Vector2(1f, 1f);
            _slot5Num.rectTransform.anchorMax = new Vector2(1f, 1f);
            _slot5Num.rectTransform.pivot = new Vector2(1f, 1f);
            _slot5Num.rectTransform.anchoredPosition = Vector2.zero;
            _slot5Num.rectTransform.sizeDelta = new Vector2(16f, 14f);
            _slot5Icon = TacticalUIHelper.CreateImageRect(slot5Rt, "Icon", Color.white, TacticalUIHelper.GetC4IconSprite(), false, false);
            _slot5Icon.preserveAspect = true;
            _slot5Icon.rectTransform.anchorMin = new Vector2(1f, 0.5f);
            _slot5Icon.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            _slot5Icon.rectTransform.pivot = new Vector2(1f, 0.5f);
            _slot5Icon.rectTransform.anchoredPosition = new Vector2(-12f, 0f);
            _slot5Icon.rectTransform.sizeDelta = new Vector2(34f, 34f);

            // 7. CENTER CONTAINER (hidden while BuyMenu / other modal screens are open)
            var centerRoot = TacticalUIHelper.CreateRect(_canvas.transform, "CenterLayer", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _centerContainer = centerRoot.gameObject;

            BuildCenterElements(centerRoot);
            BuildScoreboardOverlay(centerRoot);
        }

        private void BuildCenterElements(RectTransform centerRoot)
        {
            // Buy Freeze Banner below scoreboard
            var freezeCard = TacticalUIHelper.CreatePanelCard(centerRoot, "BuyFreezeBanner", new Vector2(620f, 78f), TacticalUIHelper.HudPillBg, TacticalUIHelper.GoldAccent, false);
            _buyFreezeBannerObj = freezeCard.gameObject;
            freezeCard.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            freezeCard.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            freezeCard.rectTransform.pivot = new Vector2(0.5f, 1f);
            freezeCard.rectTransform.anchoredPosition = new Vector2(0f, -84f);

            _buyFreezeTitleLbl = TacticalUIHelper.CreateLabel(freezeCard.transform, "FreezeTitle", "FASE DE COMPRA — 0:40", 24f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Center, true, true);
            _buyFreezeTitleLbl.rectTransform.anchorMin = new Vector2(0f, 1f);
            _buyFreezeTitleLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            _buyFreezeTitleLbl.rectTransform.pivot = new Vector2(0.5f, 1f);
            _buyFreezeTitleLbl.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            _buyFreezeTitleLbl.rectTransform.sizeDelta = new Vector2(0f, 32f);

            _buyFreezeSubLbl = TacticalUIHelper.CreateLabel(freezeCard.transform, "FreezeSub", "Pulsa [B] Tienda  •  [G] Tirar arma  •  [Enter] Iniciar ronda ya", 18f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Center, false, true);
            _buyFreezeSubLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            _buyFreezeSubLbl.rectTransform.anchorMax = new Vector2(1f, 0f);
            _buyFreezeSubLbl.rectTransform.pivot = new Vector2(0.5f, 0f);
            _buyFreezeSubLbl.rectTransform.anchoredPosition = new Vector2(0f, 8f);
            _buyFreezeSubLbl.rectTransform.sizeDelta = new Vector2(0f, 26f);

            // Bomb planted alert
            var bombAlert = TacticalUIHelper.CreateImageRect(centerRoot, "BombAlert", new Color(0.28f, 0.04f, 0.04f, 0.85f), TacticalUIHelper.GetRoundedSprite(), false, true);
            _bombPlantedBannerObj = bombAlert.gameObject;
            bombAlert.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            bombAlert.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            bombAlert.rectTransform.pivot = new Vector2(0.5f, 1f);
            bombAlert.rectTransform.anchoredPosition = new Vector2(0f, -84f);
            bombAlert.rectTransform.sizeDelta = new Vector2(280f, 40f);
            _bombPlantedLbl = TacticalUIHelper.CreateLabel(bombAlert.transform, "BombText", "¡C4 PLANTADA!", 22f, TacticalUIHelper.HudRed, TextAlignmentOptions.Center, true, true);
            Stretch(_bombPlantedLbl.rectTransform);

            // Crosshair
            TacticalUIHelper.EnsureCrosshairPrefsLoaded();
            var chRoot = TacticalUIHelper.CreateRect(centerRoot, "Crosshair", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(88f, 88f));
            _crosshairObj = chRoot.gameObject;
            _chLeft = CreateCrosshairTick(chRoot, "CH_L", 12f, 3f);
            _chRight = CreateCrosshairTick(chRoot, "CH_R", 12f, 3f);
            _chTop = CreateCrosshairTick(chRoot, "CH_T", 3f, 12f);
            _chBottom = CreateCrosshairTick(chRoot, "CH_B", 3f, 12f);
            _chDot = CreateCrosshairTick(chRoot, "CH_Dot", 4f, 4f);

            // Hitmarker
            var hmRoot = TacticalUIHelper.CreateRect(centerRoot, "Hitmarker", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(48f, 48f));
            _hitmarkerObj = hmRoot.gameObject;
            Vector2[] hmPos = { new Vector2(-10, 10), new Vector2(10, 10), new Vector2(-10, -10), new Vector2(10, -10) };
            float[] hmAng = { -45f, 45f, 45f, -45f };
            for (int i = 0; i < 4; i++)
            {
                var tick = TacticalUIHelper.CreateImageRect(hmRoot, $"HM_{i}", Color.white, null, false, false);
                tick.rectTransform.sizeDelta = new Vector2(11f, 2.5f);
                tick.rectTransform.anchoredPosition = hmPos[i];
                tick.rectTransform.localRotation = Quaternion.Euler(0f, 0f, hmAng[i]);
                _hmTicks[i] = tick;
            }

            // Center prompt ([E] Pickup / Defuse)
            var prPill = TacticalUIHelper.CreateImageRect(centerRoot, "CenterPrompt", TacticalUIHelper.HudPillBg, TacticalUIHelper.GetRoundedSprite(), false, true);
            _promptObj = prPill.gameObject;
            prPill.rectTransform.anchoredPosition = new Vector2(0f, -190f);
            prPill.rectTransform.sizeDelta = new Vector2(540f, 44f);
            _promptLbl = TacticalUIHelper.CreateLabel(prPill.transform, "PromptLbl", "", 21f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Center, true, true);
            Stretch(_promptLbl.rectTransform);

            // Plant / Defuse bar
            var barBg = TacticalUIHelper.CreateImageRect(centerRoot, "ProgressBar", TacticalUIHelper.HudPillBg, TacticalUIHelper.GetRoundedSprite(), false, true);
            _progressObj = barBg.gameObject;
            barBg.rectTransform.anchoredPosition = new Vector2(0f, -120f);
            barBg.rectTransform.sizeDelta = new Vector2(360f, 34f);

            _progressLbl = TacticalUIHelper.CreateLabel(barBg.transform, "ProgressTitle", "PLANTANDO...", 18f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Center, true, true);
            _progressLbl.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _progressLbl.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _progressLbl.rectTransform.pivot = new Vector2(0.5f, 0f);
            _progressLbl.rectTransform.anchoredPosition = new Vector2(0f, 6f);
            _progressLbl.rectTransform.sizeDelta = new Vector2(340f, 26f);

            _progressFill = TacticalUIHelper.CreateImageRect(barBg.transform, "Fill", TacticalUIHelper.GoldAccent, TacticalUIHelper.GetRoundedSprite(), false, true);
            _progressFill.rectTransform.anchorMin = new Vector2(0f, 0f);
            _progressFill.rectTransform.anchorMax = new Vector2(1f, 1f);
            _progressFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            _progressFill.rectTransform.offsetMin = new Vector2(4f, 4f);
            _progressFill.rectTransform.offsetMax = new Vector2(-4f, -4f);

            // Weapon Switch Bar removed in favor of persistent bottom-right CS2 weapon inventory stack

            // Round Banner
            var rBanner = TacticalUIHelper.CreatePanelCard(centerRoot, "RoundBanner", new Vector2(920f, 138f), new Color(0.03f, 0.05f, 0.07f, 0.88f), TacticalUIHelper.PanelBorder, false);
            _roundBannerObj = rBanner.gameObject;
            rBanner.rectTransform.anchoredPosition = new Vector2(0f, 175f);

            _roundBannerTitleLbl = TacticalUIHelper.CreateLabel(rBanner.transform, "BannerTitle", "", 34f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Center, true, true);
            _roundBannerTitleLbl.textWrappingMode = TextWrappingModes.Normal;
            _roundBannerTitleLbl.enableAutoSizing = true;
            _roundBannerTitleLbl.fontSizeMin = 24f;
            _roundBannerTitleLbl.fontSizeMax = 34f;
            _roundBannerTitleLbl.rectTransform.anchorMin = new Vector2(0f, 0.50f);
            _roundBannerTitleLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            _roundBannerTitleLbl.rectTransform.offsetMin = new Vector2(26f, 0f);
            _roundBannerTitleLbl.rectTransform.offsetMax = new Vector2(-26f, -10f);

            _roundBannerSubLbl = TacticalUIHelper.CreateLabel(rBanner.transform, "BannerSub", "", 20f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Center, false, true);
            _roundBannerSubLbl.textWrappingMode = TextWrappingModes.Normal;
            _roundBannerSubLbl.enableAutoSizing = true;
            _roundBannerSubLbl.fontSizeMin = 14f;
            _roundBannerSubLbl.fontSizeMax = 20f;
            _roundBannerSubLbl.lineSpacing = 3f;
            _roundBannerSubLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            _roundBannerSubLbl.rectTransform.anchorMax = new Vector2(1f, 0.52f);
            _roundBannerSubLbl.rectTransform.offsetMin = new Vector2(26f, 10f);
            _roundBannerSubLbl.rectTransform.offsetMax = new Vector2(-26f, -2f);

            // Death Overlay (only while falling before spectator takes over)
            var deathBg = TacticalUIHelper.CreateImageRect(centerRoot, "DeathOverlay", new Color(0.18f, 0f, 0f, 0.34f), null, false, false);
            _deathOverlayObj = deathBg.gameObject;
            Stretch(deathBg.rectTransform);
            var dTitle = TacticalUIHelper.CreateLabel(deathBg.transform, "DeathTitle", "HAS MUERTO", 48f, TacticalUIHelper.HudRed, TextAlignmentOptions.Center, true, true);
            dTitle.rectTransform.anchoredPosition = new Vector2(0f, 40f);
            dTitle.rectTransform.sizeDelta = new Vector2(860f, 56f);
            _deathReportLbl = TacticalUIHelper.CreateLabel(deathBg.transform, "DeathReport", "", 22f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Center, true, true);
            _deathReportLbl.rectTransform.anchoredPosition = new Vector2(0f, -12f);
            _deathReportLbl.rectTransform.sizeDelta = new Vector2(960f, 34f);
            var dSub = TacticalUIHelper.CreateLabel(deathBg.transform, "DeathSub", "Activando cámara espectador...", 20f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Center, false, true);
            dSub.rectTransform.anchoredPosition = new Vector2(0f, -52f);
            dSub.rectTransform.sizeDelta = new Vector2(600f, 32f);

            // Spectator Banner (bottom center, above round timer)
            var specCard = TacticalUIHelper.CreatePanelCard(centerRoot, "SpectatorBanner", new Vector2(760f, 84f), TacticalUIHelper.HudPillBg, TacticalUIHelper.PanelBorder, false);
            _spectatorBannerObj = specCard.gameObject;
            specCard.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            specCard.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            specCard.rectTransform.pivot = new Vector2(0.5f, 0f);
            specCard.rectTransform.anchoredPosition = new Vector2(0f, 108f);
            _spectatorTitleLbl = TacticalUIHelper.CreateLabel(specCard.transform, "SpecTitle", "ESPECTANDO A:", 21f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Center, true, true);
            _spectatorTitleLbl.rectTransform.anchorMin = new Vector2(0f, 0.56f);
            _spectatorTitleLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            _spectatorTitleLbl.rectTransform.offsetMin = new Vector2(14f, 0f);
            _spectatorTitleLbl.rectTransform.offsetMax = new Vector2(-14f, -4f);
            _spectatorSubLbl = TacticalUIHelper.CreateLabel(specCard.transform, "SpecSub", "Click Izq / Der: Cambiar objetivo", 15f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Center, false, true);
            _spectatorSubLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            _spectatorSubLbl.rectTransform.anchorMax = new Vector2(1f, 0.58f);
            _spectatorSubLbl.rectTransform.offsetMin = new Vector2(14f, 4f);
            _spectatorSubLbl.rectTransform.offsetMax = new Vector2(-14f, 0f);
            _spectatorBannerObj.SetActive(false);

            // Directional Damage Indicators (up to 4 simultaneous arcs around crosshair)
            var dmgIndRoot = TacticalUIHelper.CreateRect(centerRoot, "DirectionalDamageRoot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 300f));
            for (int i = 0; i < 4; i++)
            {
                var pivot = TacticalUIHelper.CreateRect(dmgIndRoot, $"DmgInd_{i}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(20f, 20f));
                var bar = TacticalUIHelper.CreateImageRect(pivot, "Chevron", new Color(0.96f, 0.14f, 0.12f, 0f), TacticalUIHelper.GetRoundedSprite(), false, false);
                bar.rectTransform.anchoredPosition = new Vector2(0f, 118f);
                bar.rectTransform.sizeDelta = new Vector2(54f, 11f);
                pivot.gameObject.SetActive(false);
                _damageIndicatorPivots.Add(pivot);
                _damageIndicatorBars.Add(bar);
            }
        }

        private void BuildScoreboardOverlay(RectTransform centerRoot)
        {
            var sbCard = TacticalUIHelper.CreatePanelCard(centerRoot, "TabScoreboard", new Vector2(1260f, 660f), new Color(0.05f, 0.07f, 0.10f, 0.98f), TacticalUIHelper.GoldAccent, false);
            _scoreboardOverlayObj = sbCard.gameObject;

            var header = TacticalUIHelper.CreateImageRect(sbCard.transform, "SB_Header", TacticalUIHelper.PanelHeaderBg, TacticalUIHelper.GetRoundedSprite(), false, true);
            header.rectTransform.anchorMin = new Vector2(0f, 1f);
            header.rectTransform.anchorMax = new Vector2(1f, 1f);
            header.rectTransform.pivot = new Vector2(0.5f, 1f);
            header.rectTransform.anchoredPosition = new Vector2(0f, -2f);
            header.rectTransform.sizeDelta = new Vector2(-4f, 56f);

            _sbScoreTLbl = TacticalUIHelper.CreateLabel(header.transform, "SBT", "TERRORISTAS  0", 24f, TacticalUIHelper.TeamTColor, TextAlignmentOptions.Left, true, false);
            _sbScoreTLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            _sbScoreTLbl.rectTransform.anchorMax = new Vector2(0.35f, 1f);
            _sbScoreTLbl.rectTransform.offsetMin = new Vector2(22f, 0f);
            _sbScoreTLbl.rectTransform.offsetMax = Vector2.zero;

            _sbHeaderLbl = TacticalUIHelper.CreateLabel(header.transform, "SBCenter", "MARCADOR [TAB]  •  RONDA 1", 21f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Center, true, false);
            _sbHeaderLbl.rectTransform.anchorMin = new Vector2(0.30f, 0f);
            _sbHeaderLbl.rectTransform.anchorMax = new Vector2(0.70f, 1f);
            _sbHeaderLbl.rectTransform.offsetMin = Vector2.zero;
            _sbHeaderLbl.rectTransform.offsetMax = Vector2.zero;

            _sbScoreCTLbl = TacticalUIHelper.CreateLabel(header.transform, "SBCT", "0  POLICÍAS SWAT", 24f, TacticalUIHelper.TeamCTColor, TextAlignmentOptions.Right, true, false);
            _sbScoreCTLbl.rectTransform.anchorMin = new Vector2(0.65f, 0f);
            _sbScoreCTLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            _sbScoreCTLbl.rectTransform.offsetMin = Vector2.zero;
            _sbScoreCTLbl.rectTransform.offsetMax = new Vector2(-22f, 0f);

            BuildScoreboardColumnHeader(sbCard.transform, 24f, "TERRORISTAS", TacticalUIHelper.TeamTColor);
            BuildScoreboardColumnHeader(sbCard.transform, 644f, "POLICÍAS SWAT", TacticalUIHelper.TeamCTColor);

            for (int i = 0; i < 12; i++)
            {
                _sbRowsT.Add(CreateScoreboardRow(sbCard.transform, $"T_Row_{i}", 24f, -100f - i * 44f));
                _sbRowsCT.Add(CreateScoreboardRow(sbCard.transform, $"CT_Row_{i}", 644f, -100f - i * 44f));
            }

            _scoreboardOverlayObj.SetActive(false);
            BuildTutorialGuidePanel();
        }

        private void BuildTutorialGuidePanel()
        {
            _tutorialRows.Clear();
            var panel = TacticalUIHelper.CreatePanelCard(
                _canvas.transform,
                "TutorialGuidePanel",
                new Vector2(364f, 396f),
                new Color(0.055f, 0.072f, 0.100f, 0.88f),
                new Color(0.92f, 0.72f, 0.24f, 0.72f),
                false);
            panel.rectTransform.anchorMin = new Vector2(0f, 1f);
            panel.rectTransform.anchorMax = new Vector2(0f, 1f);
            panel.rectTransform.pivot = new Vector2(0f, 1f);
            panel.rectTransform.anchoredPosition = new Vector2(20f, -190f);
            _tutorialPanelObj = panel.gameObject;

            var hdrBg = TacticalUIHelper.CreateImageRect(panel.transform, "TutHdrBg", TacticalUIHelper.PanelHeaderBg, TacticalUIHelper.GetRoundedSprite(), false, true);
            hdrBg.rectTransform.anchorMin = new Vector2(0f, 1f);
            hdrBg.rectTransform.anchorMax = new Vector2(1f, 1f);
            hdrBg.rectTransform.pivot = new Vector2(0.5f, 1f);
            hdrBg.rectTransform.anchoredPosition = new Vector2(0f, -2f);
            hdrBg.rectTransform.sizeDelta = new Vector2(-4f, 34f);

            var hdr = TacticalUIHelper.CreateLabel(hdrBg.transform, "TutHdr", "TUTORIAL DE COMBATE", 15f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Left, true, false);
            hdr.rectTransform.anchorMin = Vector2.zero;
            hdr.rectTransform.anchorMax = Vector2.one;
            hdr.rectTransform.offsetMin = new Vector2(14f, 0f);
            hdr.rectTransform.offsetMax = new Vector2(-12f, 0f);
            hdr.alignment = TextAlignmentOptions.MidlineLeft;

            var controls = TacticalUIHelper.CreateLabel(panel.transform, "TutControls",
                "<b>Controles básicos:</b>\n" +
                "• <b>WASD</b>: Moverse  |  <b>Espacio</b>: Saltar\n" +
                "• <b>Ctrl</b>: Agacharse  |  <b>Shift</b>: Sigilo\n" +
                "• <b>Click Izq.</b>: Disparar  |  <b>Click Der.</b>: Mira\n" +
                "• <b>R</b>: Recargar  |  <b>1</b> Principal  <b>2</b> Pistola  <b>3</b> Cuchillo\n" +
                "• <b>4</b>: Granadas (pulsa otra vez para Humo)\n" +
                "• <b>B</b>: Tienda libre (AK-47, M4, Escopeta, Franco)\n" +
                "• <b>Esc</b>: Pausa / Volver al menú",
                12.5f, new Color(0.88f, 0.92f, 0.96f, 0.96f), TextAlignmentOptions.TopLeft, false, false);
            controls.richText = true;
            controls.rectTransform.anchorMin = new Vector2(0f, 1f);
            controls.rectTransform.anchorMax = new Vector2(1f, 1f);
            controls.rectTransform.pivot = new Vector2(0.5f, 1f);
            controls.rectTransform.anchoredPosition = new Vector2(0f, -44f);
            controls.rectTransform.sizeDelta = new Vector2(-26f, 160f);

            var sep = TacticalUIHelper.CreateImageRect(panel.transform, "TutSep", new Color(1f, 1f, 1f, 0.12f), null, false, false);
            sep.rectTransform.anchorMin = new Vector2(0f, 1f);
            sep.rectTransform.anchorMax = new Vector2(1f, 1f);
            sep.rectTransform.pivot = new Vector2(0.5f, 1f);
            sep.rectTransform.anchoredPosition = new Vector2(0f, -206f);
            sep.rectTransform.sizeDelta = new Vector2(-26f, 1f);

            var tasksHdr = TacticalUIHelper.CreateLabel(panel.transform, "TutTasksHdr", "Pruebas prácticas:", 13.5f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.MidlineLeft, true, false);
            tasksHdr.rectTransform.anchorMin = new Vector2(0f, 1f);
            tasksHdr.rectTransform.anchorMax = new Vector2(1f, 1f);
            tasksHdr.rectTransform.pivot = new Vector2(0.5f, 1f);
            tasksHdr.rectTransform.anchoredPosition = new Vector2(0f, -212f);
            tasksHdr.rectTransform.sizeDelta = new Vector2(-26f, 22f);

            string[] taskLabels =
            {
                "Muévete (WASD)",
                "Dispara tu arma (Click Izq.)",
                "Cambia de arma (1 / 2 / 3 / 4)",
                "Lanza una granada de humo (4 + Click)",
                "Abre la tienda [B] y prueba armas",
                "Elimina un bot de práctica"
            };

            Sprite checkSprite = TacticalUIHelper.GetCheckmarkSprite();
            for (int i = 0; i < taskLabels.Length; i++)
            {
                var rowRt = TacticalUIHelper.CreateRect(
                    panel.transform, $"TutTaskRow_{i}",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -236f - i * 25f), new Vector2(-26f, 22f));

                var boxBg = TacticalUIHelper.CreateImageRect(
                    rowRt, "CheckBox",
                    new Color(0.09f, 0.12f, 0.17f, 0.96f),
                    TacticalUIHelper.GetRoundedSprite(), false, true);
                boxBg.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                boxBg.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                boxBg.rectTransform.pivot = new Vector2(0f, 0.5f);
                boxBg.rectTransform.anchoredPosition = new Vector2(0f, 0f);
                boxBg.rectTransform.sizeDelta = new Vector2(18f, 18f);

                var boxBorder = TacticalUIHelper.CreateImageRect(
                    boxBg.transform, "CheckBorder",
                    new Color(0.42f, 0.49f, 0.58f, 0.75f),
                    TacticalUIHelper.GetBorderFrameSprite(), false, true);
                Stretch(boxBorder.rectTransform);

                var checkIcon = TacticalUIHelper.CreateImageRect(
                    boxBg.transform, "CheckMark",
                    new Color(0.55f, 1.00f, 0.58f, 1f),
                    checkSprite, false, false);
                checkIcon.preserveAspect = true;
                checkIcon.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                checkIcon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                checkIcon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                checkIcon.rectTransform.anchoredPosition = Vector2.zero;
                checkIcon.rectTransform.sizeDelta = new Vector2(12f, 12f);
                checkIcon.enabled = false;

                var lbl = TacticalUIHelper.CreateLabel(
                    rowRt, "TaskLbl", taskLabels[i], 13f,
                    new Color(0.86f, 0.90f, 0.94f, 0.95f),
                    TextAlignmentOptions.MidlineLeft, false, false);
                lbl.rectTransform.anchorMin = new Vector2(0f, 0f);
                lbl.rectTransform.anchorMax = new Vector2(1f, 1f);
                lbl.rectTransform.offsetMin = new Vector2(26f, 0f);
                lbl.rectTransform.offsetMax = Vector2.zero;

                _tutorialRows.Add((boxBg, boxBorder, checkIcon, lbl));
            }

            _tutorialPanelObj.SetActive(false);
        }

        private static void BuildScoreboardColumnHeader(Transform parent, float x, string teamTitle, Color teamCol)
        {
            var hdr = TacticalUIHelper.CreateRect(parent, "ColHdr_" + teamTitle, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -64f), new Vector2(592f, 30f));
            CreateSbCell(hdr, "N", teamTitle, 0f, 152f, 15f, teamCol, TextAlignmentOptions.Left, true);
            CreateSbCell(hdr, "W", "ARMA / ESTADO", 156f, 126f, 14f, TacticalUIHelper.TextMuted, TextAlignmentOptions.Left, true);
            CreateSbCell(hdr, "M", "DINERO", 284f, 74f, 14f, TacticalUIHelper.TextMuted, TextAlignmentOptions.Right, true);
            CreateSbCell(hdr, "K", "B", 362f, 38f, 14f, TacticalUIHelper.TextMuted, TextAlignmentOptions.Center, true);
            CreateSbCell(hdr, "A", "A", 402f, 38f, 14f, TacticalUIHelper.TextMuted, TextAlignmentOptions.Center, true);
            CreateSbCell(hdr, "D", "M", 442f, 38f, 14f, TacticalUIHelper.TextMuted, TextAlignmentOptions.Center, true);
            CreateSbCell(hdr, "DMG", "DAÑO", 482f, 62f, 14f, TacticalUIHelper.TextMuted, TextAlignmentOptions.Right, true);
            CreateSbCell(hdr, "MVP", "MVP", 548f, 44f, 14f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Center, true);
        }

        private static ScoreboardRowUI CreateScoreboardRow(Transform parent, string name, float x, float y)
        {
            var bg = TacticalUIHelper.CreateImageRect(parent, name, new Color(0.09f, 0.11f, 0.15f, 0.85f), TacticalUIHelper.GetRoundedSprite(), false, true);
            bg.rectTransform.anchorMin = new Vector2(0f, 1f);
            bg.rectTransform.anchorMax = new Vector2(0f, 1f);
            bg.rectTransform.pivot = new Vector2(0f, 1f);
            bg.rectTransform.anchoredPosition = new Vector2(x, y);
            bg.rectTransform.sizeDelta = new Vector2(592f, 40f);

            var ui = new ScoreboardRowUI
            {
                Root = bg.gameObject,
                Bg = bg,
                NameLbl = CreateSbCell(bg.rectTransform, "Name", "", 8f, 146f, 16f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Left, true),
                WeaponLbl = CreateSbCell(bg.rectTransform, "Weapon", "", 156f, 126f, 14f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Left, false),
                MoneyLbl = CreateSbCell(bg.rectTransform, "Money", "", 284f, 74f, 15f, TacticalUIHelper.HudGreen, TextAlignmentOptions.Right, true),
                KillsLbl = CreateSbCell(bg.rectTransform, "Kills", "", 362f, 38f, 16f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Center, true),
                AssistsLbl = CreateSbCell(bg.rectTransform, "Assists", "", 402f, 38f, 16f, TacticalUIHelper.TextMuted, TextAlignmentOptions.Center, true),
                DeathsLbl = CreateSbCell(bg.rectTransform, "Deaths", "", 442f, 38f, 16f, TacticalUIHelper.TextMuted, TextAlignmentOptions.Center, true),
                DamageLbl = CreateSbCell(bg.rectTransform, "Damage", "", 482f, 62f, 15f, TacticalUIHelper.TextPrimary, TextAlignmentOptions.Right, false),
                MvpLbl = CreateSbCell(bg.rectTransform, "MVP", "", 548f, 44f, 15f, TacticalUIHelper.GoldAccent, TextAlignmentOptions.Center, true)
            };
            bg.gameObject.SetActive(false);
            return ui;
        }

        private static TextMeshProUGUI CreateSbCell(RectTransform parent, string name, string text, float x, float width, float fontSize, Color col, TextAlignmentOptions align, bool bold)
        {
            var lbl = TacticalUIHelper.CreateLabel(parent, name, text, fontSize, col, align, bold, false);
            lbl.textWrappingMode = TextWrappingModes.NoWrap;
            lbl.overflowMode = TextOverflowModes.Truncate;
            lbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            lbl.rectTransform.anchorMax = new Vector2(0f, 1f);
            lbl.rectTransform.pivot = new Vector2(0f, 0.5f);
            lbl.rectTransform.anchoredPosition = new Vector2(x, 0f);
            lbl.rectTransform.sizeDelta = new Vector2(width, 0f);
            return lbl;
        }

        private static RectTransform CreateCrosshairTick(Transform parent, string name, float w, float h)
        {
            var img = TacticalUIHelper.CreateImageRect(parent, name, TacticalUIHelper.HudGreen, null, false, false);
            img.rectTransform.sizeDelta = new Vector2(w, h);
            var outline = img.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.92f);
            outline.effectDistance = new Vector2(1f, -1f);
            return img.rectTransform;
        }

        private void LateUpdate()
        {
            if (_canvas == null || _wm == null) return;

            var menu = GameMenuUI.Instance;
            bool hideAllHud = menu != null && (menu.CurrentScreen == MenuScreen.MainMenu || menu.CurrentScreen == MenuScreen.Lobby || menu.CurrentScreen == MenuScreen.Options || menu.CurrentScreen == MenuScreen.Paused);
            _canvas.enabled = !hideAllHud;
            if (hideAllHud) return;

            bool inBuyMenu = menu != null && menu.CurrentScreen == MenuScreen.BuyMenu;
            if (_centerContainer != null) _centerContainer.SetActive(!inBuyMenu);

            var mm = MatchRoundManager.Instance;
            bool isBuyFreeze = mm != null && mm.IsBuyFreezeActive;

            UpdateTabScoreboard(mm);
            UpdateScoreboardAndBanners(mm, isBuyFreeze);
            UpdateKillFeed(mm);
            UpdateBottomLeft(mm);
            UpdateTimer(mm, isBuyFreeze);
            UpdateAmmo();
            UpdateRadar(mm);
            UpdateDamageFlash();
            UpdateTutorialGuide(mm, inBuyMenu);

            if (!inBuyMenu)
            {
                UpdateCrosshairAndHitmarker();
                UpdateDirectionalDamage();
                UpdatePromptsAndProgress();
                UpdateWeaponInventoryStack();
                UpdateSpectatorAndDeathOverlay();
            }
            else if (_scoreboardOverlayObj != null)
            {
                _scoreboardOverlayObj.SetActive(false);
            }
        }

        private static void BuildWeaponSlotRow(
            RectTransform parent, string name, float yBottom, float iconW, float iconH, string keyText,
            out GameObject rowObj, out UnityEngine.UI.Image iconImg, out TextMeshProUGUI numLbl, out TextMeshProUGUI nameLbl)
        {
            var rt = TacticalUIHelper.CreateRect(parent, name, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0f, yBottom), new Vector2(180f, iconH + 14f));
            rowObj = rt.gameObject;

            numLbl = TacticalUIHelper.CreateLabel(rt, "Num", keyText, 12f, Color.white, TextAlignmentOptions.Right, true, true);
            numLbl.rectTransform.anchorMin = new Vector2(1f, 1f);
            numLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            numLbl.rectTransform.pivot = new Vector2(1f, 1f);
            numLbl.rectTransform.anchoredPosition = Vector2.zero;
            numLbl.rectTransform.sizeDelta = new Vector2(16f, 14f);

            iconImg = TacticalUIHelper.CreateImageRect(rt, "Icon", Color.white, null, false, false);
            iconImg.preserveAspect = true;
            iconImg.rectTransform.anchorMin = new Vector2(1f, 1f);
            iconImg.rectTransform.anchorMax = new Vector2(1f, 1f);
            iconImg.rectTransform.pivot = new Vector2(1f, 1f);
            iconImg.rectTransform.anchoredPosition = new Vector2(-12f, -2f);
            iconImg.rectTransform.sizeDelta = new Vector2(iconW, iconH);

            nameLbl = TacticalUIHelper.CreateLabel(rt, "Name", "", 12f, new Color(0.95f, 0.97f, 1f, 0.95f), TextAlignmentOptions.Right, true, true);
            nameLbl.rectTransform.anchorMin = new Vector2(1f, 0f);
            nameLbl.rectTransform.anchorMax = new Vector2(1f, 0f);
            nameLbl.rectTransform.pivot = new Vector2(1f, 0f);
            nameLbl.rectTransform.anchoredPosition = new Vector2(-12f, 0f);
            nameLbl.rectTransform.sizeDelta = new Vector2(160f, 15f);
        }

        private void UpdateScoreboardAndBanners(MatchRoundManager mm, bool isBuyFreeze)
        {
            if (mm != null)
            {
                if (_scoreTLbl != null) _scoreTLbl.text = $"{mm.TerroristScore}";
                if (_scoreCTLbl != null) _scoreCTLbl.text = $"{mm.CTScore}";
                if (_aliveSummaryLbl != null)
                {
                    _aliveSummaryLbl.text = mm.IsTutorialMode ? $"BOTS: {mm.AliveTerrorists}" : $"{mm.AliveTerrorists} vs {mm.AliveCTs}";
                    _aliveSummaryLbl.color = (mm.IsOvertime || mm.IsTutorialMode) ? TacticalUIHelper.GoldAccent : new Color(0.88f, 0.91f, 0.95f, 0.92f);
                }

                // Update CS2 top player pips flanking left (T) and right (CT) of the center score box
                var tAliveList = new List<bool>(12);
                var tIsLocal = new List<bool>(12);
                var ctAliveList = new List<bool>(12);
                var ctIsLocal = new List<bool>(12);
                for (int i = 0; i < mm.Combatants.Count; i++)
                {
                    var c = mm.Combatants[i];
                    if (c == null) continue;
                    bool isMe = (c == (ICombatant)_wm);
                    if (c.Team == PlayerTeam.Terrorist)
                    {
                        tAliveList.Add(c.IsAlive);
                        tIsLocal.Add(isMe);
                    }
                    else
                    {
                        ctAliveList.Add(c.IsAlive);
                        ctIsLocal.Add(isMe);
                    }
                }
                UpdateTeamTopPips(_topPipsT, tAliveList, tIsLocal, TacticalUIHelper.TeamTColor, true);
                UpdateTeamTopPips(_topPipsCT, ctAliveList, ctIsLocal, TacticalUIHelper.TeamCTColor, false);
            }

            if (_buyFreezeBannerObj != null)
            {
                _buyFreezeBannerObj.SetActive(isBuyFreeze);
                if (isBuyFreeze && _buyFreezeTitleLbl != null)
                {
                    int sec = Mathf.CeilToInt(mm.BuyFreezeRemaining);
                    int m = sec / 60;
                    int s = sec % 60;
                    _buyFreezeTitleLbl.text = $"FASE DE COMPRA  |  {m}:{s:D2}";
                    if (_buyFreezeSubLbl != null)
                    {
                        _buyFreezeSubLbl.text = $"Pulsa [{KerekeInput.GetLabel(GameAction.BuyMenu)}] Tienda  •  [{KerekeInput.GetLabel(GameAction.Drop)}] Tirar arma";
                    }
                }
            }

            var bomb = C4Bomb.Instance;
            bool bombPlanted = !isBuyFreeze && bomb != null && bomb.isPlanted && !bomb.isDefused && !bomb.isExploded;
            if (_bombPlantedBannerObj != null)
            {
                _bombPlantedBannerObj.SetActive(bombPlanted);
                if (bombPlanted && _bombPlantedLbl != null)
                {
                    float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 8f);
                    _bombPlantedLbl.color = new Color(1f, 0.22f, 0.16f, pulse);
                }
            }

            bool tabActive = _scoreboardOverlayObj != null && _scoreboardOverlayObj.activeSelf;
            bool showRoundBanner = !tabActive && mm != null && !string.IsNullOrEmpty(mm.RoundBannerTitle);
            if (_roundBannerObj != null)
            {
                _roundBannerObj.SetActive(showRoundBanner);
                if (showRoundBanner)
                {
                    Color titleCol = TacticalUIHelper.GoldAccent;
                    if (mm.Phase == RoundPhase.MatchOver && mm.MatchWinner.HasValue)
                    {
                        titleCol = mm.MatchWinner == PlayerTeam.Terrorist ? TacticalUIHelper.TeamTColor : TacticalUIHelper.TeamCTColor;
                    }
                    else if (mm.Phase == RoundPhase.RoundOver && mm.RoundWinner.HasValue)
                    {
                        titleCol = mm.RoundWinner == PlayerTeam.Terrorist ? TacticalUIHelper.TeamTColor : TacticalUIHelper.TeamCTColor;
                    }
                    _roundBannerTitleLbl.text = mm.RoundBannerTitle;
                    _roundBannerTitleLbl.color = titleCol;
                    _roundBannerSubLbl.text = mm.RoundBannerSubtitle;
                }
            }
        }

        private static void UpdateTeamTopPips(
            List<UnityEngine.UI.Image> pips, List<bool> aliveFlags, List<bool> localFlags, Color teamCol, bool leftSide)
        {
            int count = Mathf.Min(pips.Count, aliveFlags.Count);
            float pipW = count > 7 ? 15f : 22f;
            float pipH = count > 7 ? 24f : 28f;
            float gap = count > 7 ? 3f : 4f;
            for (int i = 0; i < pips.Count; i++)
            {
                var p = pips[i];
                if (i >= count)
                {
                    p.gameObject.SetActive(false);
                    continue;
                }
                p.gameObject.SetActive(true);
                float offset = 54f + i * (pipW + gap);
                p.rectTransform.anchoredPosition = new Vector2(leftSide ? -offset : offset, -2f);
                p.rectTransform.sizeDelta = new Vector2(pipW, pipH);

                bool alive = aliveFlags[i];
                bool isLocal = localFlags[i];
                if (!alive)
                {
                    p.color = new Color(0.10f, 0.12f, 0.14f, 0.48f);
                }
                else if (isLocal)
                {
                    p.color = Color.Lerp(teamCol, Color.white, 0.42f);
                }
                else
                {
                    p.color = new Color(teamCol.r, teamCol.g, teamCol.b, 0.84f);
                }
            }
        }

        private void UpdateBottomLeft(MatchRoundManager mm)
        {
            if (_buyHintObj != null)
            {
                bool showHint = !_wm.IsDead && mm != null && mm.BuyWindowRemaining > 0f && !WeaponManager.IsGameMenuBlockingInput;
                _buyHintObj.SetActive(showHint);
                if (showHint && _buyHintLbl != null)
                {
                    _buyHintLbl.text = (mm != null && mm.IsTutorialMode)
                        ? $"[{KerekeInput.GetLabel(GameAction.BuyMenu)}] Tienda libre  •  [Esc] Salir"
                        : $"[{KerekeInput.GetLabel(GameAction.BuyMenu)}] Tienda ({Mathf.CeilToInt(mm.BuyWindowRemaining)}s)  •  [{KerekeInput.GetLabel(GameAction.Drop)}] Tirar";
                }
            }

            if (_moneyLbl != null) _moneyLbl.text = $"${_wm.Money}";

            bool isT = _wm.playerTeam == PlayerTeam.Terrorist;
            Color teamAccent = isT ? new Color(0.96f, 0.78f, 0.24f, 1f) : new Color(0.45f, 0.84f, 1f, 1f);
            if (_teamEmblemImg != null) _teamEmblemImg.sprite = TacticalUIHelper.GetTeamEmblemSprite(isT);

            int hp = Mathf.RoundToInt(_wm.health);
            Color hpColor = hp <= 25 ? TacticalUIHelper.HudRed : teamAccent;
            if (_hpLbl != null)
            {
                _hpLbl.text = hp.ToString();
                _hpLbl.color = hpColor;
            }
            if (_hpBarFillImg != null)
            {
                _hpBarFillImg.rectTransform.localScale = new Vector3(Mathf.Clamp01(hp / 100f), 1f, 1f);
                _hpBarFillImg.color = hpColor;
            }

            int armor = Mathf.RoundToInt(_wm.armor);
            Color armorColor = armor > 0 ? teamAccent : new Color(0.65f, 0.68f, 0.72f, 0.42f);
            if (_armorLbl != null)
            {
                _armorLbl.text = armor.ToString();
                _armorLbl.color = armorColor;
            }
            if (_armorIconImg != null)
            {
                _armorIconImg.sprite = (_wm.hasHelmet && armor > 0)
                    ? TacticalUIHelper.GetArmorHelmetSprite()
                    : TacticalUIHelper.GetArmorShieldSprite();
                _armorIconImg.color = armorColor;
            }
        }

        private void UpdateTimer(MatchRoundManager mm, bool isBuyFreeze)
        {
            float remaining = 0f;
            if (isBuyFreeze) remaining = mm.BuyFreezeRemaining;
            else if (mm != null) remaining = mm.RoundTimeRemaining;

            var bomb = C4Bomb.Instance;
            bool bombPlanted = !isBuyFreeze && bomb != null && bomb.isPlanted && !bomb.isDefused && !bomb.isExploded;

            int totalSec = Mathf.CeilToInt(Mathf.Max(0f, remaining));
            int mins = totalSec / 60;
            int secs = totalSec % 60;

            if (_timerCaptionLbl != null)
            {
                _timerCaptionLbl.text = (mm != null && mm.IsTutorialMode) ? "TUTORIAL" : (isBuyFreeze ? "COMPRA" : string.Empty);
                _timerCaptionLbl.color = TacticalUIHelper.GoldAccent;
            }
            if (_timerLbl != null)
            {
                if (mm != null && mm.IsTutorialMode)
                {
                    _timerLbl.text = "PRÁCT.";
                    _timerLbl.color = TacticalUIHelper.GoldAccent;
                }
                else if (bombPlanted)
                {
                    float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 8f);
                    _timerLbl.text = "C4";
                    _timerLbl.color = new Color(1f, 0.25f, 0.20f, pulse);
                }
                else
                {
                    _timerLbl.text = $"{mins}:{secs:D2}";
                    _timerLbl.color = isBuyFreeze
                        ? TacticalUIHelper.GoldAccent
                        : (totalSec <= 10 ? TacticalUIHelper.HudRed : TacticalUIHelper.TextPrimary);
                }
            }
        }

        private void UpdateTutorialGuide(MatchRoundManager mm, bool inBuyMenu)
        {
            if (_tutorialPanelObj == null) return;
            bool show = mm != null && mm.IsTutorialMode && !inBuyMenu && !WeaponManager.IsGameMenuBlockingInput;
            _tutorialPanelObj.SetActive(show);
            if (!show || _tutorialRows.Count < 6) return;

            bool[] states =
            {
                mm.TutorialMoved,
                mm.TutorialShot,
                mm.TutorialSwitchedWeapon,
                mm.TutorialThrewSmoke,
                mm.TutorialOpenedShop,
                mm.TutorialKilledBot
            };

            Color bgDone = new Color(0.11f, 0.30f, 0.16f, 0.96f);
            Color bgTodo = new Color(0.09f, 0.12f, 0.17f, 0.96f);
            Color borderDone = new Color(0.36f, 0.86f, 0.38f, 0.95f);
            Color borderTodo = new Color(0.42f, 0.49f, 0.58f, 0.65f);
            Color textDone = new Color(0.62f, 0.96f, 0.64f, 1f);
            Color textTodo = new Color(0.86f, 0.90f, 0.94f, 0.95f);

            for (int i = 0; i < 6; i++)
            {
                bool done = states[i];
                var r = _tutorialRows[i];
                r.BoxBg.color = done ? bgDone : bgTodo;
                r.BoxBorder.color = done ? borderDone : borderTodo;
                r.CheckIcon.enabled = done;
                r.Label.color = done ? textDone : textTodo;
            }
        }

        private void UpdateAmmo()
        {
            var cur = _wm.CurrentWeapon;
            if (cur == null) return;

            bool isT = _wm.playerTeam == PlayerTeam.Terrorist;
            Color teamAccent = isT ? new Color(0.96f, 0.78f, 0.24f, 1f) : new Color(0.45f, 0.84f, 1f, 1f);
            if (_bulletIconImg != null) _bulletIconImg.color = teamAccent;

            if (cur.slotNumber == 3)
            {
                _ammoClipLbl.text = "";
                _ammoDivLbl.text = "";
                _ammoResLbl.text = "";
                if (_bulletIconImg != null) _bulletIconImg.enabled = false;
            }
            else if (cur.slotNumber == 4)
            {
                _ammoClipLbl.text = "";
                _ammoDivLbl.text = "";
                _ammoResLbl.text = "C4";
                _ammoResLbl.color = TacticalUIHelper.HudRed;
                if (_bulletIconImg != null) _bulletIconImg.enabled = false;
            }
            else if (cur.slotNumber == 5 || cur.slotNumber == 6 || cur.slotNumber == 7)
            {
                _ammoClipLbl.text = cur.currentClipAmmo.ToString();
                _ammoClipLbl.color = teamAccent;
                _ammoDivLbl.text = "|";
                _ammoResLbl.text = cur.slotNumber == 5 ? "HE" : (cur.slotNumber == 6 ? "FLASH" : "HUMO");
                _ammoResLbl.color = TacticalUIHelper.TextPrimary;
                if (_bulletIconImg != null) _bulletIconImg.enabled = false;
            }
            else
            {
                int clip = cur.currentClipAmmo;
                _ammoClipLbl.text = clip.ToString();
                _ammoClipLbl.color = clip <= 5 ? TacticalUIHelper.HudRed : teamAccent;
                _ammoDivLbl.text = "|";
                _ammoResLbl.text = cur.reserveAmmo.ToString();
                _ammoResLbl.color = new Color(0.90f, 0.92f, 0.96f, 0.88f);
                if (_bulletIconImg != null) _bulletIconImg.enabled = true;
            }
        }

        private void UpdateRadar(MatchRoundManager mm)
        {
            int idx = 0;
            if (mm != null)
            {
                float maxRange = mm.ActiveCustomMap != null ? mm.ActiveCustomMap.radarRange : 22f;
                float radarRadius = 64f;
                ICombatant centerActor = (_wm.IsDead && _fpc != null && _fpc.IsSpectating && _fpc.SpectatingTarget != null && _fpc.SpectatingTarget.Transform != null)
                    ? _fpc.SpectatingTarget
                    : _wm;
                Transform pTr = centerActor.Transform;

                var combatants = mm.Combatants;
                for (int i = 0; i < combatants.Count && idx < _radarBlips.Count; i++)
                {
                    var c = combatants[i];
                    if (c == null || !c.IsAlive || c == centerActor || c.Team != centerActor.Team) continue;
                    Vector3 rel = c.Transform.position - pTr.position;
                    float rx = Vector3.Dot(rel, pTr.right) / maxRange;
                    float rz = Vector3.Dot(rel, pTr.forward) / maxRange;
                    Vector2 p = Vector2.ClampMagnitude(new Vector2(rx, rz), 1f) * radarRadius;
                    _radarBlips[idx].rectTransform.anchoredPosition = p;
                    _radarBlips[idx].color = c.Team == PlayerTeam.CounterTerrorist ? TacticalUIHelper.TeamCTColor : TacticalUIHelper.HudGreen;
                    _radarBlips[idx].gameObject.SetActive(true);
                    idx++;
                }

                var bomb = C4Bomb.Instance;
                if (bomb != null && bomb.isPlanted && !bomb.isDefused && !bomb.isExploded && idx < _radarBlips.Count)
                {
                    Vector3 rel = bomb.transform.position - pTr.position;
                    float rx = Vector3.Dot(rel, pTr.right) / maxRange;
                    float rz = Vector3.Dot(rel, pTr.forward) / maxRange;
                    Vector2 p = Vector2.ClampMagnitude(new Vector2(rx, rz), 1f) * radarRadius;
                    _radarBlips[idx].rectTransform.anchoredPosition = p;
                    _radarBlips[idx].color = TacticalUIHelper.HudRed;
                    _radarBlips[idx].gameObject.SetActive(Mathf.PingPong(Time.time * 4f, 1f) > 0.35f);
                    idx++;
                }
                else if (centerActor.Team == PlayerTeam.Terrorist && idx < _radarBlips.Count)
                {
                    var droppedC4 = DroppedWeaponPickup.FindActiveDroppedC4();
                    if (droppedC4 != null)
                    {
                        Vector3 rel = droppedC4.transform.position - pTr.position;
                        float rx = Vector3.Dot(rel, pTr.right) / maxRange;
                        float rz = Vector3.Dot(rel, pTr.forward) / maxRange;
                        Vector2 p = Vector2.ClampMagnitude(new Vector2(rx, rz), 1f) * radarRadius;
                        _radarBlips[idx].rectTransform.anchoredPosition = p;
                        _radarBlips[idx].color = TacticalUIHelper.GoldAccent;
                        _radarBlips[idx].gameObject.SetActive(Mathf.PingPong(Time.time * 3f, 1f) > 0.3f);
                        idx++;
                    }
                }

                UpdateRadarSiteMarker(_radarSiteALbl, mm.bombSiteA, pTr, maxRange, radarRadius);
                UpdateRadarSiteMarker(_radarSiteBLbl, mm.bombSiteB, pTr, maxRange, radarRadius);
            }
            else
            {
                if (_radarSiteALbl != null) _radarSiteALbl.gameObject.SetActive(false);
                if (_radarSiteBLbl != null) _radarSiteBLbl.gameObject.SetActive(false);
            }

            for (int i = idx; i < _radarBlips.Count; i++)
            {
                _radarBlips[i].gameObject.SetActive(false);
            }
        }

        private void UpdateCrosshairAndHitmarker()
        {
            bool baseVisible = !_wm.IsDead && !WeaponManager.IsGameMenuBlockingInput;
            bool showCh = baseVisible && !_wm.IsSniperZoomed;
            if (_crosshairObj != null)
            {
                _crosshairObj.SetActive(showCh);
                if (showCh)
                {
                    TacticalUIHelper.ApplyCrosshairLayout(_chLeft, _chRight, _chTop, _chBottom, _chDot, _wm.CurrentSpread);
                }
            }

            float sinceHit = Time.time - _wm.LastHitTime;
            bool showHm = baseVisible && sinceHit >= 0f && sinceHit <= 0.16f;
            if (_hitmarkerObj != null)
            {
                _hitmarkerObj.SetActive(showHm);
                if (showHm)
                {
                    float a = Mathf.Clamp01(1f - sinceHit / 0.16f);
                    Color col = _wm.LastHitWasHeadshot ? new Color(1f, 0.18f, 0.15f, a) : new Color(1f, 1f, 1f, a);
                    for (int i = 0; i < _hmTicks.Length; i++) _hmTicks[i].color = col;
                }
            }
        }

        private void UpdatePromptsAndProgress()
        {
            bool planting = _wm.IsPlanting;
            bool defusing = _wm.IsDefusing;
            if (_progressObj != null)
            {
                _progressObj.SetActive(planting || defusing);
                if (planting || defusing)
                {
                    float progress = Mathf.Clamp01(planting ? _wm.PlantProgress : _wm.DefuseProgress);
                    Color col = planting ? TacticalUIHelper.GoldAccent : TacticalUIHelper.TeamCTColor;
                    if (planting)
                    {
                        float rem = Mathf.Max(0f, (1f - progress) * 3.0f);
                        _progressLbl.text = $"PLANTANDO C4... {rem:0.0}s";
                    }
                    else
                    {
                        float defDur = C4Bomb.Instance != null
                            ? C4Bomb.Instance.GetDefuseDuration(_wm.hasDefuseKit)
                            : (_wm.hasDefuseKit ? 4.0f : 8.0f);
                        float rem = Mathf.Max(0f, (1f - progress) * defDur);
                        string kitTag = _wm.hasDefuseKit ? " [CON KIT]" : string.Empty;
                        _progressLbl.text = $"DESACTIVANDO C4{kitTag}... {rem:0.0}s  •  Suelta [{KerekeInput.GetLabel(GameAction.Use)}] para cancelar";
                    }
                    _progressLbl.color = col;
                    _progressFill.color = col;
                    _progressFill.rectTransform.localScale = new Vector3(progress, 1f, 1f);
                }
            }

            if (_promptObj == null) return;

            if (!planting && !defusing && !_wm.IsDead &&
                _wm.playerTeam == PlayerTeam.CounterTerrorist &&
                C4Bomb.Instance != null && C4Bomb.Instance.isPlanted && !C4Bomb.Instance.isDefused && !C4Bomb.Instance.isExploded &&
                Vector3.Distance(_wm.transform.position, C4Bomb.Instance.transform.position) < 2.8f)
            {
                _promptObj.SetActive(true);
                string defInfo = _wm.hasDefuseKit ? " • Con Kit" : string.Empty;
                _promptLbl.text = $"Mantén [{KerekeInput.GetLabel(GameAction.Use)}] para desactivar la C4{defInfo}";
                _promptLbl.color = TacticalUIHelper.TeamCTColor;
                return;
            }

            if (!_wm.IsDead && _wm.NearbyPickup != null)
            {
                var p = _wm.NearbyPickup;
                string useKey = KerekeInput.GetLabel(GameAction.Use);
                _promptObj.SetActive(true);
                if (p.slotNumber == 4)
                {
                    _promptLbl.text = $"[{useKey}] Recoger C4";
                }
                else if (p.slotNumber >= 5 && p.slotNumber <= 7)
                {
                    int curCount = _wm.GetGrenadeCount(p.slotNumber);
                    _promptLbl.text = curCount > 0
                        ? $"[{useKey}] Recoger {p.weaponName} (tendrás x{curCount + 1})"
                        : $"[{useKey}] Recoger {p.weaponName}";
                }
                else if (p.slotNumber == 8)
                {
                    _promptLbl.text = $"[{useKey}] Recoger {p.weaponName}";
                }
                else
                {
                    var sameSlot = _wm.weapons.Find(x => x.slotNumber == p.slotNumber);
                    string action = (sameSlot != null && sameSlot.isPossessed) ? "Cambiar por" : "Recoger";
                    _promptLbl.text = $"[{useKey}] {action} {p.weaponName} ({p.clipAmmo} / {p.reserveAmmo})";
                }
                _promptLbl.color = TacticalUIHelper.GoldAccent;
                return;
            }

            if (!planting && !defusing && !_wm.IsDead &&
                _wm.playerTeam == PlayerTeam.Terrorist &&
                _wm.CurrentWeapon != null && _wm.CurrentWeapon.slotNumber == 4 && _wm.CurrentWeapon.isPossessed)
            {
                var mm = MatchRoundManager.Instance;
                if (mm == null || !mm.IsBuyFreezeActive)
                {
                    if (mm != null && mm.IsC4PlantedActive())
                    {
                        _promptObj.SetActive(false);
                        return;
                    }
                    bool inSite = mm == null || mm.IsPositionInsideBombSite(_wm.transform.position, out string siteName);
                    string fireKey = KerekeInput.GetLabel(GameAction.Fire);
                    string dropKey = KerekeInput.GetLabel(GameAction.Drop);
                    _promptObj.SetActive(true);
                    if (inSite)
                    {
                        string zoneText = mm != null && mm.IsPositionInsideBombSite(_wm.transform.position, out string sn) ? sn : "Zona de Bomba";
                        _promptLbl.text = $"Mantén [{fireKey}] para plantar C4 en {zoneText}  •  [{dropKey}] Soltar";
                        _promptLbl.color = TacticalUIHelper.GoldAccent;
                    }
                    else
                    {
                        _promptLbl.text = $"Solo puedes plantar dentro del cuadrado A o B  •  [{dropKey}] Soltar C4";
                        _promptLbl.color = TacticalUIHelper.HudRed;
                    }
                    return;
                }
            }

            _promptObj.SetActive(false);
        }

        private static void UpdateRadarSiteMarker(TextMeshProUGUI lbl, Transform site, Transform pTr, float maxRange, float radarRadius)
        {
            if (lbl == null) return;
            if (site == null)
            {
                lbl.gameObject.SetActive(false);
                return;
            }
            lbl.gameObject.SetActive(true);
            Vector3 rel = site.position - pTr.position;
            float rx = Vector3.Dot(rel, pTr.right) / maxRange;
            float rz = Vector3.Dot(rel, pTr.forward) / maxRange;
            lbl.rectTransform.anchoredPosition = Vector2.ClampMagnitude(new Vector2(rx, rz), 0.92f) * radarRadius;
        }

        private void UpdateWeaponInventoryStack()
        {
            if (_wm == null || _wm.weapons == null) return;
            bool isT = _wm.playerTeam == PlayerTeam.Terrorist;
            Color activeCol = isT ? new Color(0.96f, 0.80f, 0.28f, 1f) : new Color(0.55f, 0.88f, 1f, 1f);
            Color dimCol = new Color(0.92f, 0.94f, 0.98f, 0.40f);
            int curSlot = _wm.CurrentWeapon != null ? _wm.CurrentWeapon.slotNumber : -1;

            var w1 = _wm.weapons.Find(x => x.slotNumber == 1 && x.isPossessed);
            UpdateSingleSlotRow(_slot1Obj, _slot1Icon, _slot1Num, _slot1Name, w1, curSlot == 1, activeCol, dimCol);

            var w2 = _wm.weapons.Find(x => x.slotNumber == 2 && x.isPossessed);
            UpdateSingleSlotRow(_slot2Obj, _slot2Icon, _slot2Num, _slot2Name, w2, curSlot == 2, activeCol, dimCol);

            var w3 = _wm.weapons.Find(x => x.slotNumber == 3 && x.isPossessed);
            UpdateSingleSlotRow(_slot3Obj, _slot3Icon, _slot3Num, null, w3, curSlot == 3, activeCol, dimCol);

            int[] nadeSlots = { 5, 6, 7 };
            bool anyNade = false;
            int nadeIdx = 0;
            for (int i = 0; i < 3; i++)
            {
                var nw = _wm.weapons.Find(x => x.slotNumber == nadeSlots[i] && x.isPossessed && x.currentClipAmmo > 0);
                var img = _nadeSlotIcons[i];
                if (img == null) continue;
                if (nw != null)
                {
                    anyNade = true;
                    img.gameObject.SetActive(true);
                    img.rectTransform.anchoredPosition = new Vector2(-14f - nadeIdx * 36f, 0f);
                    img.color = (curSlot == nadeSlots[i]) ? activeCol : dimCol;
                    if (_nadeSlotCountLbls[i] != null)
                    {
                        bool showMult = nw.currentClipAmmo > 1;
                        _nadeSlotCountLbls[i].gameObject.SetActive(showMult);
                        if (showMult) _nadeSlotCountLbls[i].text = $"x{nw.currentClipAmmo}";
                    }
                    nadeIdx++;
                }
                else
                {
                    img.gameObject.SetActive(false);
                    if (_nadeSlotCountLbls[i] != null) _nadeSlotCountLbls[i].gameObject.SetActive(false);
                }
            }
            if (_slot4Obj != null)
            {
                _slot4Obj.SetActive(anyNade);
                if (_slot4Num != null) _slot4Num.color = (curSlot >= 5 && curSlot <= 7) ? activeCol : dimCol;
            }

            var wC4 = _wm.weapons.Find(x => x.slotNumber == 4 && x.isPossessed);
            if (_slot5Obj != null)
            {
                if (_wm.playerTeam == PlayerTeam.CounterTerrorist)
                {
                    bool showKit = _wm.hasDefuseKit;
                    _slot5Obj.SetActive(showKit);
                    if (showKit)
                    {
                        if (_slot5Icon != null)
                        {
                            _slot5Icon.sprite = TacticalUIHelper.GetDefuseKitSprite();
                            _slot5Icon.color = TacticalUIHelper.TeamCTColor;
                        }
                        if (_slot5Num != null)
                        {
                            _slot5Num.text = "KIT";
                            _slot5Num.color = TacticalUIHelper.TeamCTColor;
                        }
                    }
                }
                else
                {
                    _slot5Obj.SetActive(wC4 != null);
                    if (wC4 != null)
                    {
                        Color c4Col = (curSlot == 4) ? TacticalUIHelper.HudRed : activeCol;
                        if (_slot5Icon != null)
                        {
                            _slot5Icon.sprite = TacticalUIHelper.GetC4IconSprite();
                            _slot5Icon.color = c4Col;
                        }
                        if (_slot5Num != null)
                        {
                            _slot5Num.text = "5";
                            _slot5Num.color = c4Col;
                        }
                    }
                }
            }
        }

        private static void UpdateSingleSlotRow(
            GameObject rowObj, UnityEngine.UI.Image iconImg, TextMeshProUGUI numLbl, TextMeshProUGUI nameLbl,
            WeaponManager.Weapon w, bool isActive, Color activeCol, Color dimCol)
        {
            if (rowObj == null) return;
            rowObj.SetActive(w != null);
            if (w == null) return;

            Color c = isActive ? activeCol : dimCol;
            if (iconImg != null)
            {
                iconImg.sprite = TacticalUIHelper.GetWeaponSlotIcon(w.weaponName, w.slotNumber);
                iconImg.color = c;
            }
            if (numLbl != null) numLbl.color = c;
            if (nameLbl != null)
            {
                nameLbl.gameObject.SetActive(isActive);
                nameLbl.text = w.weaponName;
                nameLbl.color = Color.white;
            }
        }

        private void UpdateDamageFlash()
        {
            if (_damageFlashImg != null)
            {
                float sinceDmg = Time.time - _wm.LastDamageTime;
                float a = (sinceDmg >= 0f && sinceDmg <= 0.35f) ? (1f - sinceDmg / 0.35f) * 0.28f : 0f;
                _damageFlashImg.color = new Color(0.85f, 0.04f, 0.04f, a);
            }
            if (_flashBlindImg != null)
            {
                float blindA = _wm.IsDead ? 0f : _wm.FlashBlindAlpha;
                _flashBlindImg.color = new Color(0.98f, 0.99f, 1f, blindA);
            }
        }

        private void UpdateKillFeed(MatchRoundManager mm)
        {
            if (_killFeedRows.Count == 0) return;
            if (_scoreboardOverlayObj != null && _scoreboardOverlayObj.activeSelf)
            {
                for (int i = 0; i < _killFeedRows.Count; i++)
                    _killFeedRows[i].Root.SetActive(false);
                return;
            }
            var entries = mm != null ? mm.KillFeed : null;
            int rowIdx = 0;

            if (entries != null)
            {
                for (int i = entries.Count - 1; i >= 0 && rowIdx < _killFeedRows.Count; i--)
                {
                    var e = entries[i];
                    float age = Time.time - e.timestamp;
                    if (age > 7.5f) continue;

                    float alpha = age > 6.0f ? Mathf.Clamp01(1f - (age - 6.0f) / 1.5f) : 1f;
                    string kHex = e.killerTeam.HasValue
                        ? (e.killerTeam.Value == PlayerTeam.Terrorist ? "#F0A83C" : "#5CB8FF")
                        : "#9AA6B2";
                    string vHex = e.victimTeam == PlayerTeam.Terrorist ? "#F0A83C" : "#5CB8FF";
                    string hsTag = e.isHeadshot ? " <color=#FFD15C>[HS]</color>" : "";
                    string wpn = string.IsNullOrEmpty(e.weaponName) ? "Baja" : e.weaponName;
                    string killerText = string.IsNullOrEmpty(e.killerName) ? "C4" : e.killerName;

                    var row = _killFeedRows[rowIdx];
                    row.Root.SetActive(true);
                    row.Bg.color = new Color(0.05f, 0.07f, 0.10f, 0.80f * alpha);
                    row.Label.text = $"<color={kHex}>{killerText}</color>  <color=#CBD5E1>[{wpn}]</color>{hsTag}  <color={vHex}>{e.victimName}</color>";
                    row.Label.alpha = alpha;
                    rowIdx++;
                }
            }

            for (int i = rowIdx; i < _killFeedRows.Count; i++)
            {
                _killFeedRows[i].Root.SetActive(false);
            }
        }

        private void UpdateDirectionalDamage()
        {
            if (_wm.IsDead || _wm.RecentDamageHits.Count == 0)
            {
                for (int i = 0; i < _damageIndicatorPivots.Count; i++)
                    _damageIndicatorPivots[i].gameObject.SetActive(false);
                return;
            }

            Transform refT = _wm.playerCamera != null ? _wm.playerCamera.transform : _wm.transform;
            Vector3 camFwd = refT.forward; camFwd.y = 0f;
            if (camFwd.sqrMagnitude < 1e-4f) camFwd = _wm.transform.forward;
            camFwd.Normalize();
            Vector3 camRight = new Vector3(camFwd.z, 0f, -camFwd.x);

            int shown = 0;
            for (int i = _wm.RecentDamageHits.Count - 1; i >= 0 && shown < _damageIndicatorPivots.Count; i--)
            {
                var hit = _wm.RecentDamageHits[i];
                float age = Time.time - hit.Time;
                if (age < 0f || age > hit.Duration) continue;

                Vector3 toSrc = hit.SourceWorldPos - refT.position;
                toSrc.y = 0f;
                if (toSrc.sqrMagnitude < 0.001f) continue;
                toSrc.Normalize();

                float fwdDot = Vector3.Dot(camFwd, toSrc);
                float rightDot = Vector3.Dot(camRight, toSrc);
                float angleDeg = Mathf.Atan2(rightDot, fwdDot) * Mathf.Rad2Deg;
                float alpha = Mathf.Clamp01(1f - age / hit.Duration) * 0.92f;

                _damageIndicatorPivots[shown].gameObject.SetActive(true);
                _damageIndicatorPivots[shown].localRotation = Quaternion.Euler(0f, 0f, -angleDeg);
                _damageIndicatorBars[shown].color = new Color(0.98f, 0.16f, 0.14f, alpha);
                shown++;
            }

            for (int i = shown; i < _damageIndicatorPivots.Count; i++)
            {
                _damageIndicatorPivots[i].gameObject.SetActive(false);
            }
        }

        private void UpdateSpectatorAndDeathOverlay()
        {
            var mm = MatchRoundManager.Instance;
            string report = mm != null ? mm.PlayerDeathReport : string.Empty;
            bool spectating = _wm.IsDead && _fpc != null && _fpc.IsSpectating && _fpc.SpectatingTarget != null;
            if (_deathOverlayObj != null)
            {
                _deathOverlayObj.SetActive(_wm.IsDead && !spectating);
                if (_deathOverlayObj.activeSelf && _deathReportLbl != null)
                {
                    _deathReportLbl.text = report;
                }
            }
            if (_spectatorBannerObj != null)
            {
                _spectatorBannerObj.SetActive(spectating);
                if (spectating)
                {
                    var target = _fpc.SpectatingTarget;
                    bool isT = target.Team == PlayerTeam.Terrorist;
                    if (_spectatorTitleLbl != null)
                    {
                        _spectatorTitleLbl.text = $"ESPECTANDO A: {target.DisplayName.ToUpper()}  [{(isT ? "TERRORISTA" : "POLICÍA")}]";
                        _spectatorTitleLbl.color = isT ? TacticalUIHelper.TeamTColor : TacticalUIHelper.TeamCTColor;
                    }
                    if (_spectatorSubLbl != null)
                    {
                        string baseTxt = $"Arma: {target.EquippedWeaponLabel}   |   Click Izq / Der: Cambiar jugador";
                        _spectatorSubLbl.text = string.IsNullOrEmpty(report) ? baseTxt : $"{baseTxt}\n{report}";
                    }
                }
            }
        }

        private void UpdateTabScoreboard(MatchRoundManager mm)
        {
            if (_scoreboardOverlayObj == null) return;

            bool tabHeld = ForceShowScoreboardForTest || KerekeInput.IsHeld(GameAction.Scoreboard);

            _scoreboardOverlayObj.SetActive(tabHeld);
            if (!tabHeld || mm == null) return;

            if (_sbScoreTLbl != null) _sbScoreTLbl.text = $"TERRORISTAS   {mm.TerroristScore}";
            if (_sbHeaderLbl != null)
            {
                string goal = mm.IsOvertime ? $"TIEMPO EXTRA A {mm.CurrentTargetWins}" : $"A {mm.CurrentTargetWins} VICTORIAS";
                _sbHeaderLbl.text = $"RONDA {mm.RoundNumber}  •  {goal}";
            }
            if (_sbScoreCTLbl != null) _sbScoreCTLbl.text = $"{mm.CTScore}   POLICÍAS SWAT";

            var tList = new List<ICombatant>();
            var ctList = new List<ICombatant>();
            for (int i = 0; i < mm.Combatants.Count; i++)
            {
                var c = mm.Combatants[i];
                if (c == null) continue;
                if (c.Team == PlayerTeam.Terrorist) tList.Add(c);
                else ctList.Add(c);
            }

            tList.Sort((a, b) =>
            {
                int kCmp = b.Kills.CompareTo(a.Kills);
                if (kCmp != 0) return kCmp;
                int dCmp = b.TotalDamage.CompareTo(a.TotalDamage);
                return dCmp != 0 ? dCmp : a.Deaths.CompareTo(b.Deaths);
            });
            ctList.Sort((a, b) =>
            {
                int kCmp = b.Kills.CompareTo(a.Kills);
                if (kCmp != 0) return kCmp;
                int dCmp = b.TotalDamage.CompareTo(a.TotalDamage);
                return dCmp != 0 ? dCmp : a.Deaths.CompareTo(b.Deaths);
            });

            PopulateScoreboardTeamRows(_sbRowsT, tList, true);
            PopulateScoreboardTeamRows(_sbRowsCT, ctList, false);
        }

        private void PopulateScoreboardTeamRows(List<ScoreboardRowUI> rows, List<ICombatant> members, bool isTTeam)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                if (i >= members.Count)
                {
                    row.Root.SetActive(false);
                    continue;
                }

                var c = members[i];
                bool isLocal = (c == (ICombatant)_wm);
                bool alive = c.IsAlive;

                row.Root.SetActive(true);
                if (isLocal)
                {
                    row.Bg.color = new Color(0.24f, 0.21f, 0.10f, 0.92f);
                }
                else
                {
                    row.Bg.color = alive
                        ? (isTTeam ? new Color(0.14f, 0.11f, 0.09f, 0.88f) : new Color(0.09f, 0.12f, 0.17f, 0.88f))
                        : new Color(0.06f, 0.07f, 0.09f, 0.60f);
                }

                row.NameLbl.text = alive ? c.DisplayName : $"{c.DisplayName} [x]";
                row.NameLbl.color = isLocal
                    ? TacticalUIHelper.GoldAccent
                    : (alive ? TacticalUIHelper.TextPrimary : TacticalUIHelper.TextMuted);

                bool isFriendlyTeam = _wm != null && c.Team == _wm.playerTeam;
                if (isFriendlyTeam)
                {
                    row.WeaponLbl.text = alive ? c.EquippedWeaponLabel : "MUERTO";
                    row.WeaponLbl.color = alive ? TacticalUIHelper.TextPrimary : TacticalUIHelper.HudRed;

                    row.MoneyLbl.text = $"${c.CurrentMoney}";
                    row.MoneyLbl.color = alive ? TacticalUIHelper.HudGreen : TacticalUIHelper.TextMuted;
                }
                else
                {
                    row.WeaponLbl.text = alive ? "-" : "MUERTO";
                    row.WeaponLbl.color = alive ? TacticalUIHelper.TextMuted : TacticalUIHelper.HudRed;

                    row.MoneyLbl.text = "-";
                    row.MoneyLbl.color = TacticalUIHelper.TextMuted;
                }

                row.KillsLbl.text = c.Kills.ToString();
                row.AssistsLbl.text = c.Assists.ToString();
                row.DeathsLbl.text = c.Deaths.ToString();
                row.DamageLbl.text = c.TotalDamage.ToString();
                row.MvpLbl.text = c.MvpCount > 0 ? $"x{c.MvpCount}" : "-";
            }
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
