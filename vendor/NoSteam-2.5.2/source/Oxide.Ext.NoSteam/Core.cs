using HarmonyLib;
using Network;
using Oxide.Ext.NoSteam.Patches;
using Oxide.Ext.NoSteam.Utils;
using Oxide.Ext.NoSteam.Utils.Steam;
using Oxide.Ext.NoSteam.Utils.Steam.Steamworks;
using System;
using System.Collections.Generic;
using System.Reflection;

namespace Oxide.Ext.NoSteam
{
    public static class Core
    {
        static Core()
        {
            StatusPlayers = new Dictionary<ulong, BeginAuthResult>();
        }

        internal static Harmony HarmonyInstance;
        internal static readonly Dictionary<ulong, BeginAuthResult> StatusPlayers;

        internal static void Start()
        {
            DoPatch();
            SteamPatch.PatchSteamBeginPlayer();
        }

        private static void DoPatch()
        {
            Harmony.DEBUG = false;
            HarmonyInstance = new Harmony("com.berries.steamidentitybridge");

            MethodInfo authMethod = typeof(Auth_Steam).GetMethod(nameof(Auth_Steam.ValidateConnecting));
            MethodInfo authPrefix = typeof(SteamPatch.Auth_SteamPatch).GetMethod("Prefix", BindingFlags.Public | BindingFlags.Static);
            MethodInfo beginMethod = typeof(Rust.Platform.Steam.SteamPlatform).GetMethod(nameof(Rust.Platform.Steam.SteamPlatform.BeginPlayerSession));
            MethodInfo beginPostfix = typeof(SteamPatch.SteamPlatformBeginPlayer).GetMethod("HarmonyPostfix", BindingFlags.Public | BindingFlags.Static);

            if (authMethod == null || authPrefix == null || beginMethod == null || beginPostfix == null)
                throw new MissingMethodException("Required Rust Steam authentication methods were not found.");

            HarmonyInstance.Patch(authMethod, new HarmonyMethod(authPrefix));
            HarmonyInstance.Patch(beginMethod, null, new HarmonyMethod(beginPostfix));
        }

        internal static bool IsSteamAuthBypassAllowed(ulong steamId)
        {
            if (Config.configData == null || string.IsNullOrWhiteSpace(Config.configData.SteamAuthBypassIDs))
                return false;

            string[] entries = Config.configData.SteamAuthBypassIDs.Split(
                new char[] { ',', ';', ' ', '\r', '\n', '\t' },
                StringSplitOptions.RemoveEmptyEntries);

            foreach (string entry in entries)
            {
                ulong allowedId;
                if (ulong.TryParse(entry, out allowedId) && allowedId == steamId)
                    return true;
            }

            return false;
        }
    }
}