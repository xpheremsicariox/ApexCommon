using System;
using System.Threading;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Rage;

namespace ApexCommon
{
    public enum VoiceDispatchProvider
    {
        None = 0,
        BlueLineRealism = 1,
        GrammarPolice = 2
    }

    /// <summary>
    /// Universal zero-dependency runtime bridge supporting BOTH BlueLine Realism (BLR) and GrammarPolice (GP),
    /// with independent PR backup routing and no guessed provider methods
    /// and provider-aware Push-To-Talk (PTT) detection for siren audio ducking.
    /// </summary>
    public static class VoiceDispatchBridge
    {
        private static bool _initialized;
        private static uint _lastAssemblyProbeMs;

        private static Assembly _blrAssembly;
        private static Assembly _gpAssembly;
        private static bool _panicAttempted;
        private static uint _lastPanicAttempt;
        private static int _panicInProgress;
        // Optional explicit radio choice; automatic selection prefers loaded providers.
        public static VoiceDispatchProvider? PreferredProvider { get; set; }
        public static string LastPanicResult { get; private set; } = "Not requested";

        public static VoiceDispatchProvider ActiveProvider { get; private set; } = VoiceDispatchProvider.None;
        public static Keys DetectedPttKey { get; private set; } = Keys.None;
        public static Keys DetectedPttModifier { get; private set; } = Keys.None;
        public static Keys OverridePttKey { get; set; } = Keys.None;
        public static ControllerButtons OverridePttButton { get; set; } = ControllerButtons.None;

        public static bool IsBlueLineRealismActive => ActiveProvider == VoiceDispatchProvider.BlueLineRealism;
        public static bool IsGrammarPoliceActive => ActiveProvider == VoiceDispatchProvider.GrammarPolice;

        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            ProbeInstalledVoiceMods();
            DetectPttBindingsForActiveProvider();
        }

        /// <summary>
        /// Updates live Push-To-Talk (PTT) status across BLR, GrammarPolice, keyboard overrides, or controller buttons,
        /// and publishes ApexSuiteBus.IsRadioPttActive for automatic siren ducking.
        /// </summary>
        public static bool UpdatePttState()
        {
            if (!_initialized) Initialize();

            uint now = Game.GameTime;
            // Refresh provider availability and PTT configuration every four seconds.
            if (unchecked(now - _lastAssemblyProbeMs) >= 4000)
            {
                _lastAssemblyProbeMs = now;
                ProbeInstalledVoiceMods();
                DetectPttBindingsForActiveProvider();
            }

            bool pttHeld = false;

            // 1. Explicit user INI override key / controller button
            if (OverridePttKey != Keys.None && Game.IsKeyDownRightNow(OverridePttKey))
            {
                pttHeld = true;
            }
            else if (OverridePttButton != ControllerButtons.None && Game.IsControllerButtonDownRightNow(OverridePttButton))
            {
                pttHeld = true;
            }

            // Only documented bindings or explicit overrides; no inferred listening properties.

            // 3. Auto-detected PTT key from the active provider's config
            if (!pttHeld && OverridePttKey == Keys.None && OverridePttButton == ControllerButtons.None && DetectedPttKey != Keys.None)
            {
                bool modOk = DetectedPttModifier == Keys.None || Game.IsKeyDownRightNow(DetectedPttModifier);
                if (modOk && Game.IsKeyDownRightNow(DetectedPttKey))
                {
                    pttHeld = true;
                }
            }

            ApexSuiteBus.SetRadioPttActive(pttHeld);
            return pttHeld;
        }

        /// <summary>
        /// Legacy bool means handled or suppressed, not proof that units arrived.
        /// True also prevents caller fallback after an uncertain invocation or cooldown.
        /// </summary>
        public static bool TryDispatchPanicBackup(out string providerUsed)
        {
            providerUsed = "Policing Redefined";
            if (Interlocked.CompareExchange(ref _panicInProgress, 1, 0) != 0)
                return true;
            bool invocationStarted = false;
            try
            {
                uint now = Game.GameTime;
                if (_panicAttempted && unchecked(now - _lastPanicAttempt) < 60000)
                {
                    LastPanicResult = "Cooldown: no additional request";
                    return true;
                }
                Assembly pr = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a =>
                    string.Equals(a.GetName().Name, "PolicingRedefined", StringComparison.OrdinalIgnoreCase));
                Type api = pr?.GetType("PolicingRedefined.API.BackupAPI", false);
                MethodInfo method = api?.GetMethod("RequestPanicBackup", BindingFlags.Public | BindingFlags.Static,
                    null, new[] { typeof(bool), typeof(bool) }, null);
                if (method == null || method.ReturnType != typeof(bool))
                {
                    providerUsed = "Fleet Stage 3";
                    LastPanicResult = "PR API unavailable; no external request";
                    return false;
                }
                _panicAttempted = true;
                _lastPanicAttempt = now;
                invocationStarted = true;
                try
                {
                    bool accepted = (bool)method.Invoke(null, new object[] { true, false });
                    LastPanicResult = accepted ? "PR accepted" : "PR returned false; fallback suppressed";
                }
                catch (ThreadAbortException) { throw; }
                catch (Exception ex)
                {
                    LastPanicResult = "PR result unknown; fallback suppressed";
                    Game.LogTrivial("[ApexCommon] Panic invocation warning: " + ex.GetType().Name);
                }
                SuiteDiagnostics.SetIntegrationStatus("ApexCommon", "Panic backup", LastPanicResult);
                return true;
            }
            catch (ThreadAbortException) { throw; }
            catch (Exception ex)
            {
                LastPanicResult = invocationStarted ? "PR result unknown; fallback suppressed" : "Panic capability check failed";
                Game.LogTrivial("[ApexCommon] Panic bridge: " + ex.GetType().Name);
                if (!invocationStarted) providerUsed = "Fleet Stage 3";
                return invocationStarted;
            }
            finally { Interlocked.Exchange(ref _panicInProgress, 0); }
        }

        private static void ProbeInstalledVoiceMods()
        {
            try
            {
                Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
                _blrAssembly = loaded.FirstOrDefault(a =>
                    string.Equals(a.GetName().Name, "BlueLineRealism", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a.GetName().Name, "BlueLine_Realism", StringComparison.OrdinalIgnoreCase));
                _gpAssembly = loaded.FirstOrDefault(a =>
                    string.Equals(a.GetName().Name, "GrammarPolice", StringComparison.OrdinalIgnoreCase));
                bool blr = _blrAssembly != null || File.Exists("Plugins/LSPDFR/BlueLine_Realism.dll") ||
                    File.Exists("Plugins/LSPDFR/BlueLineRealism.dll");
                bool gp = _gpAssembly != null || File.Exists("Plugins/LSPDFR/GrammarPolice.dll");
                ActiveProvider = SelectProvider(blr, gp);
                ApexSuiteBus.ActiveVoiceDispatchName = ActiveProvider == VoiceDispatchProvider.BlueLineRealism ? "BlueLine Realism" :
                    ActiveProvider == VoiceDispatchProvider.GrammarPolice ? "GrammarPolice" : "None";
                SuiteDiagnostics.SetIntegrationStatus("ApexCommon", "Voice dispatch",
                    ActiveProvider + " (binding detection only)");
            }
            catch (ThreadAbortException) { throw; }
            catch (Exception ex) { Game.LogTrivial("[ApexCommon] Voice probe: " + ex.GetType().Name); }
        }

        private static VoiceDispatchProvider SelectProvider(bool blrAvailable, bool gpAvailable)
        {
            if (PreferredProvider == VoiceDispatchProvider.BlueLineRealism)
                return blrAvailable ? VoiceDispatchProvider.BlueLineRealism : VoiceDispatchProvider.None;
            if (PreferredProvider == VoiceDispatchProvider.GrammarPolice)
                return gpAvailable ? VoiceDispatchProvider.GrammarPolice : VoiceDispatchProvider.None;
            if (PreferredProvider.HasValue) return VoiceDispatchProvider.None;

            if (_blrAssembly != null) return VoiceDispatchProvider.BlueLineRealism;
            if (_gpAssembly != null) return VoiceDispatchProvider.GrammarPolice;
            if (blrAvailable) return VoiceDispatchProvider.BlueLineRealism;
            return gpAvailable ? VoiceDispatchProvider.GrammarPolice : VoiceDispatchProvider.None;
        }

        private static void DetectPttBindingsForActiveProvider()
        {
            try
            {
                DetectedPttKey = Keys.None;
                DetectedPttModifier = Keys.None;

                string[] blrCandidates = new[]
                {
                    "Plugins/LSPDFR/BlueLine_Realism.ini",
                    "Plugins/LSPDFR/BlueLineRealism.ini",
                    "Plugins/LSPDFR/BlueLineRealism/BlueLineRealism.ini",
                    "Plugins/LSPDFR/BlueLineRealism/config.ini",
                    "Plugins/LSPDFR/BlueLineRealism/settings.ini",
                    "Plugins/LSPDFR/BlueLineRealism/config.json",
                    "Plugins/LSPDFR/BlueLineRealism/settings.json",
                    "Plugins/LSPDFR/BLR.ini"
                };

                string[] gpCandidates = new[]
                {
                    "Plugins/LSPDFR/GrammarPolice/custom.ini",
                    "Plugins/LSPDFR/GrammarPolice/default.ini",
                    "Plugins/LSPDFR/GrammarPolice.ini"
                };

                // Strictly scan ONLY the active provider's config files so a leftover GP folder never hijacks BLR (and vice versa)
                if (ActiveProvider == VoiceDispatchProvider.BlueLineRealism)
                {
                    if (TryScanCandidateFiles(blrCandidates, "BLR")) return;
                    // BLR documents Right Alt as its default; wait for a generated INI or explicit override instead of guessing.
                }
                else if (ActiveProvider == VoiceDispatchProvider.GrammarPolice)
                {
                    if (TryScanCandidateFiles(gpCandidates, "GrammarPolice")) return;
                    DetectedPttKey = Keys.RMenu; // GrammarPolice untouched default (Right Alt)
                }
                // No provider detected: do not read leftover configurations.
            }
            catch (ThreadAbortException) { throw; }
            catch (Exception ex)
            {
                Game.LogTrivial("[ApexCommon] PTT config scan warning: " + ex.Message);
            }
        }

        private static bool TryScanCandidateFiles(string[] paths, string label)
        {
            foreach (string path in paths)
            {
                if (!File.Exists(path) || new FileInfo(path).Length > 1024 * 1024) continue;
                if (path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryExtractPttKeyFromJsonFile(path, out Keys jk))
                    {
                        DetectedPttKey = jk;
                        Game.LogTrivial($"[ApexCommon] Auto-detected {label} PTT key ({DetectedPttKey}) from {path}.");
                        return true;
                    }
                }
                else if (TryExtractPttKeyFromIniFile(path, out Keys ik, out Keys im))
                {
                    DetectedPttKey = ik;
                    DetectedPttModifier = im;
                    Game.LogTrivial($"[ApexCommon] Auto-detected {label} PTT key ({DetectedPttKey}) from {path}.");
                    return true;
                }
            }
            return false;
        }

        private static bool TryExtractPttKeyFromJsonFile(string filePath, out Keys foundKey)
        {
            foundKey = Keys.None;
            string json = File.ReadAllText(filePath);
            Match m = Regex.Match(json, "\"(?:PushToTalkKey|pttKey|ptt_key|RadioKey|TalkKey)\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase);
            if (m.Success && TryParseFlexibleKey(m.Groups[1].Value.Trim(), out Keys parsed))
            {
                foundKey = parsed;
                return true;
            }
            return false;
        }

        private static bool TryExtractPttKeyFromIniFile(string filePath, out Keys foundKey, out Keys foundMod)
        {
            foundKey = Keys.None;
            foundMod = Keys.None;

            string[] keyNames = new[]
            {
                "PushToTalkKey", "PTTKey", "PTT", "DispatchKey", "DispatchPrimaryKey", "TalkKey", "RadioKey"
            };
            string[] modNames = new[]
            {
                "PushToTalkModifier", "PTTModifier", "DispatchModifierKey", "DispatchSecondaryKey"
            };

            bool keyFound = false;
            foreach (string rawLine in File.ReadAllLines(filePath))
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith(";") || line.StartsWith("#") || line.StartsWith("//") || line.StartsWith("["))
                    continue;

                int eq = line.IndexOf('=');
                if (eq <= 0) continue;

                string k = line.Substring(0, eq).Trim();
                string v = line.Substring(eq + 1).Trim();
                int commentIdx = v.IndexOf(';');
                if (commentIdx >= 0) v = v.Substring(0, commentIdx).Trim();
                int slashIdx = v.IndexOf("//", StringComparison.Ordinal);
                if (slashIdx >= 0) v = v.Substring(0, slashIdx).Trim();

                if (keyNames.Any(n => k.Equals(n, StringComparison.OrdinalIgnoreCase)))
                {
                    if (TryParseFlexibleKey(v, out Keys parsed))
                    {
                        foundKey = parsed;
                        keyFound = true;
                    }
                }
                else if (modNames.Any(n => k.Equals(n, StringComparison.OrdinalIgnoreCase)))
                {
                    if (TryParseFlexibleKey(v, out Keys parsedMod))
                    {
                        foundMod = parsedMod;
                    }
                }
            }

            return keyFound;
        }

        private static bool TryParseFlexibleKey(string raw, out Keys key)
        {
            key = Keys.None;
            if (string.IsNullOrWhiteSpace(raw)) return false;

            raw = raw.Trim();
            if (raw.Length == 1 && char.IsDigit(raw[0]))
            {
                key = (Keys)((int)Keys.D0 + (raw[0] - '0'));
                return true;
            }
            if (string.Equals(raw.Replace(" ", ""), "RightAlt", StringComparison.OrdinalIgnoreCase))
            {
                key = Keys.RMenu;
                return true;
            }
            if (string.Equals(raw.Replace(" ", ""), "LeftAlt", StringComparison.OrdinalIgnoreCase))
            {
                key = Keys.LMenu;
                return true;
            }
            return Enum.TryParse(raw, true, out key) && Enum.IsDefined(typeof(Keys), key);
        }

    }
}
