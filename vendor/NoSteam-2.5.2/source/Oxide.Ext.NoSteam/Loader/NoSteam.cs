using ConVar;
using Oxide.Core;
using Oxide.Core.Logging;
using Oxide.Core.Plugins;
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
            Output("[NoSteam] Adapted source build 2.5.3" +
                "\n Harmony: 2.3.1.1" +
                "\n Steam/EAC hooks are initialized from the local server assemblies.");

            Init();

            try
            {
                Core.Start();
            }
            catch (Exception ex)
            {
                Output("Error patching: " + ex);
                throw;
            }
        }

        private static void Init()
        {
            // The current Rust build exposes server.encryption, but no server.secure field.
            Server.encryption = 0;
        }

        internal static void Output(string text)
        {
            Interface.Oxide.RootLogger.Write(LogType.Info, text);
        }
    }
}