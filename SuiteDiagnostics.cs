using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace ApexCommon
{
    /// <summary>Reports diagnostics from the calling plugin's game domain.</summary>
    public static class SuiteDiagnostics
    {
        private static readonly object Gate = new object();
        private static readonly Dictionary<string, string> Published = new Dictionary<string, string>();
        private static readonly Dictionary<string, Tuple<Keys, Keys>> ObservedBindings = new Dictionary<string, Tuple<Keys, Keys>>();
        private static readonly Lazy<string> Session = new Lazy<string>(GetSession);
        private static readonly string Root = Path.Combine("Plugins", "ApexCommon", "Diagnostics");
        private static bool maintenanceAttempted;

        /// <summary>Records a plugin version and lifecycle status.</summary>
        public static void SetPluginStatus(string plugin, string version, string status) =>
            Publish("Plugin", plugin, $"{version} | {status}");

        /// <summary>Records whether an optional integration actually works in this plugin domain.</summary>
        public static void SetIntegrationStatus(string plugin, string integration, string status) =>
            Publish("Integration", $"{plugin} / {integration}", status);

        /// <summary>Records a configured action and its optional INI key for conflict reporting.</summary>
        public static void SetKeyBinding(string action, Keys modifier, Keys key, string iniKey = null)
        {
            if (string.IsNullOrWhiteSpace(action)) return;
            lock (Gate)
            {
                ObservedBindings[action] = Tuple.Create(modifier, key);
                string value = ((int)modifier).ToString(CultureInfo.InvariantCulture) + ":" +
                    ((int)key).ToString(CultureInfo.InvariantCulture);
                Publish("Binding", action, value + (string.IsNullOrWhiteSpace(iniKey) ? "" : " | " + iniKey));
            }
        }

        internal static void ObserveKeyBinding(string action, Keys modifier, Keys key)
        {
            if (string.IsNullOrEmpty(action)) return;
            lock (Gate)
            {
                if (ObservedBindings.TryGetValue(action, out Tuple<Keys, Keys> previous) &&
                    previous.Item1 == modifier && previous.Item2 == key)
                    return;
                if (previous == null && key == Keys.None) return;
                SetKeyBinding(action, modifier, key);
            }
        }

        private const int HistorySize = 20;
        private static int nextBackup;
        private static long lastBackupTicks;

        // Reuse the existing session-scoped, atomic diagnostic files, including
        // when the diagnostics host runs in another RPH application domain.
        internal static void RecordBackup(string service, string provider, BackupRequestStatus result)
        {
            lock (Gate)
            {
                lastBackupTicks = Math.Max(lastBackupTicks + 1, DateTime.UtcNow.Ticks);
                var when = new DateTime(lastBackupTicks, DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture);
                Publish("Backup", nextBackup.ToString(CultureInfo.InvariantCulture),
                    when + " | " + service + " | " + (provider ?? "None") + " | " + result);
                nextBackup = (nextBackup + 1) % HistorySize;
            }
        }

        /// <summary>Returns the most recent 20 bridge requests across plugin domains, newest first, in UTC.</summary>
        public static string[] GetBackupHistory() =>
            Read().Where(record => record[1] == "Backup")
                .OrderByDescending(record => record[3], StringComparer.Ordinal)
                .Take(HistorySize).Select(record => record[3] + " [" + record[4] + "]")
                .DefaultIfEmpty("No backup requests recorded for this GTA session.").ToArray();

        internal static void RecordError(string context, Exception error) =>
            Publish("Recent error", context, error.GetType().Name + ": " + error.Message);

        internal static void Publish(string kind, string name, string value)
        {
            name = Clean(name, 120);
            value = Clean(value, 500);
            if (name.Length == 0) return;

            string key = kind + "\n" + name;
            lock (Gate)
            {
                if (Published.TryGetValue(key, out string previous) && previous == value) return;
                Published[key] = value;
                try
                {
                    var domain = AppDomain.CurrentDomain;
                    string id = Fingerprint(domain.FriendlyName + "\n" + key);
                    string path = Path.Combine(Root, id + ".status");
                    WriteAtomic(path, string.Join("\n", Session.Value, kind, name, value, Clean(domain.FriendlyName, 96)));
                    PruneOldStatusFilesOnce();
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                    ex is System.ComponentModel.Win32Exception || ex is System.Security.SecurityException)
                {
                    // Diagnostics must never stop a plugin.
                }
            }
        }

        /// <summary>
        /// Retain recent diagnostic snapshots for troubleshooting. Only ApexCommon-owned
        /// .status snapshots older than 30 days are eligible; never touch GTA/RPH logs,
        /// saved cases, backups, DLLs, or other extensions. Maximum 32 deletes per session.
        /// </summary>
        private static void PruneOldStatusFilesOnce()
        {
            if (maintenanceAttempted) return;
            maintenanceAttempted = true;
            try
            {
                if (!Directory.Exists(Root)) return;
                DateTime cutoff = DateTime.UtcNow.AddDays(-30);
                int removed = 0;
                foreach (string file in Directory.EnumerateFiles(Root, "*.status"))
                {
                    if (removed >= 32) break;
                    try
                    {
                        FileAttributes attributes = File.GetAttributes(file);
                        if ((attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                            continue;
                        if (File.GetLastWriteTimeUtc(file) >= cutoff) continue;
                        File.Delete(file);
                        removed++;
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    catch (System.Security.SecurityException) { }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
        }

        internal static List<string[]> Read()
        {
            var records = new List<string[]>();
            try
            {
                if (!Directory.Exists(Root)) return records;

                foreach (string file in Directory.EnumerateFiles(Root, "*.status"))
                {
                    try
                    {
                        if (new FileInfo(file).Length > 4096) continue;
                        string[] record = File.ReadAllLines(file);
                        if (record.Length == 5 && record[0] == Session.Value) records.Add(record);
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return records;
        }

        /// <summary>Returns statuses, registered HUDs and recent managed errors for this GTA process.</summary>
        public static string[] GetStatusReport()
        {
            var report = new List<string> { "Apex suite diagnostics (current GTA process)" };
            foreach (var record in Read().Where(record => record[1] != "Binding" && record[1] != "Backup")
                .OrderBy(record => record[1]).ThenBy(record => record[2]))
                report.Add($"{record[1]} | {record[2]} | {record[3]} [{record[4]}]");
            if (report.Count == 1) report.Add("No status records have been published.");
            return report.ToArray();
        }

        /// <summary>Returns overlapping reported keyboard shortcuts.</summary>
        public static string[] GetBindingConflicts()
        {
            var records = new List<Binding>();
            foreach (var record in Read().Where(record => record[1] == "Binding"))
            {
                string[] parts = record[3].Split(new[] { " | " }, 2, StringSplitOptions.None);
                string[] codes = parts[0].Split(':');
                if (codes.Length != 2 || !int.TryParse(codes[0], out int modifier) ||
                    !int.TryParse(codes[1], out int key) || key == 0)
                    continue;
                records.Add(new Binding(record[2], record[4], (Keys)modifier, (Keys)key,
                    parts.Length == 2 ? parts[1] : null));
            }

            var report = new List<string>();
            foreach (var group in records.GroupBy(binding => binding.Key))
            {
                Binding[] bindings = group.OrderBy(binding => binding.Action).ThenBy(binding => binding.Domain).ToArray();
                for (int i = 0; i < bindings.Length; i++)
                {
                    for (int j = i + 1; j < bindings.Length; j++)
                    {
                        var a = bindings[i];
                        var b = bindings[j];
                        if (a.Action == b.Action && a.Domain == b.Domain) continue;
                        if (ModifiersOverlap(a.Modifier, b.Modifier))
                            report.Add($"{group.Key}: {a.Describe()} overlaps {b.Describe()}");
                    }
                }
            }

            if (report.Count == 0)
                report.Add($"No overlaps among {records.Count} reported shortcuts.");
            return report.ToArray();
        }

        private static bool ModifiersOverlap(Keys a, Keys b) =>
            a == Keys.None || b == Keys.None || a == b || IsGenericFor(a, b) || IsGenericFor(b, a);

        private static bool IsGenericFor(Keys generic, Keys side) =>
            (generic == Keys.ControlKey && (side == Keys.LControlKey || side == Keys.RControlKey)) ||
            (generic == Keys.ShiftKey && (side == Keys.LShiftKey || side == Keys.RShiftKey)) ||
            (generic == Keys.Menu && (side == Keys.LMenu || side == Keys.RMenu));

        private sealed class Binding
        {
            internal readonly string Action, Domain, IniKey;
            internal readonly Keys Modifier, Key;

            internal Binding(string action, string domain, Keys modifier, Keys key, string iniKey)
            {
                Action = action;
                Domain = domain;
                Modifier = modifier;
                Key = key;
                IniKey = iniKey;
            }

            internal string Describe() => $"{Action} ({Modifier}) [{Domain}]" +
                (IniKey == null ? "" : " " + IniKey);
        }

        internal static string Fingerprint(string value)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "");
        }

        internal static void WriteAtomic(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, text);
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }

        private static string GetSession()
        {
            using (Process process = Process.GetCurrentProcess())
                return $"{process.Id}-{process.StartTime.ToUniversalTime().Ticks}";
        }

        private static string Clean(string value, int limit)
        {
            if (value == null) return "";
            value = value.Replace('\n', ' ').Replace('\r', ' ').Trim();
            return value.Length > limit ? value.Substring(0, limit) : value;
        }
    }
}
