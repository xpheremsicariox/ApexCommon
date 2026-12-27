using Rage;

namespace ApexCommon
{
    public static class NotificationHelper
    {
        public static void DisplayPluginLoaded(string pluginName, string version, string subtitle = "Loaded successfully.")
        {
            Game.DisplayNotification(
                "commonmenu",
                "shop_franklin_icon_a",
                $"{pluginName} v{version}",
                "~b~By Pherem Sicario",
                $"~g~{subtitle}"
            );
        }

        public static void DisplayStatus(string prefix, string message, int durationMs = 2200)
        {
            Game.DisplaySubtitle($"~b~{prefix}:~w~ {message}", durationMs);
        }

        public static void DisplayWarning(string prefix, string message)
        {
            Game.DisplayNotification(
                "commonmenu",
                "mp_alerttriangle",
                prefix,
                "~o~Attention",
                message
            );
        }
    }
}
