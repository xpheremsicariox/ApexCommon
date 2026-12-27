using System;
using System.Collections.Generic;
using System.Windows.Forms;
using Rage;
using Rage.Native;

namespace ApexCommon
{
    // Original Apex implementation: friendly configuration and display names,
    // separate keyboard/controller chords, no external input library dependency.
    public static class FriendlyInput
    {
        private static readonly Dictionary<string, Keys> Aliases =
            new Dictionary<string, Keys>(StringComparer.OrdinalIgnoreCase)
            {
                {"Ctrl", Keys.ControlKey}, {"Control", Keys.ControlKey},
                {"Left Ctrl", Keys.LControlKey}, {"Right Ctrl", Keys.RControlKey},
                {"Shift", Keys.ShiftKey}, {"Left Shift", Keys.LShiftKey}, {"Right Shift", Keys.RShiftKey},
                {"Alt", Keys.Menu}, {"Left Alt", Keys.LMenu}, {"Right Alt", Keys.RMenu},
                {"Esc", Keys.Escape}, {"Backspace", Keys.Back},
                {"Page Up", Keys.PageUp}, {"Page Down", Keys.PageDown}
            };
        public static string Value(IDictionary<string,string> settings, string name, string fallback)
        {
            string value;
            return settings.TryGetValue(name, out value) ? value.Trim() : fallback;
        }
        public static Keys Key(IDictionary<string,string> settings, string name, Keys fallback)
        {
            string value = Value(settings, name, fallback.ToString());
            Keys key;
            if (Aliases.TryGetValue(value, out key)) return key;
            if (value.Length == 1 && value[0] >= '0' && value[0] <= '9')
                return (Keys)((int)Keys.D0 + value[0] - '0');
            if (value.StartsWith("Numpad ", StringComparison.OrdinalIgnoreCase) && value.Length == 8 &&
                value[7] >= '0' && value[7] <= '9')
                return (Keys)((int)Keys.NumPad0 + value[7] - '0');
            if (Enum.TryParse(value, true, out key) && Enum.IsDefined(typeof(Keys), key) && (int)key >= 0 && (int)key <= 254)
                return key;
            if (FriendlyKeys.TryParseName(value, out key)) return key;
            Game.LogTrivial("[ApexCommon] Invalid keyboard setting " + name + "; using " + fallback);
            return fallback;
        }
        public static int Button(IDictionary<string,string> settings, string name, string fallback, string legacy = null)
        {
            string value;
            if (!settings.TryGetValue(name, out value))
            {
                if (legacy == null || !settings.TryGetValue(legacy, out value)) value = fallback;
            }
            int control;
            if (FriendlyController.TryParse(value, out control)) return control;
            Game.LogTrivial("[ApexCommon] Invalid controller setting " + name + "; using " + fallback);
            return FriendlyController.TryParse(fallback, out control) ? control : -1;
        }
        public static string Name(Keys key)
        {
            return FriendlyKeys.GetName(key);
        }
        public static string Name(int control)
        {
            return FriendlyController.GetName(control);
        }
        public static string Describe(Keys key, Keys modifier) =>
            key == Keys.None ? "Disabled" : (modifier == Keys.None ? "" : Name(modifier) + " + ") + Name(key);
        public static string Describe(int button, int first, int second) =>
            button < 0 ? "Disabled" : (first < 0 ? "" : Name(first) + " + ") +
            (second < 0 ? "" : Name(second) + " + ") + Name(button);
        public static bool KeyDown(Keys key, Keys modifier) =>
            key != Keys.None && Game.IsKeyDownRightNow(key) && (modifier == Keys.None || ModifierDown(modifier));
        private static bool ModifierDown(Keys modifier)
        {
            if (modifier == Keys.ControlKey) return Game.IsKeyDownRightNow(Keys.LControlKey) || Game.IsKeyDownRightNow(Keys.RControlKey);
            if (modifier == Keys.ShiftKey) return Game.IsKeyDownRightNow(Keys.LShiftKey) || Game.IsKeyDownRightNow(Keys.RShiftKey);
            if (modifier == Keys.Menu) return Game.IsKeyDownRightNow(Keys.LMenu) || Game.IsKeyDownRightNow(Keys.RMenu);
            return Game.IsKeyDownRightNow(modifier);
        }
        public static bool IsControllerActive() => !NativeFunction.Natives.IS_USING_KEYBOARD_AND_MOUSE<bool>(0);
        private static bool ControlDown(int control) => FriendlyController.IsDown(control);
        public static bool ControllerDown(int button, int first, int second) =>
            button >= 0 && ControlDown(button) && (first < 0 || ControlDown(first)) &&
            (second < 0 || ControlDown(second));
    }
}
