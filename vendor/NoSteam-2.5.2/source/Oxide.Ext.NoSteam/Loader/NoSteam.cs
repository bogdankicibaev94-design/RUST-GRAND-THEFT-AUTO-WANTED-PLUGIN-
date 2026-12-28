using Oxide.Core;
using Oxide.Core.Logging;
using Oxide.Core.Plugins;
using Oxide.Ext.NoSteam.Utils;
using System;

namespace Oxide.Ext.NoSteam.Loader
{
    internal class NoSteam : CSPlugin
    {
        internal NoSteam(NoSteamExtension extension)
        {
            Name = extension.Name;
            Title = extension.Name;
            Author = extension.Author;
            Version = extension.Version;
            HasConfig = true;
        }

        internal static void InitPlugin()
        {
            Output("[SteamIdentityBridge] Targeted Steam network-identity workaround" +
                "\n Harmony: 2.3.1.1" +
                "\n Allowlisted Steam IDs: " + (Oxide.Ext.NoSteam.Utils.Config.configData == null ? "(config unavailable)" : Oxide.Ext.NoSteam.Utils.Config.configData.SteamAuthBypassIDs) +
                "\n Native EAC remains enabled; server encryption and other Rust patches are unchanged.");

            try
            {
                Core.Start();
                Output("[SteamIdentityBridge] Harmony hooks installed.");
            }
            catch (Exception ex)
            {
                Output("SteamIdentityBridge initialization failed: " + ex);
                throw;
            }
        }

        internal static void Output(string text)
        {
            Interface.Oxide.RootLogger.Write(LogType.Info, text);
        }
    }
}