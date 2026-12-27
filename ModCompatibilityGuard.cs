using System;
using System.Collections.Generic;
using System.IO;

namespace ApexCommon
{
    /// <summary>
    /// Advisory-only compatibility diagnostics. Never opens RPF archives or modifies
    /// third-party mod files. Explicit feature decisions belong to the caller.
    /// </summary>
    public static class ModCompatibilityGuard
    {
        private static readonly object Gate = new object();
        private static readonly HashSet<string> Reported = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Reports a deliberate user-configured deferral. Not an OpenIV archive scan.
        /// Feature-specific skips must be implemented by the calling plugin.
        /// </summary>
        public static bool ShouldDefer(string plugin, string feature, bool userIndicatedOverlap)
        {
            if (!userIndicatedOverlap) return false;
            string id = (plugin ?? "Unknown") + "/" + (feature ?? "Unknown");
            lock (Gate)
            {
                if (Reported.Add(id))
                {
                    try
                    {
                        SuiteDiagnostics.SetIntegrationStatus(plugin ?? "Unknown", 
                            "Compatibility: " + (feature ?? "Unknown"),
                            "Deferred by manual OpenIV/other-mod overlap setting");
                    }
                    catch { /* Diagnostic reporting must never interrupt gameplay. */ }
                }
            }
            return true;
        }

        /// <summary>
        /// Non-recursive, read-only check for known *loose* plugin indicators.
        /// Presence is informational and does NOT imply a META replacement or conflict.
        /// </summary>
        public static string[] GetKnownFileIndicators(string gameRoot)
        {
            var found = new List<string>();
            if (string.IsNullOrWhiteSpace(gameRoot)) return found.ToArray();
            string[] names = { "TrainerV.asi", "Menyoo.asi", "Rampage.asi",
                               "ScriptHookV.dll", "dinput8.dll" };
            try
            {
                string root = Path.GetFullPath(gameRoot);
                foreach (string name in names)
                {
                    try
                    {
                        if (File.Exists(Path.Combine(root, name))) found.Add(name);
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    catch (System.Security.SecurityException) { }
                    catch (ArgumentException) { }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
            catch (ArgumentException) { }
            catch (NotSupportedException) { }
            return found.ToArray();
        }

        public static void ResetSession()
        {
            lock (Gate) Reported.Clear();
        }
    }
}
