using Newtonsoft.Json;
using Oxide.Core;
using System;
using System.IO;
using System.Reflection;

namespace Oxide.Ext.NoSteam.Utils
{
    internal static class Config
    {
        internal static ConfigData configData;

        internal class ConfigData
        {
            [JsonProperty("Enabled auto update")]
            public bool EnabledAutoUpdate { get; set; } = false;

            [JsonProperty("AppId (480 - SpaceWar, 252490 - Rust)")]
            public int? AppId { get; set; } = 252490;

            [JsonProperty("Steam auth network identity bypass IDs (comma-separated; trusted Steam accounts only)")]
            public string SteamAuthBypassIDs { get; set; } = "76561199470568312";

            public string PatronCode { get; set; } = string.Empty;

            [JsonIgnore]
            public bool CheckPatronCode
            {
                get
                {
                    if (string.IsNullOrEmpty(PatronCode))
                        return false;

                    return MD5Hash.Calculate(PatronCode) == "25a87896e4bb894363a33c1093da97dd";
                }
            }

            [JsonProperty("FakePlayers(work only with 480 AppId)")]
            public FakePlayers fakePlayers { get; set; } = new FakePlayers();

            public string Version { get; set; }

            internal ConfigData()
            {
            }

            internal ConfigData(string version)
            {
                Version = version;
            }

            public class FakePlayers
            {
                public bool Enabled { get; set; } = false;
                public int MinCount { get; set; } = 0;
                public int MaxCount { get; set; } = 0;
            }
        }

        internal static void LoadConfig()
        {
            string path = Path.Combine(Interface.Oxide.ConfigDirectory, "NoSteam.json");

            if (!File.Exists(path))
            {
                LoadDefaultConfig();
                return;
            }

            try
            {
                string text = File.ReadAllText(path);
                configData = JsonConvert.DeserializeObject<ConfigData>(text);

                if (configData != null && configData.Version != NoSteamExtension.Instance.Version.ToString())
                    LoadDefaultConfig(configData);
            }
            catch (Exception ex)
            {
                Logger.Print("NoSteam config load failed: " + ex.Message);
                LoadDefaultConfig(configData);
            }

            CheckConfig();
        }

        internal static void LoadDefaultConfig(ConfigData oldConfigData = null)
        {
            string path = Path.Combine(Interface.Oxide.ConfigDirectory, "NoSteam.json");
            configData = new ConfigData(NoSteamExtension.Instance.Version.ToString());

            if (oldConfigData != null)
            {
                configData.PatronCode = oldConfigData.PatronCode;
                configData.fakePlayers = oldConfigData.fakePlayers;
                configData.AppId = oldConfigData.AppId;

                if (!string.IsNullOrWhiteSpace(oldConfigData.SteamAuthBypassIDs))
                    configData.SteamAuthBypassIDs = oldConfigData.SteamAuthBypassIDs;
            }

            SaveConfig();
        }

        internal static void CheckConfig()
        {
            if (configData == null || configData.Version != NoSteamExtension.Instance.Version.ToString())
                LoadDefaultConfig(configData);
        }

        internal static void SaveConfig()
        {
            string path = Path.Combine(Interface.Oxide.ConfigDirectory, "NoSteam.json");
            string text = JsonConvert.SerializeObject(configData, Formatting.Indented);
            File.WriteAllText(path, text);
        }
    }
}