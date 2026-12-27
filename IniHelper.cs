using System;
using System.Windows.Forms;
using Rage;

namespace ApexCommon
{
    public static class IniHelper
    {
        public static InitializationFile OpenOrCreate(string relativePath)
        {
            InitializationFile ini = new InitializationFile(relativePath);
            ini.Create();
            return ini;
        }

        public static Keys ReadKey(InitializationFile ini, string section, string keyName, Keys defaultValue)
        {
            try
            {
                return ini.ReadEnum(section, keyName, defaultValue);
            }
            catch (Exception ex)
            {
                Game.LogTrivial($"[ApexCommon] Invalid key in [{section}] {keyName}, using {defaultValue}: {ex.Message}");
                return defaultValue;
            }
        }
    }
}
