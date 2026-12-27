using System.Collections.Generic;
using System.Windows.Forms;
using Rage;

namespace ApexCommon
{
    public static class InputHelper
    {
        private static readonly Dictionary<string, uint> LastTriggerTimes = new Dictionary<string, uint>();
        private static readonly HashSet<string> HeldActions = new HashSet<string>();

        public static bool IsKeyComboJustPressed(string actionId, Keys modifier, Keys key, uint cooldownMs = 280)
        {
            SuiteDiagnostics.ObserveKeyBinding(actionId, modifier, key);
            if (key == Keys.None) return false;

            bool keyDown = Game.IsKeyDownRightNow(key);
            bool modDown = IsModifierSatisfied(modifier);

            if (!keyDown || !modDown)
            {
                HeldActions.Remove(actionId);
                return false;
            }

            // Allow smooth hold-to-repeat for short slider/HUD-nudge intervals (<= 120ms); strict single-press edge trigger otherwise
            bool allowHoldRepeat = cooldownMs <= 120;
            if (!allowHoldRepeat && HeldActions.Contains(actionId))
            {
                return false;
            }

            uint now = Game.GameTime;
            if (LastTriggerTimes.TryGetValue(actionId, out uint last) && (now - last) < cooldownMs)
            {
                return false;
            }

            HeldActions.Add(actionId);
            LastTriggerTimes[actionId] = now;
            return true;
        }

        private static bool IsModifierSatisfied(Keys modifier)
        {
            if (modifier == Keys.None) return true;
            if (modifier == Keys.Menu)
                return Game.IsKeyDownRightNow(Keys.Menu) || Game.IsKeyDownRightNow(Keys.LMenu) || Game.IsKeyDownRightNow(Keys.RMenu);
            if (modifier == Keys.ControlKey)
                return Game.IsKeyDownRightNow(Keys.ControlKey) || Game.IsKeyDownRightNow(Keys.LControlKey) || Game.IsKeyDownRightNow(Keys.RControlKey);
            if (modifier == Keys.ShiftKey)
                return Game.IsKeyDownRightNow(Keys.ShiftKey) || Game.IsKeyDownRightNow(Keys.LShiftKey) || Game.IsKeyDownRightNow(Keys.RShiftKey);

            return Game.IsKeyDownRightNow(modifier);
        }

        public static string FormatKeyCombo(Keys modifier, Keys key)
        {
            return FriendlyInput.Describe(key, modifier);
        }
    }
}
