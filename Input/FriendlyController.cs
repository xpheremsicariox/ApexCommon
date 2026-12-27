using System;
using System.Collections.Generic;
using Rage;
using Rage.Native;

namespace ApexCommon
{
    /// <summary>Friendly Xbox and PlayStation names for GTA gamepad controls.</summary>
    public static class FriendlyController
    {
        // Frontend control IDs retain existing A/B/X/Y and bumper bindings.
        // Stick directions use GTA movement/look directional controls.
        private static readonly Dictionary<int, string> Names = new Dictionary<int, string>
        {
            [-1] = "None", [201] = "A", [202] = "B", [203] = "X", [204] = "Y",
            [205] = "LB", [206] = "RB", [207] = "LT", [208] = "RT",
            [172] = "DPadUp", [173] = "DPadDown", [174] = "DPadLeft", [175] = "DPadRight",
            [209] = "LS", [210] = "RS", [199] = "Start", [0] = "Back",
            [32] = "LeftStickUp", [33] = "LeftStickDown", [34] = "LeftStickLeft", [35] = "LeftStickRight",
            [4] = "RightStickUp", [5] = "RightStickDown", [6] = "RightStickLeft", [7] = "RightStickRight"
        };
        private static readonly Dictionary<string, int> Aliases = BuildAliases();

        private static string Normalize(string value)
        {
            return (value ?? "").Trim().Replace(" ", "").Replace("_", "").Replace("-", "").ToUpperInvariant();
        }

        private static Dictionary<string, int> BuildAliases()
        {
            var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in Names) result[Normalize(pair.Value)] = pair.Key;
            var aliases = new Dictionary<string, int>
            {
                ["Cross"] = 201, ["Circle"] = 202, ["Square"] = 203, ["Triangle"] = 204,
                ["L1"] = 205, ["R1"] = 206, ["L2"] = 207, ["R2"] = 208,
                ["LeftBumper"] = 205, ["RightBumper"] = 206, ["LeftTrigger"] = 207, ["RightTrigger"] = 208,
                ["L3"] = 209, ["R3"] = 210, ["LeftStickClick"] = 209, ["RightStickClick"] = 210,
                ["LeftThumb"] = 209, ["RightThumb"] = 210, ["Options"] = 199, ["Menu"] = 199,
                ["Select"] = 0, ["View"] = 0, ["Share"] = 0,
                ["Up"] = 172, ["Down"] = 173, ["Left"] = 174, ["Right"] = 175,
                ["LSUp"] = 32, ["LSDown"] = 33, ["LSLeft"] = 34, ["LSRight"] = 35,
                ["RSUp"] = 4, ["RSDown"] = 5, ["RSLeft"] = 6, ["RSRight"] = 7,
                ["Disabled"] = -1
            };
            foreach (var pair in aliases) result[Normalize(pair.Key)] = pair.Value;
            return result;
        }

        public static string GetName(int control)
        {
            string name;
            return Names.TryGetValue(control, out name) ? name : "Control " + control;
        }

        public static bool TryParse(string value, out int control)
        {
            control = -1;
            if (string.IsNullOrWhiteSpace(value)) return false;
            string trimmed = value.Trim();
            if (trimmed.StartsWith("Control ", StringComparison.OrdinalIgnoreCase)) trimmed = trimmed.Substring(8).Trim();
            int numeric;
            if (int.TryParse(trimmed, out numeric))
            {
                if (numeric < -1 || numeric > 360) return false;
                control = numeric;
                return true;
            }
            return Aliases.TryGetValue(Normalize(trimmed), out control);
        }

        /// <summary>Parse a plus-separated chord with up to four distinct controls.</summary>
        public static bool TryParseChord(string value, out int[] controls)
        {
            controls = new int[0];
            if (string.IsNullOrWhiteSpace(value)) return false;
            var parts = value.Split('+');
            if (parts.Length > 4) return false;
            var parsed = new List<int>();
            foreach (string part in parts)
            {
                int control;
                if (!TryParse(part, out control)) return false;
                if (control == -1) return parts.Length == 1;
                if (parsed.Contains(control)) return false;
                parsed.Add(control);
            }
            controls = parsed.ToArray();
            return true;
        }

        public static string DescribeChord(params int[] controls)
        {
            if (controls == null || controls.Length == 0) return "Disabled";
            var names = new List<string>();
            foreach (int control in controls) if (control >= 0) names.Add(GetName(control));
            return names.Count == 0 ? "Disabled" : string.Join(" + ", names);
        }

        public static bool IsDown(int control, float deadzone = 0.45f)
        {
            if (control < 0 || control > 360 || !FriendlyInput.IsControllerActive()) return false;
            if (float.IsNaN(deadzone)) deadzone = 0.45f;
            deadzone = Math.Max(0.15f, Math.Min(0.95f, deadzone));
            if ((control >= 32 && control <= 35) || (control >= 4 && control <= 7) || control == 207 || control == 208)
            {
                float normal = NativeFunction.Natives.GET_CONTROL_NORMAL<float>(0, control);
                float disabled = NativeFunction.Natives.GET_DISABLED_CONTROL_NORMAL<float>(0, control);
                return Math.Max(Math.Abs(normal), Math.Abs(disabled)) >= deadzone;
            }
            return NativeFunction.Natives.IS_CONTROL_PRESSED<bool>(0, control) ||
                NativeFunction.Natives.IS_DISABLED_CONTROL_PRESSED<bool>(0, control);
        }

        public static bool ChordDown(params int[] controls)
        {
            if (controls == null || controls.Length == 0 || controls.Length > 4) return false;
            foreach (int control in controls) if (!IsDown(control)) return false;
            return true;
        }
    }

    /// <summary>Per-action rising-edge state; create one instance per binding.</summary>
    public sealed class ControllerChordState
    {
        private bool held;
        private bool armed;
        private bool triggered;
        private uint lastTrigger;
        public bool JustPressed(uint cooldownMs, params int[] controls)
        {
            bool down = FriendlyController.ChordDown(controls);
            // Require release after initialization or reset to prevent accidental activation.
            if (!down) { held = false; armed = true; return false; }
            if (!armed || held) return false;
            held = true;
            uint now = Game.GameTime;
            if (triggered && unchecked(now - lastTrigger) < cooldownMs) return false;
            triggered = true;
            lastTrigger = now;
            return true;
        }
        public void Reset() { held = false; armed = false; triggered = false; lastTrigger = 0; }
    }
}
