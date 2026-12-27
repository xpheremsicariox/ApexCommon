using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Rage;

namespace ApexCommon
{
    /// <summary>
    /// Optional, zero-dependency ELS Legacy (ELS.asi) and native siren compatibility bridge.
    /// Preserves Code 3 lighting, silences player sirens upon exit, and protects silent Code 2 vehicles.
    /// </summary>
    public static class ElsCompatibilityBridge
    {
        private static bool _initialized;
        private static bool _elsAsiPresent;
        private static readonly HashSet<uint> ElsModelHashes = new HashSet<uint>();

        /// <summary>ELS.ini Toggle_SIRN key (default D1 / '1', VK 49).</summary>
        public static Keys LegacySirenToggleKey { get; set; } = Keys.D1;

        /// <summary>When true, sends a single hardware-scan key pulse to silence audible ELS.asi sirens on exit.</summary>
        public static bool AllowLegacyKeyPulse { get; set; } = true;

        /// <summary>True when ELS.asi is present in the GTA V root folder.</summary>
        public static bool IsElsAsiInstalled
        {
            get
            {
                EnsureInitialized();
                return _elsAsiPresent;
            }
        }

        /// <summary>Re-scans ELS.asi presence, VCF vehicle models, and ELS.ini Toggle_SIRN keybind.</summary>
        public static void Initialize()
        {
            _initialized = false;
            EnsureInitialized();
        }

        private static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            ElsModelHashes.Clear();

            try
            {
                string root = AppDomain.CurrentDomain.BaseDirectory;
                _elsAsiPresent = File.Exists(Path.Combine(root, "ELS.asi"));

                if (_elsAsiPresent)
                {
                    ScanVcfDirectory(Path.Combine(root, "ELS"));
                    ReadElsIniToggleKey(Path.Combine(root, "ELS.ini"));
                }

                SuiteDiagnostics.SetIntegrationStatus("ApexCommon", "ELS Legacy bridge",
                    _elsAsiPresent
                        ? $"ELS.asi detected ({ElsModelHashes.Count} VCF models indexed; Toggle_SIRN={LegacySirenToggleKey})"
                        : "ELS.asi not present (using native/DLS siren control)");
            }
            catch (ThreadAbortException) { throw; }
            catch (Exception ex)
            {
                Game.LogTrivial("[ApexCommon] ElsCompatibilityBridge probe warning: " + ex.GetType().Name);
            }
        }

        /// <summary>
        /// True ONLY if ELS.asi is installed AND this specific vehicle model has an ELS VCF XML file.
        /// Prevents skipping non-ELS / DLS / PR partner cruisers just because ELS.asi is in the game root.
        /// </summary>
        public static bool IsElsControlledVehicle(Vehicle vehicle)
        {
            EnsureInitialized();
            if (!_elsAsiPresent || !SafeExecution.IsValidEntity(vehicle)) return false;

            try
            {
                return ElsModelHashes.Count > 0 && ElsModelHashes.Contains(vehicle.Model.Hash);
            }
            catch (ThreadAbortException) { throw; }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Silences player cruiser siren on exit while keeping Code 3 lights active and leaving silent Code 2 cars untouched.
        /// </summary>
        public static bool TrySilencePlayerVehicleOnExit(
            Vehicle vehicle,
            bool wasNativeCode3Audible,
            bool wasElsToneAudible)
        {
            if (!SafeExecution.IsValidEntity(vehicle)) return false;

            try
            {
                // Code 1 (lights off): nothing to silence.
                if (!vehicle.IsSirenOn) return false;

                if (IsElsControlledVehicle(vehicle))
                {
                    NativeSafe.SetVanillaSirenMuted(vehicle, true);

                    // Protect silent Stage 3 / Code 2 ELS cruisers: only pulse Toggle_SIRN if ELS tone was tracked active.
                    if (AllowLegacyKeyPulse && wasElsToneAudible && IsGameForeground())
                    {
                        PulseKeyOnFiber(LegacySirenToggleKey);
                        return true;
                    }
                    return false;
                }

                // Non-ELS / DLS / Vanilla / BlueLine Realism:
                // Protect already-silent Code 2 cruisers (IsSirenOn && IsSirenSilent).
                if (!wasNativeCode3Audible || vehicle.IsSirenSilent)
                    return false;

                NativeSafe.SetVanillaSirenMuted(vehicle, true);
                return true;
            }
            catch (ThreadAbortException) { throw; }
            catch
            {
                return false;
            }
        }

        private static void ScanVcfDirectory(string elsFolder)
        {
            if (!Directory.Exists(elsFolder)) return;

            foreach (string xml in Directory.EnumerateFiles(elsFolder, "*.xml", SearchOption.AllDirectories))
            {
                string modelName = Path.GetFileNameWithoutExtension(xml);
                if (!string.IsNullOrWhiteSpace(modelName))
                {
                    ElsModelHashes.Add(Game.GetHashKey(modelName.Trim()));
                }
            }
        }

        private static void ReadElsIniToggleKey(string iniPath)
        {
            if (!File.Exists(iniPath) || new FileInfo(iniPath).Length > 512 * 1024) return;

            foreach (string raw in File.ReadAllLines(iniPath))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("//") || line.StartsWith(";") || line.StartsWith("["))
                    continue;

                int slash = line.IndexOf("//", StringComparison.Ordinal);
                if (slash >= 0) line = line.Substring(0, slash).Trim();

                int eq = line.IndexOf('=');
                if (eq <= 0) continue;

                string k = line.Substring(0, eq).Trim();
                string v = line.Substring(eq + 1).Trim();
                if (k.Equals("Toggle_SIRN", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(v, out int vk) && vk > 0 && vk < 256)
                {
                    LegacySirenToggleKey = (Keys)vk;
                    return;
                }
            }
        }

        private static bool IsGameForeground()
        {
            try
            {
                IntPtr hwnd = GetForegroundWindow();
                if (hwnd == IntPtr.Zero) return false;
                GetWindowThreadProcessId(hwnd, out uint pid);
                using (Process current = Process.GetCurrentProcess())
                    return pid == (uint)current.Id;
            }
            catch
            {
                return false;
            }
        }

        private static void PulseKeyOnFiber(Keys key)
        {
            byte vk = (byte)((int)key & 0xFF);
            byte scan = (byte)MapVirtualKey(vk, 0);

            GameFiber.StartNew(() =>
            {
                try
                {
                    keybd_event(vk, scan, 0, UIntPtr.Zero);
                    GameFiber.Sleep(35);
                    keybd_event(vk, scan, KeyEventKeyUp, UIntPtr.Zero);
                }
                catch (ThreadAbortException) { throw; }
                catch { }
            }, "ApexCommon.ElsSirenCutoff");
        }

        private const uint KeyEventKeyUp = 0x0002;

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint uCode, uint uMapType);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
    }
}
