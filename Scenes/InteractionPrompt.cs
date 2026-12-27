using System;
using System.Collections.Generic;
using System.Windows.Forms;
using Rage;

namespace ApexCommon
{
    /// <summary>One reusable prompt per action. All participating plugins share the same prompt slot.</summary>
    public sealed class InteractionPrompt
    {
        private static readonly Lazy<SessionChannel> Slot =
            new Lazy<SessionChannel>(() => new SessionChannel("Prompt", 16));
        private readonly long token = BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0);
        private readonly Keys key, modifier;
        private readonly int[] buttons;
        private readonly string keyboard, controller;
        private bool armed;

        /// <summary>Configure a keyboard shortcut and a controller chord, for example LB + X. None disables a device.</summary>
        public InteractionPrompt(Keys key = Keys.E, string button = "DPadRight", Keys modifier = Keys.None)
        {
            if (!FriendlyController.TryParseChord(button, out buttons))
                throw new ArgumentException("Invalid controller chord.", nameof(button));
            this.key = key;
            this.modifier = modifier;
            keyboard = FriendlyInput.Describe(key, modifier);
            controller = FriendlyController.DescribeChord(buttons);
        }

        /// <summary>Reads Key, Modifier and Button from a plugin's interaction settings. Invalid entries use defaults.</summary>
        public static InteractionPrompt FromSettings(IDictionary<string, string> settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            string button = FriendlyInput.Value(settings, "Button", "DPadRight");
            if (!FriendlyController.TryParseChord(button, out _)) button = "DPadRight";
            return new InteractionPrompt(FriendlyInput.Key(settings, "Key", Keys.E), button,
                FriendlyInput.Key(settings, "Modifier", Keys.None));
        }

        /// <summary>Call each frame on a game fiber. Only the visible owner can consume a new press.</summary>
        /// <remarks>Pass eligible=false when out of range. A missed frame releases ownership automatically.</remarks>
        public bool Tick(string action, bool eligible = true)
        {
            if (!eligible || string.IsNullOrWhiteSpace(action) || (key == Keys.None && buttons.Length == 0))
            {
                armed = false;
                return false;
            }

            bool pad = FriendlyInput.IsControllerActive();
            bool down = FriendlyInput.KeyDown(key, modifier) || (pad && FriendlyController.ChordDown(buttons));
            if (VoiceDispatchBridge.UpdatePttState())
            {
                armed = false;
                return false;
            }

            var slot = Slot.Value;
            uint frame = unchecked((uint)Game.FrameCount);
            if (!slot.Enter(0)) { armed = false; return false; }
            try
            {
                long owner = slot.View.ReadInt64(0);
                uint elapsed = unchecked(frame - slot.View.ReadUInt32(8));
                if (owner != 0 && elapsed == 0) return false;
                if (owner != token && owner != 0 && elapsed == 1)
                {
                    armed = false;
                    return false;
                }
                if (owner != token || elapsed > 1) armed = false;
                slot.View.Write(0, token);
                slot.View.Write(8, frame);
            }
            finally { slot.Exit(); }

            string label = (pad && buttons.Length > 0) || key == Keys.None ? controller : keyboard;
            Game.DisplayHelp("Press ~y~" + label + "~s~ to " + action + ".", 100);
            bool pressed = armed && down;
            armed = !down;
            return pressed;
        }
    }
}
