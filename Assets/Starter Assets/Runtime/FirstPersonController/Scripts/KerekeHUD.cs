using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// KerekeHUD v3 - Authentic Counter-Strike 1.6 HUD
    /// Reference: cs16 hud screenshot - green monochrome, monospace digits
    /// Layout:
    ///   TOP-LEFT: Radar circle (placeholder)
    ///   TOP-RIGHT: Money ($12720)
    ///   BOTTOM-LEFT: Health (+100) | Armor icon | Money small
    ///   BOTTOM-CENTER: Timer (8:52)
    ///   BOTTOM-RIGHT: Ammo (30 / 90)
    ///   CENTER: Crosshair (+) - pixel perfect tiny
    /// </summary>
    public class KerekeHUD : MonoBehaviour
    {
        private WeaponManager _wm;
        private Texture2D _pix;

        // CS 1.6 color palette - everything is a shade of bright green
        private static readonly Color CS_GREEN        = new Color(0.18f, 1.00f, 0.22f, 1.00f);  // bright neon green
        private static readonly Color CS_GREEN_DIM    = new Color(0.08f, 0.70f, 0.10f, 0.90f);  // darker green
        private static readonly Color CS_GREEN_SHADOW = new Color(0f, 0f, 0f, 0.95f);            // black shadow
        private static readonly Color CS_RED          = new Color(1.00f, 0.15f, 0.10f, 1.00f);  // critical HP
        private static readonly Color CS_YELLOW       = new Color(1.00f, 0.85f, 0.10f, 1.00f);  // money / warning

        // Font
        private Font _font;
        private GUIStyle _st_large;   // 16px bold - ammo digits, health (CS 1.6 compact)
        private GUIStyle _st_medium;  // 13px bold - secondary info
        private GUIStyle _st_small;   // 11px bold - tiny labels
        private bool _stylesReady;

        // Round timer (placeholder - will come from GameManager later)
        private float _roundStartTime;
        private float _roundDuration = 115f; // 1:55 like CS 1.6

        private void Awake()
        {
            _wm = GetComponent<WeaponManager>();
            _pix = new Texture2D(1, 1);
            _pix.SetPixel(0, 0, Color.white);
            _pix.Apply();
            _roundStartTime = Time.time;
        }

        private void EnsureStyles()
        {
            if (_stylesReady) return;
            // Try monospace / impact fonts common on Windows for digital display
            string[] fonts = { "Consolas", "Courier New", "Lucida Console", "Arial" };
            _font = Font.CreateDynamicFontFromOSFont(fonts, 24);

            _st_large = BuildStyle(16);
            _st_medium = BuildStyle(13);
            _st_small  = BuildStyle(11);
            _stylesReady = true;
        }

        private GUIStyle BuildStyle(int size)
        {
            return new GUIStyle(GUI.skin.label)
            {
                font = _font,
                fontSize = size,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                clipping = TextClipping.Overflow
            };
        }

        // =====================================================================
        // OnGUI
        // =====================================================================
        private void OnGUI()
        {
            if (_wm == null) return;
            EnsureStyles();

            float W = Screen.width;
            float H = Screen.height;

            if (!_wm.IsDead)
            {
                DrawCrosshair(W, H);
            }
            DrawBottomLeftHUD(W, H);
            DrawBottomRightAmmo(W, H);
            DrawBottomCenterTimer(W, H);
            DrawRadar(W, H);
            DrawPlantDefuseBar(W, H);
            DrawWeaponSwitchBar(W, H);
            DrawTeamAndDeathHUD(W, H);
        }

        // =====================================================================
        // 1. CROSSHAIR - pixel-perfect CS 1.6 "+" at center
        //    cl_crosshairsize 1 / cl_crosshairthickness 0
        // =====================================================================
        private void DrawCrosshair(float W, float H)
        {
            float cx = W * 0.5f;
            float cy = H * 0.5f;

            // Dynamic gap based on current spread (CS 1.6 formula)
            float spread = (_wm != null) ? _wm.CurrentSpread : 0f;
            float gap  = Mathf.Clamp(spread * 90f + 2.0f, 2.0f, 10.0f);
            float len  = 4.0f;   // line length in pixels
            float thk  = 1.0f;   // 1 pixel thick

            // Shadow pass (black 1px offset)
            GUI.color = CS_GREEN_SHADOW;
            // Left
            GUI.DrawTexture(new Rect(cx - gap - len - 1, cy - thk / 2f - 1, len + 2, thk + 2), _pix);
            // Right
            GUI.DrawTexture(new Rect(cx + gap - 1, cy - thk / 2f - 1, len + 2, thk + 2), _pix);
            // Top
            GUI.DrawTexture(new Rect(cx - thk / 2f - 1, cy - gap - len - 1, thk + 2, len + 2), _pix);
            // Bottom
            GUI.DrawTexture(new Rect(cx - thk / 2f - 1, cy + gap - 1, thk + 2, len + 2), _pix);

            // Green pass
            GUI.color = CS_GREEN;
            GUI.DrawTexture(new Rect(cx - gap - len, cy - thk / 2f, len, thk), _pix);
            GUI.DrawTexture(new Rect(cx + gap, cy - thk / 2f, len, thk), _pix);
            GUI.DrawTexture(new Rect(cx - thk / 2f, cy - gap - len, thk, len), _pix);
            GUI.DrawTexture(new Rect(cx - thk / 2f, cy + gap, thk, len), _pix);

            GUI.color = Color.white;
        }

        // =====================================================================
        // 2. BOTTOM-LEFT HUD - "+100 | armor | C4"
        //    CS 1.6 style: green monospace digits, icon glyphs
        // =====================================================================
        private void DrawBottomLeftHUD(float W, float H)
        {
            float x = 10f;
            float y = H - 32f;

            // 2a. Health "+100"
            int hp = Mathf.RoundToInt(_wm != null ? _wm.health : 100f);
            Color hpCol = hp <= 20 ? CS_RED : CS_GREEN;
            string hpStr = $"+{hp}";
            DrawShadowText(new Rect(x, y, 60, 26), hpStr, _st_large, hpCol);

            // 2b. Armor glyph (small shield-like box) + value
            x += 64f;
            int armor = Mathf.RoundToInt(_wm != null ? _wm.armor : 100f);
            Color armorCol = armor <= 0 ? CS_GREEN_DIM : CS_GREEN;

            // Draw a small square "helmet" icon (3x3 pixel block)
            GUI.color = armorCol;
            GUI.DrawTexture(new Rect(x, y + 7f, 6f, 6f), _pix); // body
            GUI.DrawTexture(new Rect(x + 1f, y + 5f, 4f, 3f), _pix); // top
            GUI.color = Color.white;

            var armorStyle = new GUIStyle(_st_medium) { alignment = TextAnchor.MiddleLeft };
            DrawShadowText(new Rect(x + 9f, y + 2f, 42, 24), $"{armor}", armorStyle, armorCol);

            // 2c. If holding C4 bomb
            if (HasSlot(4))
            {
                x += 46f;
                float flash = Mathf.PingPong(Time.time * 3f, 1f) > 0.5f ? 1f : 0f;
                Color c4Col = Color.Lerp(CS_GREEN_DIM, CS_RED, flash);
                DrawShadowText(new Rect(x, y, 42, 26), "C4", _st_large, c4Col);
            }
        }

        // =====================================================================
        // 3. BOTTOM-RIGHT - Ammo "30 / 90"
        // =====================================================================
        private void DrawBottomRightAmmo(float W, float H)
        {
            var cur = _wm?.CurrentWeapon;
            if (cur == null) return;

            float y = H - 32f;

            if (cur.slotNumber == 3) // Knife
            {
                float x = W - 60f;
                DrawShadowText(new Rect(x, y, 55, 26), "----", _st_large, CS_GREEN_DIM);
            }
            else if (cur.slotNumber == 4) // C4
            {
                float x = W - 40f;
                DrawShadowText(new Rect(x, y, 36, 26), "C4", _st_large, CS_RED);
            }
            else
            {
                // "clip / reserve" with divider
                int clip  = cur.currentClipAmmo;
                int res   = cur.reserveAmmo;
                Color clipCol = clip <= 5 ? CS_RED : CS_GREEN;
                Color resCol  = CS_GREEN_DIM;

                string clipStr = clip.ToString();
                string resStr  = res.ToString();

                // right-align: reserve first
                float rsvW = 30f;
                float divW = 9f;
                float clpW = 30f;
                float totalW = clpW + divW + rsvW;
                float x = W - totalW - 8f;

                DrawShadowText(new Rect(x, y, clpW, 26), clipStr, _st_large, clipCol);
                DrawShadowText(new Rect(x + clpW, y, divW, 26), "/", _st_large, CS_GREEN_DIM);
                DrawShadowText(new Rect(x + clpW + divW, y, rsvW, 26), resStr, _st_large, resCol);
            }
        }

        // =====================================================================
        // 4. BOTTOM-CENTER - Round timer "8:52"
        // =====================================================================
        private void DrawBottomCenterTimer(float W, float H)
        {
            float elapsed = Time.time - _roundStartTime;
            float remaining = Mathf.Max(0f, _roundDuration - elapsed);
            int mins = (int)(remaining / 60f);
            int secs = (int)(remaining % 60f);
            string timeStr = $"{mins}:{secs:D2}";

            var timerStyle = new GUIStyle(_st_large) { alignment = TextAnchor.MiddleCenter };
            float tw = 50f;
            float tx = (W - tw) * 0.5f;
            DrawShadowText(new Rect(tx, H - 32f, tw, 26), timeStr, timerStyle, CS_GREEN);

            // Small clock icon (tiny square glyph like CS 1.6)
            GUI.color = CS_GREEN;
            float iconX = tx - 11f;
            GUI.DrawTexture(new Rect(iconX, H - 28f, 7f, 7f), _pix);
            GUI.DrawTexture(new Rect(iconX + 1f, H - 30f, 5f, 2f), _pix);
            GUI.DrawTexture(new Rect(iconX + 1f, H - 22f, 5f, 2f), _pix);
            GUI.DrawTexture(new Rect(iconX - 2f, H - 27f, 2f, 5f), _pix);
            GUI.DrawTexture(new Rect(iconX + 7f, H - 27f, 2f, 5f), _pix);
            GUI.color = Color.white;
        }

        // =====================================================================
        // 5. RADAR - top-left green circle (placeholder, CS style)
        // =====================================================================
        private void DrawRadar(float W, float H)
        {
            float r = Mathf.Min(W, H) * 0.065f; // ~6.5% - más pequeño como CS 1.6
            float cx = r + 6f;
            float cy = r + 6f;

            // Draw circle approximation with thin pixel ring
            DrawPixelCircle(cx, cy, r, CS_GREEN_DIM, 1.5f);

            // Green fill (semi-transparent)
            GUI.color = new Color(CS_GREEN_DIM.r, CS_GREEN_DIM.g, CS_GREEN_DIM.b, 0.18f);
            // Simple quad fill approximating circle (not perfect but CS 1.6 style)
            int steps = 16;
            float sr = r * 0.9f;
            for (int i = 0; i < steps; i++) {
                float angle = i * Mathf.PI * 2f / steps;
                float nx = Mathf.Cos(angle) * sr;
                float ny = Mathf.Sin(angle) * sr;
                float nextAngle = (i + 1) * Mathf.PI * 2f / steps;
                float nnx = Mathf.Cos(nextAngle) * sr;
                float nny = Mathf.Sin(nextAngle) * sr;
                // Draw a narrow quad from center to edge
                GUI.DrawTexture(new Rect(cx + nx - 2, cy + ny - 2, 4, 4), _pix);
            }
            GUI.color = Color.white;

            // "N" / compass dot at top
            GUI.color = CS_GREEN;
            GUI.DrawTexture(new Rect(cx - 1, cy - r + 1, 3, 3), _pix);
            GUI.color = Color.white;

            // Player dot (tiny white dot at center)
            DrawPixelRect(cx - 2f, cy - 2f, 4f, 4f, CS_GREEN);
        }

        // =====================================================================
        // 6. PLANT / DEFUSE progress bar
        // =====================================================================
        private void DrawPlantDefuseBar(float W, float H)
        {
            bool planting  = _wm.IsPlanting;
            bool defusing  = _wm.IsDefusing;
            if (!planting && !defusing)
            {
                if (!_wm.IsDead &&
                    _wm.playerTeam == PlayerTeam.CounterTerrorist &&
                    C4Bomb.Instance != null &&
                    C4Bomb.Instance.isPlanted &&
                    !C4Bomb.Instance.isDefused &&
                    !C4Bomb.Instance.isExploded &&
                    Vector3.Distance(_wm.transform.position, C4Bomb.Instance.transform.position) < 2.8f)
                {
                    var promptStyle = new GUIStyle(_st_medium) { alignment = TextAnchor.MiddleCenter };
                    DrawShadowText(new Rect((W - 340f) * 0.5f, H * 0.62f, 340f, 24f),
                        "Mantén [E] para desactivar la C4", promptStyle, new Color(0.25f, 0.9f, 1f, 1f));
                }
                return;
            }

            float progress  = planting ? _wm.PlantProgress : _wm.DefuseProgress;
            string label    = planting ? "PLANTANDO..." : "DESACTIVANDO...";
            Color barColor  = planting ? CS_YELLOW : new Color(0.2f, 0.9f, 1f, 1f);

            float bw = 220f;
            float bh = 16f;
            float bx = (W - bw) * 0.5f;
            float by = H * 0.5f + 50f;

            // Label
            var labelStyle = new GUIStyle(_st_small) { alignment = TextAnchor.MiddleCenter };
            DrawShadowText(new Rect(bx, by - 20f, bw, 20f), label, labelStyle, barColor);

            // Background
            DrawPixelRect(bx - 1, by - 1, bw + 2, bh + 2, CS_GREEN_SHADOW);
            DrawPixelRect(bx, by, bw, bh, CS_GREEN_DIM * 0.3f);

            // Fill
            DrawPixelRect(bx, by, bw * Mathf.Clamp01(progress), bh, barColor);
        }

        // =====================================================================
        // 7. WEAPON SWITCH BAR - fades out 2s after switch
        // =====================================================================
        private void DrawWeaponSwitchBar(float W, float H)
        {
            if (_wm.weapons == null || _wm.weapons.Count == 0) return;
            float elapsed = Time.time - _wm.LastSwitchTime;
            if (elapsed > 2.0f) return;

            float alpha = Mathf.Clamp01((2.0f - elapsed) / 0.5f);
            int count = _wm.weapons.Count;
            float itemW = 100f;
            float totalW = count * itemW;
            float startX = (W - totalW) * 0.5f;
            float startY = 30f;

            var sws = new GUIStyle(_st_small) { alignment = TextAnchor.MiddleCenter };

            for (int i = 0; i < count; i++)
            {
                var w = _wm.weapons[i];
                bool isCur = (i == _wm.currentWeaponIndex);
                Color col = isCur
                    ? new Color(CS_GREEN.r, CS_GREEN.g, CS_GREEN.b, alpha)
                    : new Color(CS_GREEN_DIM.r, CS_GREEN_DIM.g, CS_GREEN_DIM.b, alpha * 0.6f);

                string lbl = $"[{w.slotNumber}] {w.weaponName.ToUpper()}";
                DrawShadowText(new Rect(startX + i * itemW, startY, itemW, 24f), lbl, sws, col, alpha);
            }
        }

        // =====================================================================
        // Helpers
        // =====================================================================
        private void DrawShadowText(Rect r, string text, GUIStyle style, Color col, float alpha = 1f)
        {
            var prev = style.normal.textColor;

            style.normal.textColor = new Color(0f, 0f, 0f, 0.95f * alpha);
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), text, style);

            style.normal.textColor = new Color(col.r, col.g, col.b, col.a * alpha);
            GUI.Label(r, text, style);

            style.normal.textColor = prev;
        }

        private void DrawPixelRect(float x, float y, float w, float h, Color col)
        {
            GUI.color = col;
            GUI.DrawTexture(new Rect(x, y, w, h), _pix);
            GUI.color = Color.white;
        }

        private void DrawPixelCircle(float cx, float cy, float r, Color col, float thickness)
        {
            int segs = Mathf.Max(24, (int)(r * 3));
            float dt = Mathf.PI * 2f / segs;
            for (int i = 0; i < segs; i++)
            {
                float a = i * dt;
                float px = cx + Mathf.Cos(a) * r;
                float py = cy + Mathf.Sin(a) * r;
                DrawPixelRect(px - thickness * 0.5f, py - thickness * 0.5f, thickness, thickness, col);
            }
        }

        private bool HasSlot(int slot)
        {
            if (_wm == null) return false;
            foreach (var w in _wm.weapons)
                if (w.slotNumber == slot && w.isPossessed) return true;
            return false;
        }

        private void DrawTeamAndDeathHUD(float W, float H)
        {
            bool isCT = _wm.playerTeam == PlayerTeam.CounterTerrorist;
            string teamText = isCT ? "POLICÍA [M]" : "TERRORISTA [M]";
            Color teamCol = isCT ? new Color(0.32f, 0.80f, 1f, 1f) : new Color(1f, 0.72f, 0.22f, 1f);
            var teamStyle = new GUIStyle(_st_medium) { alignment = TextAnchor.UpperRight };
            DrawShadowText(new Rect(W - 220f, 16f, 204f, 24f), teamText, teamStyle, teamCol);

            if (_wm.IsDead)
            {
                DrawPixelRect(0f, 0f, W, H, new Color(0.18f, 0f, 0f, 0.36f));
                var titleStyle = new GUIStyle(_st_large) { alignment = TextAnchor.MiddleCenter, fontSize = 26 };
                var subStyle = new GUIStyle(_st_medium) { alignment = TextAnchor.MiddleCenter };
                DrawShadowText(new Rect((W - 420f) * 0.5f, H * 0.42f, 420f, 36f), "HAS MUERTO", titleStyle, CS_RED);
                DrawShadowText(new Rect((W - 420f) * 0.5f, H * 0.42f + 40f, 420f, 24f), "Esperando siguiente ronda...", subStyle, Color.white);
            }
        }
    }
}
