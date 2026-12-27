using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using Rage;

namespace ApexCommon
{
    public static class DependencyChecker
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool VerifyMinimumApexCommonVersion(string callingPluginName, Version minimumVersion)
        {
            Assembly caller = Assembly.GetCallingAssembly();
            string version = caller.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version ??
                caller.GetName().Version.ToString();
            Version current = Assembly.GetExecutingAssembly().GetName().Version;
            if (current < minimumVersion)
            {
                SuiteDiagnostics.SetPluginStatus(callingPluginName, version, "ApexCommon version check failed");
                NotificationHelper.DisplayWarning(
                    callingPluginName,
                    $"Requires ~y~ApexCommon v{minimumVersion}~w~ or newer (found v{current})."
                );
                Game.LogTrivial($"[{callingPluginName}] ApexCommon version mismatch: required {minimumVersion}, found {current}.");
                return false;
            }
            SuiteDiagnostics.SetPluginStatus(callingPluginName, version, "ApexCommon version check passed");
            return true;
        }

        public static bool IsPluginInstalled(string pluginFileName)
        {
            string fullPath = Path.Combine("Plugins", "LSPDFR", pluginFileName);
            return File.Exists(fullPath);
        }
    }
}
