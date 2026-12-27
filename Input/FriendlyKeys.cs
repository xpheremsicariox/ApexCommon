using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace ApexCommon
{
    /// <summary>Shared display names for Windows Forms keyboard and mouse keys.</summary>
    public static class FriendlyKeys
    {
        // Credit to PeterU for creating this list
        private static readonly Dictionary<Keys, string> Names = new Dictionary<Keys, string>
        {
            [Keys.A] = "A",
            [Keys.Add] = "+",
            [Keys.Alt] = "Alt",
            [Keys.Apps] = "Apps",
            [Keys.Attn] = "Attn",
            [Keys.B] = "B",
            [Keys.Back] = "Backspace",
            [Keys.BrowserBack] = "Browser Back",
            [Keys.BrowserFavorites] = "Browser Favorites",
            [Keys.BrowserForward] = "Browser Forward",
            [Keys.BrowserHome] = "Browser Home",
            [Keys.BrowserRefresh] = "Browser Refresh",
            [Keys.BrowserSearch] = "Browser Search",
            [Keys.BrowserStop] = "Browser Stop",
            [Keys.C] = "C",
            [Keys.Cancel] = "Cancel",
            [Keys.Capital] = "Caps Lock",
            [Keys.Clear] = "Clear",
            [Keys.Control] = "Control",
            [Keys.ControlKey] = "Control",
            [Keys.Crsel] = "Crsel",
            [Keys.D] = "D",
            [Keys.D0] = "0",
            [Keys.D1] = "1",
            [Keys.D2] = "2",
            [Keys.D3] = "3",
            [Keys.D4] = "4",
            [Keys.D5] = "5",
            [Keys.D6] = "6",
            [Keys.D7] = "7",
            [Keys.D8] = "8",
            [Keys.D9] = "9",
            [Keys.Decimal] = "Numpad .",
            [Keys.Delete] = "Delete",
            [Keys.Divide] = "/",
            [Keys.Down] = "Down",
            [Keys.E] = "E",
            [Keys.End] = "End",
            [Keys.Enter] = "Enter",
            [Keys.EraseEof] = "Erase EOF",
            [Keys.Escape] = "Esc",
            [Keys.Execute] = "Execute",
            [Keys.Exsel] = "Exsel",
            [Keys.F] = "F",
            [Keys.F1] = "F1",
            [Keys.F10] = "F10",
            [Keys.F11] = "F11",
            [Keys.F12] = "F12",
            [Keys.F13] = "F13",
            [Keys.F14] = "F14",
            [Keys.F15] = "F15",
            [Keys.F16] = "F16",
            [Keys.F17] = "F17",
            [Keys.F18] = "F18",
            [Keys.F19] = "F19",
            [Keys.F2] = "F2",
            [Keys.F20] = "F20",
            [Keys.F21] = "F21",
            [Keys.F22] = "F22",
            [Keys.F23] = "F23",
            [Keys.F24] = "F24",
            [Keys.F3] = "F3",
            [Keys.F4] = "F4",
            [Keys.F5] = "F5",
            [Keys.F6] = "F6",
            [Keys.F7] = "F7",
            [Keys.F8] = "F8",
            [Keys.F9] = "F9",
            [Keys.FinalMode] = "IME Final Mode",
            [Keys.G] = "G",
            [Keys.H] = "H",
            [Keys.HangulMode] = "Hangul Mode",
            [Keys.HanjaMode] = "Hanja Mode",
            [Keys.Help] = "Help",
            [Keys.Home] = "Home",
            [Keys.I] = "I",
            [Keys.IMEAccept] = "IME Accept",
            [Keys.IMEConvert] = "IME Convert",
            [Keys.IMEModeChange] = "IME Mode Change",
            [Keys.IMENonconvert] = "IME Non-convert",
            [Keys.Insert] = "Insert",
            [Keys.J] = "J",
            [Keys.JunjaMode] = "Junja Mode",
            [Keys.K] = "K",
            [Keys.KeyCode] = "Key Code",
            [Keys.L] = "L",
            [Keys.LaunchApplication1] = "Start Application 1",
            [Keys.LaunchApplication2] = "Start Application 2",
            [Keys.LaunchMail] = "Mail",
            [Keys.LButton] = "Left click",
            [Keys.LControlKey] = "Left Ctrl",
            [Keys.Left] = "Left",
            [Keys.LineFeed] = "Line Feed",
            [Keys.LMenu] = "Left Alt",
            [Keys.LShiftKey] = "Left Shift",
            [Keys.LWin] = "Left Windows key",
            [Keys.M] = "M",
            [Keys.MButton] = "Middle click",
            [Keys.MediaNextTrack] = "Next Track",
            [Keys.MediaPlayPause] = "Play Pause",
            [Keys.MediaPreviousTrack] = "Previous Track",
            [Keys.MediaStop] = "Stop",
            [Keys.Menu] = "Alt",
            [Keys.Modifiers] = "Modifiers",
            [Keys.Multiply] = "*",
            [Keys.N] = "N",
            [Keys.NoName] = "NoName",
            [Keys.None] = "[none]",
            [Keys.NumLock] = "Num Lock",
            [Keys.NumPad0] = "Numpad 0",
            [Keys.NumPad1] = "Numpad 1",
            [Keys.NumPad2] = "Numpad 2",
            [Keys.NumPad3] = "Numpad 3",
            [Keys.NumPad4] = "Numpad 4",
            [Keys.NumPad5] = "Numpad 5",
            [Keys.NumPad6] = "Numpad 6",
            [Keys.NumPad7] = "Numpad 7",
            [Keys.NumPad8] = "Numpad 8",
            [Keys.NumPad9] = "Numpad 9",
            [Keys.O] = "O",
            [Keys.Oem1] = "Oem 1",
            [Keys.Oem102] = "Oem 102",
            [Keys.Oem2] = "/",
            [Keys.Oem3] = "'",
            [Keys.Oem4] = "Oem 4",
            [Keys.Oem5] = "\\",
            [Keys.Oem6] = "]",
            [Keys.Oem7] = "Oem 7",
            [Keys.Oem8] = "Oem 8",
            [Keys.OemClear] = "Clear",
            [Keys.Oemcomma] = ",",
            [Keys.OemMinus] = "-",
            [Keys.OemPeriod] = ".",
            [Keys.Oemplus] = "+",
            [Keys.P] = "P",
            [Keys.Pa1] = "Pa1",
            [Keys.Packet] = "Packet",
            [Keys.PageDown] = "Page Down",
            [Keys.PageUp] = "Page Up",
            [Keys.Pause] = "Pause",
            [Keys.Play] = "Play",
            [Keys.Print] = "Print",
            [Keys.PrintScreen] = "Print Screen",
            [Keys.ProcessKey] = "Process Key",
            [Keys.Q] = "Q",
            [Keys.R] = "R",
            [Keys.RButton] = "Right click",
            [Keys.RControlKey] = "Right Ctrl",
            [Keys.Right] = "Right",
            [Keys.RMenu] = "Right Alt",
            [Keys.RShiftKey] = "Right Shift",
            [Keys.RWin] = "Right Windows key",
            [Keys.S] = "S",
            [Keys.Scroll] = "Scroll Lock",
            [Keys.Select] = "Select",
            [Keys.SelectMedia] = "Select Media",
            [Keys.Separator] = "Separator",
            [Keys.Shift] = "Shift",
            [Keys.ShiftKey] = "Shift",
            [Keys.Sleep] = "Sleep",
            [Keys.Space] = "Space",
            [Keys.Subtract] = "-",
            [Keys.T] = "T",
            [Keys.Tab] = "Tab",
            [Keys.U] = "U",
            [Keys.Up] = "Up",
            [Keys.V] = "V",
            [Keys.VolumeDown] = "Volume Down",
            [Keys.VolumeMute] = "Volume Mute",
            [Keys.VolumeUp] = "Volume Up",
            [Keys.W] = "W",
            [Keys.X] = "X",
            [Keys.XButton1] = "Mouse X1",
            [Keys.XButton2] = "Mouse X2",
            [Keys.Y] = "Y",
            [Keys.Z] = "Z",
            [Keys.Zoom] = "Zoom",
        };

        // Ambiguous labels are for display only. Use explicit enum names such
        // as Add/Oemplus, Divide/Oem2, Subtract/OemMinus, Clear/OemClear in INIs.
        private static readonly Dictionary<string, Keys> UniqueNames = BuildUniqueNames();

        private static Dictionary<string, Keys> BuildUniqueNames()
        {
            var result = new Dictionary<string, Keys>(StringComparer.OrdinalIgnoreCase);
            var ambiguous = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in Names)
            {
                int code = (int)pair.Key;
                if (code < 0 || code > 254 || ambiguous.Contains(pair.Value)) continue;
                Keys previous;
                if (result.TryGetValue(pair.Value, out previous) && previous != pair.Key)
                {
                    result.Remove(pair.Value);
                    ambiguous.Add(pair.Value);
                }
                else result[pair.Value] = pair.Key;
            }
            return result;
        }

        public static string GetName(Keys key)
        {
            string value;
            return Names.TryGetValue(key, out value) ? value : key.ToString();
        }

        public static bool TryParseName(string name, out Keys key)
        {
            key = Keys.None;
            return !string.IsNullOrWhiteSpace(name) && UniqueNames.TryGetValue(name.Trim(), out key);
        }
    }
}
