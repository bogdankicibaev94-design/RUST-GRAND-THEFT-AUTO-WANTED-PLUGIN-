using Oxide.Core;
using Oxide.Core.Extensions;
using Oxide.Ext.NoSteam.Utils;
using Oxide.Plugins;
using System;

namespace Oxide.Ext.NoSteam
{
    public class NoSteamExtension : Extension
    {
        private bool _loaded;
        public static bool DEBUG = false;

        public NoSteamExtension(ExtensionManager manager) : base(manager)
        {
            Instance = this;
        }

        public override string Name => "NoSteam";
        public override VersionNumber Version => new VersionNumber(2, 5, 3);
        public override string Author => "Kaidoz / local compatibility adaptation";

        public static NoSteamExtension Instance { get; private set; }

        public override void Load()
        {
            if (_loaded)
                return;

            LoadConfig();
            _loaded = true;

            // Do not run the upstream updater: it would replace this adapted extension.
            Loader.NoSteam.InitPlugin();
        }

        public static void LoadConfig()
        {
            Utils.Config.LoadConfig();
            Rust.Defines.appID = Utils.Config.configData.AppId != null
                ? (uint)Utils.Config.configData.AppId
                : 252490;
        }

        public override void OnModLoad()
        {
            Load();
        }
    }
}