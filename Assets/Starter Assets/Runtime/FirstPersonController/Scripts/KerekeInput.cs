using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace StarterAssets
{
    public enum GameAction
    {
        MoveForward = 0,
        MoveBackward = 1,
        MoveLeft = 2,
        MoveRight = 3,
        Jump = 4,
        Stealth = 5,
        Crouch = 6,
        Fire = 7,
        Aim = 8,
        Reload = 9,
        Drop = 10,
        Use = 11,
        Inspect = 12,
        Slot1 = 13,
        Slot2 = 14,
        Slot3 = 15,
        Slot4 = 16,
        Slot5 = 17,
        Slot6 = 18,
        BuyMenu = 19,
        Scoreboard = 20,
        Slot7 = 21
    }

    public enum BindingKind
    {
        None = 0,
        Keyboard = 1,
        Mouse = 2
    }

    public struct KeyBind
    {
        public BindingKind Kind;
        public int Code; // UnityEngine.InputSystem.Key (cast int) o Índice de ratón (0=Izq,1=Der,2=Med,3=Back,4=Fwd)

        public KeyBind(BindingKind kind, int code)
        {
            Kind = kind;
            Code = code;
        }

        public bool Matches(KeyBind other) => Kind == other.Kind && Code == other.Code;
    }

    /// <summary>
    /// Gestor central de controles reconfigurables con guardado en PlayerPrefs.
    /// Soporta teclas de teclado y botones de ratón sin depender de teclas fijas.
    /// </summary>
    public static class KerekeInput
    {
        public struct ActionDef
        {
            public GameAction Action;
            public string Label;
            public KeyBind DefaultBind;
        }

        public static readonly ActionDef[] AllActions =
        {
#if ENABLE_INPUT_SYSTEM
            new ActionDef { Action = GameAction.MoveForward,  Label = "Mover adelante",          DefaultBind = new KeyBind(BindingKind.Keyboard, (int)Key.W) },
            new ActionDef { Action = GameAction.MoveBackward, Label = "Mover atrás",             DefaultBind = new KeyBind(BindingKind.Keyboard, (int)Key.S) },
            new ActionDef { Action = GameAction.MoveLeft,     Label = "Mover izquierda",         DefaultBind = new KeyBind(BindingKind.Keyboard, (int)Key.A) },
            new ActionDef { Action = GameAction.MoveRight,    Label = "Mover derecha",           DefaultBind = new KeyBind(BindingKind.Keyboard, (int)Key.D) },
            new ActionDef { Action = GameAction.Jump,         Label = "Saltar",                  DefaultBind = new KeyBind(BindingKind.Keyboard, (int)Key.Space) },
            new ActionDef { Action = GameAction.Stealth,      Label = "Sigilo (sin ruido)",      DefaultBind = new KeyBind(BindingKind.Keyboard, (int)Key.LeftShift) },
            new ActionDef { Action = GameAction.Crouch,       Label = "Agacharse",               DefaultBind = new KeyBind(BindingKind.Keyboard, (int)Key.LeftCtrl) },
            new ActionDef { Action = GameAction.Fire,         Label = "Disparar / Plantar C4",   DefaultBind = new KeyBind(BindingKind.Mouse, 0) },
            new ActionDef { Action = GameAction.Aim,          Label = "Apuntar / Puñalada",      DefaultBind = new KeyBind(BindingKind.Mouse, 1) },
            new ActionDef { Action = GameAction.Reload,       Label = "Recargar arma",           DefaultBind = new KeyBind(BindingKind.Keyboard, (int)Key.R) },
            new ActionDef { Action = GameAction.Use,          Label = "Recoger / Desactivar C4", DefaultBind = new KeyBind(BindingKind.Keyboard, (int)Key.E) },
            new ActionDef { Action = GameAction.Drop,         Label = "Soltar arma o C4",        DefaultBind = new KeyBind(BindingKind.Keyboard, (int)Key.G) },
            new ActionDef { Action = GameAction.Inspect,      Label = "Inspeccionar arma",       DefaultBind = new KeyBind(BindingKind.Keyboard, (int)Key.H) },
            new ActionDef { Action = GameAction.Slot1,        Label = "Arma 1 (Principal)",      DefaultBind = new KeyBind(BindingKind.Keyboard, (int)Key.Digit1) },
            new ActionDef { Action = GameAction.Slot2,        Label = "Arma 2 (Pistola)",        DefaultBind = new KeyBind(BindingKind.Keyboard, (int)Key.Digit2) },
            new ActionDef { Action = GameAction.Slot3,        Label = "Arma 3 (Cuchillo)",       DefaultBind = new KeyBind(BindingKind.Keyboard, (int)Key.Digit3) },
            new ActionDef { Action = GameAction.Slot4,        Label = "Granadas (ciclar)",       DefaultBind = new KeyBind(BindingKind.Keyboard, (int)Key.Digit4) },
            new ActionDef { Action = GameAction.Slot5,        Label = "Bomba C4",                DefaultBind = new KeyBind(BindingKind.Keyboard, (int)Key.Digit5) },
            new ActionDef { Action = GameAction.BuyMenu,      Label = "Tienda de Compra",        DefaultBind = new KeyBind(BindingKind.Keyboard, (int)Key.B) },
            new ActionDef { Action = GameAction.Scoreboard,   Label = "Marcador",                DefaultBind = new KeyBind(BindingKind.Keyboard, (int)Key.Tab) },
#else
            new ActionDef { Action = GameAction.MoveForward,  Label = "Mover adelante",          DefaultBind = new KeyBind(BindingKind.Keyboard, (int)KeyCode.W) },
            new ActionDef { Action = GameAction.MoveBackward, Label = "Mover atrás",             DefaultBind = new KeyBind(BindingKind.Keyboard, (int)KeyCode.S) },
            new ActionDef { Action = GameAction.MoveLeft,     Label = "Mover izquierda",         DefaultBind = new KeyBind(BindingKind.Keyboard, (int)KeyCode.A) },
            new ActionDef { Action = GameAction.MoveRight,    Label = "Mover derecha",           DefaultBind = new KeyBind(BindingKind.Keyboard, (int)KeyCode.D) },
            new ActionDef { Action = GameAction.Jump,         Label = "Saltar",                  DefaultBind = new KeyBind(BindingKind.Keyboard, (int)KeyCode.Space) },
            new ActionDef { Action = GameAction.Stealth,      Label = "Sigilo (sin ruido)",      DefaultBind = new KeyBind(BindingKind.Keyboard, (int)KeyCode.LeftShift) },
            new ActionDef { Action = GameAction.Crouch,       Label = "Agacharse",               DefaultBind = new KeyBind(BindingKind.Keyboard, (int)KeyCode.LeftControl) },
            new ActionDef { Action = GameAction.Fire,         Label = "Disparar / Plantar C4",   DefaultBind = new KeyBind(BindingKind.Mouse, 0) },
            new ActionDef { Action = GameAction.Aim,          Label = "Apuntar / Puñalada",      DefaultBind = new KeyBind(BindingKind.Mouse, 1) },
            new ActionDef { Action = GameAction.Reload,       Label = "Recargar arma",           DefaultBind = new KeyBind(BindingKind.Keyboard, (int)KeyCode.R) },
            new ActionDef { Action = GameAction.Use,          Label = "Recoger / Desactivar C4", DefaultBind = new KeyBind(BindingKind.Keyboard, (int)KeyCode.E) },
            new ActionDef { Action = GameAction.Drop,         Label = "Soltar arma o C4",        DefaultBind = new KeyBind(BindingKind.Keyboard, (int)KeyCode.G) },
            new ActionDef { Action = GameAction.Inspect,      Label = "Inspeccionar arma",       DefaultBind = new KeyBind(BindingKind.Keyboard, (int)KeyCode.H) },
            new ActionDef { Action = GameAction.Slot1,        Label = "Arma 1 (Principal)",      DefaultBind = new KeyBind(BindingKind.Keyboard, (int)KeyCode.Alpha1) },
            new ActionDef { Action = GameAction.Slot2,        Label = "Arma 2 (Pistola)",        DefaultBind = new KeyBind(BindingKind.Keyboard, (int)KeyCode.Alpha2) },
            new ActionDef { Action = GameAction.Slot3,        Label = "Arma 3 (Cuchillo)",       DefaultBind = new KeyBind(BindingKind.Keyboard, (int)KeyCode.Alpha3) },
            new ActionDef { Action = GameAction.Slot4,        Label = "Granadas (ciclar)",       DefaultBind = new KeyBind(BindingKind.Keyboard, (int)KeyCode.Alpha4) },
            new ActionDef { Action = GameAction.Slot5,        Label = "Bomba C4",                DefaultBind = new KeyBind(BindingKind.Keyboard, (int)KeyCode.Alpha5) },
            new ActionDef { Action = GameAction.BuyMenu,      Label = "Tienda de Compra",        DefaultBind = new KeyBind(BindingKind.Keyboard, (int)KeyCode.B) },
            new ActionDef { Action = GameAction.Scoreboard,   Label = "Marcador",                DefaultBind = new KeyBind(BindingKind.Keyboard, (int)KeyCode.Tab) },
#endif
        };

        private static readonly Dictionary<GameAction, KeyBind> _bindings = new Dictionary<GameAction, KeyBind>();
        private static bool _loaded;

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            _bindings.Clear();

            if (PlayerPrefs.GetInt("Kereke_SlotsSchema_v2", 0) == 0)
            {
                PlayerPrefs.DeleteKey($"Kereke_Key_{(int)GameAction.Slot4}");
                PlayerPrefs.DeleteKey($"Kereke_Key_{(int)GameAction.Slot5}");
                PlayerPrefs.DeleteKey($"Kereke_Key_{(int)GameAction.Slot6}");
                PlayerPrefs.DeleteKey($"Kereke_Key_{(int)GameAction.Slot7}");
                PlayerPrefs.SetInt("Kereke_SlotsSchema_v2", 1);
                PlayerPrefs.Save();
            }

            for (int i = 0; i < AllActions.Length; i++)
            {
                var def = AllActions[i];
                string prefKey = $"Kereke_Key_{(int)def.Action}";
                string raw = PlayerPrefs.GetString(prefKey, string.Empty);
                if (!string.IsNullOrEmpty(raw) && TryDeserialize(raw, out KeyBind parsed))
                {
                    _bindings[def.Action] = parsed;
                }
                else
                {
                    _bindings[def.Action] = def.DefaultBind;
                }
            }
        }

        public static KeyBind GetBinding(GameAction action)
        {
            EnsureLoaded();
            if (_bindings.TryGetValue(action, out KeyBind b)) return b;
            for (int i = 0; i < AllActions.Length; i++)
            {
                if (AllActions[i].Action == action) return AllActions[i].DefaultBind;
            }
            return default;
        }

        public static void SetBinding(GameAction action, KeyBind newBind)
        {
            EnsureLoaded();
            if (newBind.Kind == BindingKind.None) return;

            KeyBind prev = GetBinding(action);

            // Si otra acción tenía esta misma tecla, intercambiar ambas para no dejar huecos ni conflictos
            GameAction? conflictAction = null;
            foreach (var kv in _bindings)
            {
                if (kv.Key != action && kv.Value.Matches(newBind))
                {
                    conflictAction = kv.Key;
                    break;
                }
            }
            if (conflictAction.HasValue)
            {
                _bindings[conflictAction.Value] = prev;
                SaveOne(conflictAction.Value, prev);
            }

            _bindings[action] = newBind;
            SaveOne(action, newBind);
            PlayerPrefs.Save();
        }

        public static void ResetDefaults()
        {
            _loaded = true;
            _bindings.Clear();
            for (int i = 0; i < AllActions.Length; i++)
            {
                var def = AllActions[i];
                _bindings[def.Action] = def.DefaultBind;
                SaveOne(def.Action, def.DefaultBind);
            }
            PlayerPrefs.Save();
        }

        private static void SaveOne(GameAction action, KeyBind bind)
        {
            string s = bind.Kind == BindingKind.Mouse ? $"M:{bind.Code}" : $"K:{bind.Code}";
            PlayerPrefs.SetString($"Kereke_Key_{(int)action}", s);
        }

        private static bool TryDeserialize(string raw, out KeyBind bind)
        {
            bind = default;
            if (raw.StartsWith("M:") && int.TryParse(raw.Substring(2), out int mCode))
            {
                bind = new KeyBind(BindingKind.Mouse, Mathf.Clamp(mCode, 0, 4));
                return true;
            }
            if (raw.StartsWith("K:") && int.TryParse(raw.Substring(2), out int kCode))
            {
                bind = new KeyBind(BindingKind.Keyboard, kCode);
                return kCode > 0;
            }
            return false;
        }

        public static bool IsHeld(GameAction action)
        {
            KeyBind b = GetBinding(action);
            if (IsBindHeld(b)) return true;

            // Comodín clásico: 'C' también agacha mientras Agachar siga por defecto en Ctrl Izq y 'C' no esté ocupado por otra acción
#if ENABLE_INPUT_SYSTEM
            if (action == GameAction.Crouch && b.Kind == BindingKind.Keyboard && b.Code == (int)Key.LeftCtrl)
            {
                if (!IsKeyboardKeyBoundToAny((int)Key.C) && Keyboard.current != null && Keyboard.current.cKey.isPressed)
                    return true;
            }
#else
            if (action == GameAction.Crouch && b.Kind == BindingKind.Keyboard && b.Code == (int)KeyCode.LeftControl)
            {
                if (!IsKeyboardKeyBoundToAny((int)KeyCode.C) && Input.GetKey(KeyCode.C))
                    return true;
            }
#endif
            return false;
        }

        public static bool WasPressedThisFrame(GameAction action)
        {
            KeyBind b = GetBinding(action);
            return IsBindPressedThisFrame(b);
        }

        public static Vector2 GetMoveVector()
        {
            float x = 0f;
            float y = 0f;
            if (IsHeld(GameAction.MoveForward)) y += 1f;
            if (IsHeld(GameAction.MoveBackward)) y -= 1f;
            if (IsHeld(GameAction.MoveRight)) x += 1f;
            if (IsHeld(GameAction.MoveLeft)) x -= 1f;
            return new Vector2(x, y);
        }

        public static string GetLabel(GameAction action)
        {
            KeyBind b = GetBinding(action);
            if (b.Kind == BindingKind.Mouse)
            {
                switch (b.Code)
                {
                    case 0: return "Click Izq";
                    case 1: return "Click Der";
                    case 2: return "Click Rueda";
                    case 3: return "Ratón Atrás";
                    case 4: return "Ratón Adel.";
                    default: return $"Ratón {b.Code + 1}";
                }
            }
#if ENABLE_INPUT_SYSTEM
            var key = (Key)b.Code;
            switch (key)
            {
                case Key.LeftShift: return "Shift Izq";
                case Key.RightShift: return "Shift Der";
                case Key.LeftCtrl: return "Ctrl Izq";
                case Key.RightCtrl: return "Ctrl Der";
                case Key.LeftAlt: return "Alt Izq";
                case Key.RightAlt: return "Alt Gr";
                case Key.Space: return "Espacio";
                case Key.UpArrow: return "Flecha Arr";
                case Key.DownArrow: return "Flecha Abj";
                case Key.LeftArrow: return "Flecha Izq";
                case Key.RightArrow: return "Flecha Der";
                case Key.Digit0: return "0";
                case Key.Digit1: return "1";
                case Key.Digit2: return "2";
                case Key.Digit3: return "3";
                case Key.Digit4: return "4";
                case Key.Digit5: return "5";
                case Key.Digit6: return "6";
                case Key.Digit7: return "7";
                case Key.Digit8: return "8";
                case Key.Digit9: return "9";
                default: return key.ToString();
            }
#else
            return ((KeyCode)b.Code).ToString();
#endif
        }

        public static bool TryCapturePressedInput(out KeyBind captured, out bool cancelled)
        {
            captured = default;
            cancelled = false;

#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                if (Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    cancelled = true;
                    return false;
                }
                foreach (KeyControl kc in Keyboard.current.allKeys)
                {
                    if (kc == null || !kc.wasPressedThisFrame) continue;
                    Key k = kc.keyCode;
                    if (k == Key.None || k == Key.Escape || k == Key.PrintScreen ||
                        k == Key.CapsLock || k == Key.NumLock || k == Key.ScrollLock ||
                        k == Key.LeftMeta || k == Key.RightMeta || k == Key.ContextMenu)
                    {
                        continue;
                    }
                    captured = new KeyBind(BindingKind.Keyboard, (int)k);
                    return true;
                }
            }

            if (Mouse.current != null)
            {
                if (Mouse.current.leftButton.wasPressedThisFrame)   { captured = new KeyBind(BindingKind.Mouse, 0); return true; }
                if (Mouse.current.rightButton.wasPressedThisFrame)  { captured = new KeyBind(BindingKind.Mouse, 1); return true; }
                if (Mouse.current.middleButton.wasPressedThisFrame) { captured = new KeyBind(BindingKind.Mouse, 2); return true; }
                if (Mouse.current.backButton.wasPressedThisFrame)   { captured = new KeyBind(BindingKind.Mouse, 3); return true; }
                if (Mouse.current.forwardButton.wasPressedThisFrame){ captured = new KeyBind(BindingKind.Mouse, 4); return true; }
            }
#else
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                cancelled = true;
                return false;
            }
            for (int m = 0; m <= 4; m++)
            {
                if (Input.GetMouseButtonDown(m))
                {
                    captured = new KeyBind(BindingKind.Mouse, m);
                    return true;
                }
            }
            foreach (KeyCode kc in Enum.GetValues(typeof(KeyCode)))
            {
                if (kc == KeyCode.None || kc == KeyCode.Escape || kc >= KeyCode.Mouse0 && kc <= KeyCode.Mouse6) continue;
                if (Input.GetKeyDown(kc))
                {
                    captured = new KeyBind(BindingKind.Keyboard, (int)kc);
                    return true;
                }
            }
#endif
            return false;
        }

        private static bool IsKeyboardKeyBoundToAny(int code)
        {
            foreach (var kv in _bindings)
            {
                if (kv.Value.Kind == BindingKind.Keyboard && kv.Value.Code == code) return true;
            }
            return false;
        }

        private static bool IsBindHeld(KeyBind b)
        {
#if ENABLE_INPUT_SYSTEM
            if (b.Kind == BindingKind.Keyboard && Keyboard.current != null)
            {
                var kc = Keyboard.current[(Key)b.Code];
                return kc != null && kc.isPressed;
            }
            if (b.Kind == BindingKind.Mouse && Mouse.current != null)
            {
                return GetMouseControl(b.Code)?.isPressed == true;
            }
#else
            if (b.Kind == BindingKind.Keyboard) return Input.GetKey((KeyCode)b.Code);
            if (b.Kind == BindingKind.Mouse) return Input.GetMouseButton(b.Code);
#endif
            return false;
        }

        private static bool IsBindPressedThisFrame(KeyBind b)
        {
#if ENABLE_INPUT_SYSTEM
            if (b.Kind == BindingKind.Keyboard && Keyboard.current != null)
            {
                var kc = Keyboard.current[(Key)b.Code];
                if (kc != null && kc.wasPressedThisFrame) return true;
                // Soporte auxiliar en numpad para dígitos 1-6
                if (b.Code >= (int)Key.Digit1 && b.Code <= (int)Key.Digit6)
                {
                    int offset = b.Code - (int)Key.Digit1;
                    var numKc = Keyboard.current[(Key)((int)Key.Numpad1 + offset)];
                    if (numKc != null && numKc.wasPressedThisFrame) return true;
                }
                return false;
            }
            if (b.Kind == BindingKind.Mouse && Mouse.current != null)
            {
                return GetMouseControl(b.Code)?.wasPressedThisFrame == true;
            }
#else
            if (b.Kind == BindingKind.Keyboard) return Input.GetKeyDown((KeyCode)b.Code);
            if (b.Kind == BindingKind.Mouse) return Input.GetMouseButtonDown(b.Code);
#endif
            return false;
        }

#if ENABLE_INPUT_SYSTEM
        private static ButtonControl GetMouseControl(int code)
        {
            if (Mouse.current == null) return null;
            switch (code)
            {
                case 0: return Mouse.current.leftButton;
                case 1: return Mouse.current.rightButton;
                case 2: return Mouse.current.middleButton;
                case 3: return Mouse.current.backButton;
                case 4: return Mouse.current.forwardButton;
                default: return null;
            }
        }
#endif
    }
}
