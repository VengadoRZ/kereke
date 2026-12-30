using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace StarterAssets
{
    /// <summary>
    /// Utilidades compartidas de uGUI + TextMeshPro (SDF) y paleta táctica para menús y HUD sin pixelado.
    /// </summary>
    public static class TacticalUIHelper
    {
        public static readonly Color BackdropDark    = new Color(0.03f, 0.045f, 0.065f, 0.80f);
        public static readonly Color BackdropBuy     = new Color(0.03f, 0.045f, 0.065f, 0.56f);
        public static readonly Color PanelBg         = new Color(0.065f, 0.095f, 0.125f, 0.96f);
        public static readonly Color PanelHeaderBg   = new Color(0.045f, 0.070f, 0.095f, 0.98f);
        public static readonly Color CardBg          = new Color(0.105f, 0.145f, 0.190f, 0.95f);
        public static readonly Color HudPillBg       = new Color(0.045f, 0.065f, 0.090f, 0.68f);
        public static readonly Color PanelBorder     = new Color(0.20f, 0.29f, 0.38f, 0.95f);

        public static readonly Color AccentGreen     = new Color(0.17f, 0.72f, 0.34f, 1.00f);
        public static readonly Color AccentGreenHov  = new Color(0.24f, 0.83f, 0.42f, 1.00f);
        public static readonly Color AccentGreenPrs  = new Color(0.12f, 0.55f, 0.25f, 1.00f);

        public static readonly Color BtnNeutral      = new Color(0.14f, 0.19f, 0.25f, 1.00f);
        public static readonly Color BtnNeutralHov   = new Color(0.21f, 0.28f, 0.36f, 1.00f);
        public static readonly Color BtnNeutralPrs   = new Color(0.10f, 0.14f, 0.19f, 1.00f);

        public static readonly Color BtnActive       = new Color(0.16f, 0.46f, 0.74f, 1.00f);
        public static readonly Color BtnActiveHov    = new Color(0.22f, 0.56f, 0.86f, 1.00f);
        public static readonly Color BtnActivePrs    = new Color(0.12f, 0.36f, 0.60f, 1.00f);

        public static readonly Color GoldAccent      = new Color(0.96f, 0.78f, 0.18f, 1.00f);
        public static readonly Color HudGreen        = new Color(0.24f, 1.00f, 0.34f, 1.00f);
        public static readonly Color HudGreenDim     = new Color(0.12f, 0.76f, 0.22f, 0.92f);
        public static readonly Color HudRed          = new Color(1.00f, 0.24f, 0.20f, 1.00f);
        public static readonly Color TeamTColor      = new Color(1.00f, 0.72f, 0.22f, 1.00f);
        public static readonly Color TeamCTColor     = new Color(0.32f, 0.82f, 1.00f, 1.00f);
        public static readonly Color TextPrimary     = new Color(0.95f, 0.97f, 0.99f, 1.00f);
        public static readonly Color TextMuted       = new Color(0.65f, 0.73f, 0.81f, 1.00f);

        private static TMP_FontAsset _fontAsset;
        private static Material _hudShadowMat;
        private static Sprite _roundedSprite;
        private static Sprite _borderFrameSprite;
        private static Sprite _pillSprite;
        private static Sprite _circleSolidSprite;
        private static Sprite _radarBgSprite;
        private static Sprite _checkmarkSprite;
        private static Sprite _refundArrowSprite;
        private static Sprite _knifeIconSprite;
        private static Sprite _c4IconSprite;
        private static Sprite _armorShieldSprite;
        private static Sprite _armorHelmetSprite;
        private static Sprite _defuseKitSprite;
        private static Sprite _bulletIconSprite;
        private static Sprite _emblemTSprite;
        private static Sprite _emblemCTSprite;
        private static readonly Sprite[] _shopIcons = new Sprite[14];

        public static TMP_FontAsset GetUIFont()
        {
            if (_fontAsset == null)
            {
                _fontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/Kereke_UI_SDF16");
                if (_fontAsset == null)
                {
                    _fontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
                }
                if (_fontAsset == null)
                {
                    _fontAsset = TMP_Settings.defaultFontAsset;
                }
            }
            return _fontAsset;
        }

        public static Material GetHudShadowMaterial()
        {
            if (_hudShadowMat == null)
            {
                var font = GetUIFont();
                Material src = font != null && font.material != null
                    ? font.material
                    : Resources.Load<Material>("Fonts & Materials/LiberationSans SDF - Drop Shadow");
                if (src != null)
                {
                    _hudShadowMat = new Material(src);
                    if (_hudShadowMat.HasProperty(ShaderUtilities.ID_FaceDilate))
                    {
                        _hudShadowMat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.05f);
                    }
                    if (_hudShadowMat.HasProperty(ShaderUtilities.ID_UnderlayColor))
                    {
                        _hudShadowMat.EnableKeyword("UNDERLAY_ON");
                        _hudShadowMat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.90f));
                        _hudShadowMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.45f);
                        _hudShadowMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.45f);
                        _hudShadowMat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.14f);
                        _hudShadowMat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.22f);
                    }
                }
            }
            return _hudShadowMat;
        }

        public static Sprite GetRoundedSprite()
        {
            if (_roundedSprite == null)
            {
                _roundedSprite = CreateRoundedRectSprite(48, 12);
            }
            return _roundedSprite;
        }

        public static Sprite GetBorderFrameSprite()
        {
            if (_borderFrameSprite == null)
            {
                _borderFrameSprite = CreateRoundedBorderSprite(48, 12, 2.2f);
            }
            return _borderFrameSprite;
        }

        public static Sprite GetPillSprite()
        {
            if (_pillSprite == null)
            {
                _pillSprite = CreateRoundedRectSprite(48, 18);
            }
            return _pillSprite;
        }

        public static Sprite GetSolidCircleSprite()
        {
            if (_circleSolidSprite == null)
            {
                _circleSolidSprite = CreateCircleSprite(64, false, 0f);
            }
            return _circleSolidSprite;
        }

        public static Sprite GetRadarCircleSprite()
        {
            if (_radarBgSprite == null)
            {
                _radarBgSprite = CreateCircleSprite(192, true, 3.0f);
            }
            return _radarBgSprite;
        }

        public static Sprite GetCheckmarkSprite()
        {
            if (_checkmarkSprite == null)
            {
                _checkmarkSprite = CreateCheckmarkSprite(64);
            }
            return _checkmarkSprite;
        }

        private static Sprite CreateCheckmarkSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Vector2 p0 = new Vector2(0.19f, 0.51f);
            Vector2 p1 = new Vector2(0.41f, 0.26f);
            Vector2 p2 = new Vector2(0.82f, 0.75f);

            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    Vector2 p = new Vector2(u, v);
                    float d = Mathf.Min(DistToSeg(p, p0, p1), DistToSeg(p, p1, p2));
                    float a = Mathf.Clamp01((0.078f - d) / 0.025f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static float DistToSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 1e-6f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            return Vector2.Distance(p, a + ab * t);
        }

        private static Sprite CreateRoundedRectSprite(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            float r = radius;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(r - 0.5f - x, x - (size - r - 0.5f)));
                    float dy = Mathf.Max(0f, Mathf.Max(r - 0.5f - y, y - (size - r - 0.5f)));
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((r - dist) + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();

            float b = radius + 2f;
            return Sprite.Create(
                tex,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(b, b, b, b));
        }

        private static Sprite CreateRoundedBorderSprite(int size, int radius, float thickness)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            float r = radius;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(r - 0.5f - x, x - (size - r - 0.5f)));
                    float dy = Mathf.Max(0f, Mathf.Max(r - 0.5f - y, y - (size - r - 0.5f)));
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float outerAlpha = Mathf.Clamp01((r - dist) + 0.5f);
                    float innerMask = Mathf.Clamp01((r - thickness - dist) + 0.5f);
                    float borderAlpha = Mathf.Clamp01(outerAlpha - innerMask);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, borderAlpha));
                }
            }
            tex.Apply();

            float b = radius + 2f;
            return Sprite.Create(
                tex,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(b, b, b, b));
        }

        private static Sprite CreateCircleSprite(int size, bool radarStyle, float ringPx)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            float half = (size - 1) * 0.5f;
            float outerR = half - 1.5f;
            float innerR = outerR - ringPx;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half;
                    float dy = y - half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);

                    if (!radarStyle)
                    {
                        float a = Mathf.Clamp01(outerR - d + 0.7f);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                    else
                    {
                        if (d > outerR + 1f)
                        {
                            tex.SetPixel(x, y, Color.clear);
                            continue;
                        }
                        float outerMask = Mathf.Clamp01(outerR - d + 0.8f);
                        float ringAlpha = Mathf.Clamp01(d - innerR + 0.8f) * outerMask;
                        bool crossAxis = Mathf.Abs(dx) < 0.75f || Mathf.Abs(dy) < 0.75f;
                        Color fill = new Color(0.04f, 0.16f, 0.08f, crossAxis ? 0.36f : 0.24f);
                        Color ring = new Color(0.24f, 1.00f, 0.34f, 0.82f);
                        Color c = Color.Lerp(fill, ring, ringAlpha);
                        c.a *= outerMask;
                        tex.SetPixel(x, y, c);
                    }
                }
            }
            tex.Apply();

            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static void EnsureEventSystem()
        {
            var es = UnityEngine.Object.FindAnyObjectByType<EventSystem>();
            if (es != null) return;

            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            go.AddComponent<InputSystemUIInputModule>();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
        }

        public static Canvas CreateOverlayCanvas(Transform parent, string name, int sortingOrder)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);

            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            canvas.pixelPerfect = false;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var raycaster = go.AddComponent<GraphicRaycaster>();
            raycaster.blockingObjects = GraphicRaycaster.BlockingObjects.None;

            return canvas;
        }

        public static RectTransform CreateRect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            return rt;
        }

        public static UnityEngine.UI.Image CreateImageRect(Transform parent, string name, Color color, Sprite sprite = null, bool raycastTarget = false, bool sliced = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.color = color;
            img.sprite = sprite;
            img.raycastTarget = raycastTarget;
            if (sliced && sprite != null) img.type = UnityEngine.UI.Image.Type.Sliced;
            return img;
        }

        public static UnityEngine.UI.Image CreatePanelCard(Transform parent, string name, Vector2 size, Color bgColor, Color borderColor, bool raycastTarget = false)
        {
            var panel = CreateImageRect(parent, name, bgColor, GetRoundedSprite(), raycastTarget, true);
            panel.rectTransform.sizeDelta = size;

            var border = CreateImageRect(panel.transform, "Border", borderColor, GetBorderFrameSprite(), false, true);
            border.rectTransform.anchorMin = Vector2.zero;
            border.rectTransform.anchorMax = Vector2.one;
            border.rectTransform.offsetMin = Vector2.zero;
            border.rectTransform.offsetMax = Vector2.zero;
            return panel;
        }

        public static TextMeshProUGUI CreateLabel(
            Transform parent,
            string name,
            string text,
            float fontSize,
            Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Left,
            bool bold = false,
            bool withShadow = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            var font = GetUIFont();
            if (font != null) tmp.font = font;
            if (withShadow)
            {
                var mat = GetHudShadowMaterial();
                if (mat != null) tmp.fontSharedMaterial = mat;
            }
            else if (font != null && font.material != null)
            {
                tmp.fontSharedMaterial = font.material;
            }

            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            tmp.color = color;
            tmp.alignment = align;
            tmp.enableAutoSizing = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;
            return tmp;
        }

        public static UnityEngine.UI.Button CreateButton(
            Transform parent,
            string name,
            string labelText,
            float fontSize,
            Color normalBg,
            Color hoverBg,
            Color pressedBg,
            Action onClick,
            out TextMeshProUGUI labelTmp)
        {
            var img = CreateImageRect(parent, name, normalBg, GetRoundedSprite(), true, true);
            var btn = img.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;

            var colors = new ColorBlock
            {
                normalColor = normalBg,
                highlightedColor = hoverBg,
                pressedColor = pressedBg,
                selectedColor = hoverBg,
                disabledColor = new Color(0.35f, 0.35f, 0.38f, 0.65f),
                colorMultiplier = 1f,
                fadeDuration = 0.12f
            };
            img.color = Color.white;
            btn.colors = colors;

            if (onClick != null)
            {
                btn.onClick.AddListener(() => onClick());
            }

            labelTmp = CreateLabel(img.transform, "Label", labelText, fontSize, TextPrimary, TextAlignmentOptions.Center, true, false);
            labelTmp.rectTransform.anchorMin = Vector2.zero;
            labelTmp.rectTransform.anchorMax = Vector2.one;
            labelTmp.rectTransform.offsetMin = new Vector2(12f, 4f);
            labelTmp.rectTransform.offsetMax = new Vector2(-12f, -4f);
            return btn;
        }

        public static void SetButtonTheme(UnityEngine.UI.Button btn, Color normalBg, Color hoverBg, Color pressedBg)
        {
            if (btn == null || btn.targetGraphic == null) return;
            btn.targetGraphic.color = Color.white;
            var c = btn.colors;
            c.normalColor = normalBg;
            c.highlightedColor = hoverBg;
            c.pressedColor = pressedBg;
            c.selectedColor = hoverBg;
            btn.colors = c;
        }

        public static UnityEngine.UI.Slider CreateSlider(Transform parent, string name, float min, float max, float value, Action<float> onChanged)
        {
            var root = CreateRect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 32f));
            var slider = root.gameObject.AddComponent<UnityEngine.UI.Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = value;

            var bg = CreateImageRect(root, "Background", new Color(0.13f, 0.18f, 0.24f, 1f), GetPillSprite(), true, true);
            bg.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            bg.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            bg.rectTransform.sizeDelta = new Vector2(0f, 10f);

            var fillArea = CreateRect(root, "FillArea", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            fillArea.offsetMin = new Vector2(4f, 11f);
            fillArea.offsetMax = new Vector2(-4f, -11f);

            var fill = CreateImageRect(fillArea, "Fill", AccentGreen, GetPillSprite(), false, true);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.sizeDelta = Vector2.zero;

            var handleArea = CreateRect(root, "HandleSlideArea", new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24f, 24f));

            var handle = CreateImageRect(handleArea, "Handle", GoldAccent, GetSolidCircleSprite(), true, false);
            handle.rectTransform.sizeDelta = new Vector2(24f, 0f);

            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;

            if (onChanged != null)
            {
                slider.onValueChanged.AddListener(v => onChanged(v));
            }
            return slider;
        }

        public static Sprite GetWeaponSlotIcon(string weaponName, int slotNumber)
        {
            if (slotNumber == 3) return GetKnifeIconSprite();
            if (slotNumber == 4) return GetC4IconSprite();
            if (slotNumber == 5) return GetShopIconSprite(4);
            if (slotNumber == 6) return GetShopIconSprite(5);
            if (slotNumber == 7) return GetShopIconSprite(6);
            if (slotNumber == 2) return GetShopIconSprite(2);
            if (!string.IsNullOrEmpty(weaponName))
            {
                string low = weaponName.ToLowerInvariant();
                if (low.Contains("akm") || low.Contains("ak-47") || low.Contains("ak47")) return GetShopIconSprite(7);
                if (low.Contains("remington") || low.Contains("870")) return GetShopIconSprite(9);
                if (low.Contains("l96") || low.Contains("awp") || low.Contains("sniper")) return GetShopIconSprite(10);
            }
            return GetShopIconSprite(1);
        }

        public static Sprite GetKnifeIconSprite()
        {
            if (_knifeIconSprite == null)
            {
                const int w = 140, h = 48;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                tex.SetPixels(new Color[w * h]);
                Color hi = Color.white;
                Color mid = new Color(0.84f, 0.89f, 0.95f, 1f);
                FillBox(tex, 18, 19, 34, 9, mid);        // Mango
                FillBox(tex, 50, 14, 5, 19, hi);         // Guarda
                FillBox(tex, 55, 21, 56, 7, hi);         // Hoja recta
                for (int dx = 0; dx < 22; dx++)
                {
                    int bladeH = Mathf.Max(1, Mathf.RoundToInt(7f * (1f - dx / 22f)));
                    FillBox(tex, 111 + dx, 24 - bladeH / 2, 1, bladeH, hi); // Punta afilada
                }
                tex.Apply();
                _knifeIconSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            }
            return _knifeIconSprite;
        }

        public static Sprite GetC4IconSprite()
        {
            if (_c4IconSprite == null)
            {
                const int w = 64, h = 64;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                tex.SetPixels(new Color[w * h]);
                Color hi = Color.white;
                Color mid = new Color(0.75f, 0.78f, 0.82f, 1f);
                FillBox(tex, 14, 10, 36, 42, mid);       // Paquete C4
                FillBox(tex, 18, 34, 28, 12, hi);        // Pantalla LED
                FillBox(tex, 18, 15, 28, 15, hi);        // Teclado
                FillBox(tex, 25, 15, 2, 15, Color.clear);
                FillBox(tex, 37, 15, 2, 15, Color.clear);
                FillBox(tex, 18, 22, 28, 2, Color.clear);
                FillBox(tex, 22, 52, 20, 6, hi);         // Cables superiores
                tex.Apply();
                _c4IconSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            }
            return _c4IconSprite;
        }

        public static Sprite GetArmorShieldSprite()
        {
            if (_armorShieldSprite == null)
            {
                const int s = 48;
                var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                tex.SetPixels(new Color[s * s]);
                Color hi = Color.white;
                for (int y = 6; y < 42; y++)
                {
                    float t = (y - 6f) / 36f;
                    int halfW = y > 24 ? 15 : Mathf.RoundToInt(4f + 11f * (t / 0.5f));
                    FillBox(tex, 24 - halfW, y, halfW * 2, 1, hi);
                }
                FillBox(tex, 13, 18, 22, 18, new Color(0.7f, 0.7f, 0.7f, 0.45f));
                tex.Apply();
                _armorShieldSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
            }
            return _armorShieldSprite;
        }

        public static Sprite GetArmorHelmetSprite()
        {
            if (_armorHelmetSprite == null)
            {
                const int s = 48;
                var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                tex.SetPixels(new Color[s * s]);
                Color hi = Color.white;
                Color mid = new Color(0.82f, 0.88f, 0.96f, 1f);
                // Escudo base (parte inferior)
                for (int y = 4; y < 30; y++)
                {
                    float t = (y - 4f) / 26f;
                    int halfW = y > 18 ? 14 : Mathf.RoundToInt(4f + 10f * (t / 0.54f));
                    FillBox(tex, 24 - halfW, y, halfW * 2, 1, mid);
                }
                // Casco balístico encima del escudo
                FillEllipse(tex, 24, 34, 12, 9, hi);
                FillBox(tex, 12, 28, 24, 7, hi);
                FillBox(tex, 10, 27, 28, 3, mid); // Visera
                tex.Apply();
                _armorHelmetSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
            }
            return _armorHelmetSprite;
        }

        public static Sprite GetDefuseKitSprite()
        {
            if (_defuseKitSprite == null)
            {
                const int s = 48;
                var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                tex.SetPixels(new Color[s * s]);
                Color hi = Color.white;
                Color mid = new Color(0.75f, 0.88f, 1f, 1f);
                // Alicates / pinzas tácticas de desactivación
                FillQuadTilt(tex, 11, 7, 5, 16, 6, mid);   // Mango izq
                FillQuadTilt(tex, 31, 7, 5, 16, -6, mid);  // Mango der
                FillBox(tex, 18, 21, 12, 6, hi);           // Eje central
                FillQuadTilt(tex, 16, 27, 5, 13, 3, hi);   // Boca izq
                FillQuadTilt(tex, 27, 27, 5, 13, -3, hi);  // Boca der
                FillDisc(tex, 24, 24, 3, mid);
                tex.Apply();
                _defuseKitSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
            }
            return _defuseKitSprite;
        }

        public static Sprite GetBulletIconSprite()
        {
            if (_bulletIconSprite == null)
            {
                const int s = 40;
                var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                tex.SetPixels(new Color[s * s]);
                Color hi = Color.white;
                FillBox(tex, 15, 6, 10, 18, hi);         // Casquillo
                FillBox(tex, 16, 24, 8, 5, new Color(0.82f, 0.86f, 0.90f, 1f));
                for (int dy = 0; dy < 9; dy++)
                {
                    int hw = Mathf.Max(1, 4 - dy / 2);
                    FillBox(tex, 20 - hw, 29 + dy, hw * 2, 1, hi); // Punta bala
                }
                tex.Apply();
                _bulletIconSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
            }
            return _bulletIconSprite;
        }

        public static Sprite GetTeamEmblemSprite(bool isTerrorist)
        {
            ref Sprite target = ref (isTerrorist ? ref _emblemTSprite : ref _emblemCTSprite);
            if (target == null)
            {
                const int s = 96;
                var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                tex.SetPixels(new Color[s * s]);
                Color ringCol = isTerrorist ? new Color(0.95f, 0.72f, 0.22f, 0.95f) : new Color(0.40f, 0.75f, 0.98f, 0.95f);
                Color innerBg = isTerrorist ? new Color(0.18f, 0.13f, 0.04f, 0.85f) : new Color(0.05f, 0.13f, 0.22f, 0.85f);
                FillDisc(tex, 48, 48, 44, innerBg);
                FillRing(tex, 48, 48, 38, 44, ringCol);
                FillRing(tex, 48, 48, 32, 34, new Color(ringCol.r, ringCol.g, ringCol.b, 0.5f));
                // Central star / cross accent
                FillBox(tex, 45, 28, 6, 40, ringCol);
                FillBox(tex, 28, 45, 40, 6, ringCol);
                FillDisc(tex, 48, 48, 10, innerBg);
                FillDisc(tex, 48, 48, 6, ringCol);
                tex.Apply();
                target = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
            }
            return target;
        }

        public static Sprite GetRefundArrowSprite()
        {
            if (_refundArrowSprite == null)
            {
                const int s = 48;
                var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                tex.SetPixels(new Color[s * s]);
                Color w = Color.white;
                // Curved CS2-style return arrow: right semicircle arc + upper-left arrowhead + bottom tail
                FillRing(tex, 29, 22, 9, 14, w);
                FillBox(tex, 8, 8, 22, 29, Color.clear); // cut left half of ring cleanly
                FillBox(tex, 15, 8, 16, 5, w);          // bottom stem
                FillBox(tex, 14, 31, 17, 5, w);         // top stem toward arrowhead
                // Arrowhead pointing left at (14, 33)
                for (int dx = 0; dx < 8; dx++)
                {
                    int hh = dx + 1;
                    FillBox(tex, 8 + dx, 33 - hh, 1, hh * 2, w);
                }
                tex.Apply();
                _refundArrowSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
            }
            return _refundArrowSprite;
        }

        public static Sprite GetShopIconSprite(int itemId)
        {
            if (itemId < 1 || itemId >= _shopIcons.Length) return GetRoundedSprite();
            if (_shopIcons[itemId] == null)
            {
                _shopIcons[itemId] = CreateShopIconSprite(itemId);
            }
            return _shopIcons[itemId];
        }

        private static Sprite CreateShopIconSprite(int itemId)
        {
            int w = (itemId <= 2 || (itemId >= 7 && itemId <= 11)) ? 160 : 96;
            int h = (itemId <= 2 || (itemId >= 7 && itemId <= 11)) ? 72 : 96;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color[] clear = new Color[w * h];
            tex.SetPixels(clear);

            Color hi = Color.white;
            Color mid = new Color(0.84f, 0.89f, 0.95f, 1f);
            Color cut = Color.clear;

            if (itemId == 1) // M4A1 Carabina
            {
                FillBox(tex, 10, 26, 26, 18, mid);       // Culata
                FillBox(tex, 36, 33, 14, 9, mid);        // Tubo culata
                FillBox(tex, 49, 28, 39, 17, hi);        // Cajon mecanismos
                FillBox(tex, 54, 45, 31, 6, mid);        // Riel / mira
                FillQuadTilt(tex, 49, 12, 10, 17, -4, hi); // Empuñadura
                FillQuadTilt(tex, 67, 10, 12, 19, 5, mid); // Cargador curvo
                FillBox(tex, 88, 32, 34, 12, hi);        // Guardamanos
                FillBox(tex, 118, 44, 7, 10, hi);        // Mira frontal
                FillBox(tex, 122, 36, 30, 5, mid);       // Cañon
                FillBox(tex, 144, 35, 8, 7, hi);         // Bocacha
            }
            else if (itemId == 2) // Mark 23 Pistola
            {
                FillQuadTilt(tex, 28, 12, 17, 25, 6, mid); // Empuñadura inclinada
                FillBox(tex, 44, 34, 52, 9, mid);          // Armazon inferior
                FillBox(tex, 49, 26, 16, 3, mid);          // Guardamonte abajo
                FillBox(tex, 62, 26, 3, 9, mid);           // Guardamonte frente
                FillBox(tex, 25, 43, 73, 12, hi);          // Corredera
                FillBox(tex, 28, 55, 5, 4, hi);            // Alza trasera
                FillBox(tex, 91, 55, 5, 4, hi);            // Mira frontal
                FillBox(tex, 98, 42, 36, 9, mid);          // Supresor tactico
            }
            else if (itemId == 3) // Chaleco Antibalas
            {
                FillBox(tex, 22, 14, 52, 52, hi);          // Cuerpo chaleco
                FillBox(tex, 24, 66, 13, 17, hi);          // Tirante izquierdo
                FillBox(tex, 59, 66, 13, 17, hi);          // Tirante derecho
                FillDisc(tex, 48, 73, 13, cut);            // Escote cuello
                FillBox(tex, 22, 58, 6, 12, cut);          // Sisa izq
                FillBox(tex, 68, 58, 6, 12, cut);          // Sisa der
                FillBox(tex, 29, 21, 38, 9, mid);          // Bolsillo inferior
                FillBox(tex, 31, 38, 34, 15, mid);         // Placa pectoral
                FillBox(tex, 47, 21, 2, 32, new Color(0.55f, 0.65f, 0.78f, 0.85f));
            }
            else if (itemId == 4) // Granada HE
            {
                FillEllipse(tex, 48, 39, 22, 26, hi);      // Cuerpo ovalado
                FillBox(tex, 26, 36, 44, 4, mid);          // Banda fragmentacion
                FillBox(tex, 28, 48, 40, 3, mid);
                FillBox(tex, 41, 64, 14, 10, mid);         // Espoleta superior
                FillBox(tex, 37, 72, 22, 5, hi);           // Tapa palanca
                FillBox(tex, 59, 29, 7, 42, mid);          // Palanca seguridad
                FillRing(tex, 31, 69, 4, 8, hi);           // Anilla izquierda
            }
            else if (itemId == 5) // Granada Flash
            {
                FillBox(tex, 34, 16, 28, 48, hi);          // Cilindro central
                FillBox(tex, 34, 22, 28, 6, mid);          // Banda inferior
                FillBox(tex, 34, 48, 28, 6, mid);          // Banda superior
                FillBox(tex, 40, 64, 16, 10, mid);         // Cabezal
                FillBox(tex, 36, 72, 24, 5, hi);           // Corona superior
                FillBox(tex, 63, 24, 6, 45, mid);          // Palanca lateral
                FillRing(tex, 30, 69, 4, 8, hi);           // Anilla izquierda
            }
            else if (itemId == 6) // Granada Humo (M18 + nube)
            {
                FillBox(tex, 32, 14, 26, 48, hi);          // Bote cilíndrico M18
                FillBox(tex, 32, 22, 26, 5, mid);          // Banda inferior
                FillBox(tex, 32, 46, 26, 5, mid);          // Banda superior
                FillBox(tex, 38, 62, 14, 8, mid);          // Cabezal
                FillBox(tex, 35, 69, 20, 4, hi);           // Corona
                FillBox(tex, 59, 24, 5, 42, mid);          // Palanca
                FillRing(tex, 28, 66, 4, 7, hi);           // Anilla
                FillEllipse(tex, 68, 66, 10, 8, mid);      // Nube de humo
                FillEllipse(tex, 76, 74, 9, 7, hi);
                FillEllipse(tex, 62, 76, 8, 6, mid);
            }
            else if (itemId == 7) // AKM
            {
                FillQuadTilt(tex, 10, 22, 28, 16, -6, mid); // Culata madera
                FillBox(tex, 38, 28, 46, 15, hi);           // Cajón mecanismos
                FillQuadTilt(tex, 42, 12, 10, 16, -4, mid); // Empuñadura
                FillQuadTilt(tex, 66, 8, 12, 21, 9, hi);    // Cargador curvo AK
                FillBox(tex, 84, 30, 34, 11, mid);          // Guardamanos
                FillBox(tex, 118, 34, 30, 5, hi);           // Cañón
                FillBox(tex, 134, 39, 6, 8, hi);            // Mira frontal
            }
            else if (itemId == 8) // M16A2
            {
                FillBox(tex, 10, 25, 28, 16, mid);          // Culata fija M16
                FillBox(tex, 38, 27, 44, 15, hi);           // Cajón mecanismos
                FillBox(tex, 44, 42, 34, 7, hi);            // Asa de transporte
                FillQuadTilt(tex, 42, 11, 10, 16, -4, hi);  // Empuñadura
                FillQuadTilt(tex, 64, 10, 11, 18, 4, mid);  // Cargador STANAG
                FillBox(tex, 82, 30, 38, 10, mid);          // Guardamanos largo
                FillBox(tex, 118, 38, 7, 10, hi);           // Mira A2
                FillBox(tex, 120, 33, 30, 5, mid);          // Cañón
            }
            else if (itemId == 9) // Remington 870
            {
                FillQuadTilt(tex, 10, 20, 32, 16, -5, mid); // Culata escopeta
                FillBox(tex, 42, 28, 38, 13, hi);           // Cajón mecanismos
                FillBox(tex, 80, 34, 68, 6, hi);            // Cañón largo
                FillBox(tex, 80, 27, 54, 5, mid);           // Tubo cargador inferior
                FillBox(tex, 92, 25, 26, 9, hi);            // Corredera pump
            }
            else if (itemId == 10) // L96A1 Sniper
            {
                FillBox(tex, 8, 24, 30, 16, mid);           // Culata L96
                FillBox(tex, 38, 28, 50, 12, hi);           // Chasis
                FillBox(tex, 48, 44, 42, 8, hi);            // Mira telescópica
                FillBox(tex, 56, 40, 24, 4, mid);           // Montura mira
                FillBox(tex, 60, 16, 14, 12, mid);          // Cargador sniper
                FillBox(tex, 88, 33, 64, 5, hi);            // Cañón largo
                FillBox(tex, 118, 18, 6, 14, mid);          // Bípode
            }
            else if (itemId == 11) // Dual MAC-10
            {
                FillBox(tex, 22, 28, 36, 16, hi);           // MAC-10 izq cuerpo
                FillBox(tex, 58, 33, 20, 7, mid);           // Silenciador 1
                FillBox(tex, 34, 10, 10, 18, mid);          // Cargador 1
                FillBox(tex, 88, 28, 36, 16, hi);           // MAC-10 der cuerpo
                FillBox(tex, 124, 33, 20, 7, mid);          // Silenciador 2
                FillBox(tex, 100, 10, 10, 18, mid);         // Cargador 2
            }
            else if (itemId == 12) // Chaleco + Casco
            {
                // Chaleco en mitad inferior
                FillBox(tex, 24, 8, 48, 38, mid);
                FillBox(tex, 26, 46, 12, 10, mid);
                FillBox(tex, 58, 46, 12, 10, mid);
                FillDisc(tex, 48, 51, 11, cut);
                FillBox(tex, 32, 14, 32, 18, new Color(0.7f, 0.78f, 0.88f, 0.9f));
                // Casco balístico encima
                FillEllipse(tex, 48, 74, 18, 13, hi);
                FillBox(tex, 30, 64, 36, 11, hi);
                FillBox(tex, 27, 62, 42, 4, mid);           // Visera táctica
                FillBox(tex, 35, 59, 6, 6, mid);            // Correa izq
                FillBox(tex, 55, 59, 6, 6, mid);            // Correa der
            }
            else if (itemId == 13) // Kit de Desactivación (Alicates + Estuche)
            {
                // Estuche táctico izquierdo
                FillBox(tex, 16, 18, 28, 52, mid);
                FillBox(tex, 20, 56, 20, 10, hi);
                FillBox(tex, 22, 26, 16, 22, new Color(0.6f, 0.7f, 0.82f, 0.9f));
                // Alicates tácticos derecho
                FillQuadTilt(tex, 48, 14, 8, 28, 9, mid);   // Mango izq
                FillQuadTilt(tex, 74, 14, 8, 28, -9, mid);  // Mango der
                FillBox(tex, 55, 39, 19, 10, hi);           // Eje
                FillQuadTilt(tex, 53, 49, 8, 24, 4, hi);    // Punta izq
                FillQuadTilt(tex, 69, 49, 8, 24, -4, hi);   // Punta der
                FillDisc(tex, 64, 44, 4, mid);
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static void FillBox(Texture2D tex, int x0, int y0, int w, int h, Color c)
        {
            for (int y = Mathf.Max(0, y0); y < Mathf.Min(tex.height, y0 + h); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(tex.width, x0 + w); x++)
                    tex.SetPixel(x, y, c);
        }

        private static void FillQuadTilt(Texture2D tex, int x0, int y0, int w, int h, int topDx, Color c)
        {
            for (int row = 0; row < h; row++)
            {
                int y = y0 + row;
                if (y < 0 || y >= tex.height) continue;
                int shift = Mathf.RoundToInt((row / (float)Mathf.Max(1, h)) * topDx);
                for (int col = 0; col < w; col++)
                {
                    int x = x0 + col + shift;
                    if (x >= 0 && x < tex.width) tex.SetPixel(x, y, c);
                }
            }
        }

        private static void FillDisc(Texture2D tex, int cx, int cy, int r, Color c)
        {
            int r2 = r * r;
            for (int y = Mathf.Max(0, cy - r); y <= Mathf.Min(tex.height - 1, cy + r); y++)
                for (int x = Mathf.Max(0, cx - r); x <= Mathf.Min(tex.width - 1, cx + r); x++)
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r2)
                        tex.SetPixel(x, y, c);
        }

        private static void FillEllipse(Texture2D tex, int cx, int cy, int rx, int ry, Color c)
        {
            for (int y = Mathf.Max(0, cy - ry); y <= Mathf.Min(tex.height - 1, cy + ry); y++)
            {
                float ny = (y - cy) / (float)Mathf.Max(1, ry);
                for (int x = Mathf.Max(0, cx - rx); x <= Mathf.Min(tex.width - 1, cx + rx); x++)
                {
                    float nx = (x - cx) / (float)Mathf.Max(1, rx);
                    if (nx * nx + ny * ny <= 1f) tex.SetPixel(x, y, c);
                }
            }
        }

        public static readonly Color[] CrosshairPalette =
        {
            new Color(0.24f, 1.00f, 0.34f, 1f),
            new Color(0.25f, 0.85f, 1.00f, 1f),
            new Color(0.98f, 0.82f, 0.20f, 1f),
            new Color(1.00f, 1.00f, 1.00f, 1f),
            new Color(1.00f, 0.24f, 0.22f, 1f)
        };
        public static readonly string[] CrosshairColorNames = { "Verde", "Cian", "Amarillo", "Blanco", "Rojo" };

        private static bool _chLoaded;
        public static int CrosshairColorIndex = 0;
        public static float CrosshairLength = 12f;
        public static float CrosshairThickness = 3f;
        public static float CrosshairGap = 5f;
        public static bool CrosshairCenterDot = false;
        public static bool CrosshairDynamic = true;

        public static Color CurrentCrosshairColor =>
            CrosshairPalette[Mathf.Clamp(CrosshairColorIndex, 0, CrosshairPalette.Length - 1)];

        public static void EnsureCrosshairPrefsLoaded()
        {
            if (_chLoaded) return;
            _chLoaded = true;
            CrosshairColorIndex = Mathf.Clamp(PlayerPrefs.GetInt("Kereke_CH_Color", 0), 0, CrosshairPalette.Length - 1);
            CrosshairLength = Mathf.Clamp(PlayerPrefs.GetFloat("Kereke_CH_Len", 12f), 4f, 22f);
            CrosshairThickness = Mathf.Clamp(PlayerPrefs.GetFloat("Kereke_CH_Thick", 3f), 1.5f, 6f);
            CrosshairGap = Mathf.Clamp(PlayerPrefs.GetFloat("Kereke_CH_Gap", 5f), 2f, 14f);
            CrosshairCenterDot = PlayerPrefs.GetInt("Kereke_CH_Dot", 0) == 1;
            CrosshairDynamic = PlayerPrefs.GetInt("Kereke_CH_Dyn", 1) == 1;
        }

        public static void SaveCrosshairPrefs()
        {
            PlayerPrefs.SetInt("Kereke_CH_Color", CrosshairColorIndex);
            PlayerPrefs.SetFloat("Kereke_CH_Len", CrosshairLength);
            PlayerPrefs.SetFloat("Kereke_CH_Thick", CrosshairThickness);
            PlayerPrefs.SetFloat("Kereke_CH_Gap", CrosshairGap);
            PlayerPrefs.SetInt("Kereke_CH_Dot", CrosshairCenterDot ? 1 : 0);
            PlayerPrefs.SetInt("Kereke_CH_Dyn", CrosshairDynamic ? 1 : 0);
        }

        public static void ApplyCrosshairLayout(
            RectTransform left,
            RectTransform right,
            RectTransform top,
            RectTransform bottom,
            RectTransform dot,
            float currentSpread)
        {
            EnsureCrosshairPrefsLoaded();
            Color col = CurrentCrosshairColor;
            float len = CrosshairLength;
            float thick = CrosshairThickness;
            float dynExtra = CrosshairDynamic ? Mathf.Clamp(currentSpread * 160f, 0f, 16f) : 0f;
            float gap = CrosshairGap + dynExtra;
            float offset = gap + len * 0.5f;

            void ApplyTick(RectTransform rt, float w, float h, Vector2 pos)
            {
                if (rt == null) return;
                rt.sizeDelta = new Vector2(w, h);
                rt.anchoredPosition = pos;
                var img = rt.GetComponent<UnityEngine.UI.Image>();
                if (img != null) img.color = col;
            }

            ApplyTick(left, len, thick, new Vector2(-offset, 0f));
            ApplyTick(right, len, thick, new Vector2(offset, 0f));
            ApplyTick(top, thick, len, new Vector2(0f, offset));
            ApplyTick(bottom, thick, len, new Vector2(0f, -offset));

            if (dot != null)
            {
                dot.gameObject.SetActive(CrosshairCenterDot);
                if (CrosshairCenterDot)
                {
                    dot.sizeDelta = new Vector2(thick + 1f, thick + 1f);
                    dot.anchoredPosition = Vector2.zero;
                    var img = dot.GetComponent<UnityEngine.UI.Image>();
                    if (img != null) img.color = col;
                }
            }
        }

        private static void FillRing(Texture2D tex, int cx, int cy, int rIn, int rOut, Color c)
        {
            int in2 = rIn * rIn;
            int out2 = rOut * rOut;
            for (int y = Mathf.Max(0, cy - rOut); y <= Mathf.Min(tex.height - 1, cy + rOut); y++)
            {
                for (int x = Mathf.Max(0, cx - rOut); x <= Mathf.Min(tex.width - 1, cx + rOut); x++)
                {
                    int d2 = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                    if (d2 >= in2 && d2 <= out2) tex.SetPixel(x, y, c);
                }
            }
        }
    }
}
