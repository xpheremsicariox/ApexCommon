using System;
using System.Globalization;
using System.IO;

namespace ApexCommon
{
    /// <summary>Stores optional HUD position overrides shared across plugin domains.</summary>
    public static class SharedHudLayout
    {
        private static readonly string DirectoryPath = Path.Combine("Plugins", "ApexCommon", "HudLayout");

        /// <summary>Saves normalized screen coordinates for a named HUD.</summary>
        public static void Set(string hud, float x, float y)
        {
            if (!IsCoordinate(x) || !IsCoordinate(y))
                throw new ArgumentOutOfRangeException(nameof(x), "HUD coordinates must be between 0 and 1.");

            SuiteDiagnostics.WriteAtomic(GetPath(hud), string.Format(CultureInfo.InvariantCulture, "{0:R}|{1:R}", x, y));
        }

        /// <summary>Removes the shared override for a HUD.</summary>
        public static void Reset(string hud) => File.Delete(GetPath(hud));

        /// <summary>Reads a shared override, if configured.</summary>
        public static bool TryGet(string hud, out float x, out float y)
        {
            x = y = 0f;
            try
            {
                string path = GetPath(hud);
                var info = new FileInfo(path);
                if (!info.Exists || info.Length > 128) return false;
                string[] parts = File.ReadAllText(path).Split('|');
                return parts.Length == 2 &&
                    float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) &&
                    float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y) &&
                    IsCoordinate(x) && IsCoordinate(y);
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private static bool IsCoordinate(float value) => value >= 0f && value <= 1f;

        private static string GetPath(string hud)
        {
            if (string.IsNullOrWhiteSpace(hud)) throw new ArgumentException("A HUD name is required.", nameof(hud));
            return Path.Combine(DirectoryPath, SuiteDiagnostics.Fingerprint(hud.Trim().ToUpperInvariant()) + ".position");
        }
    }
}
