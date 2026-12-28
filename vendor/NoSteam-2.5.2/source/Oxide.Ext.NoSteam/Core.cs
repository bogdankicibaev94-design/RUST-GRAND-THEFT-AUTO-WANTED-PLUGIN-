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
        }

        private static void DoPatch()
        {
            Harmony.DEBUG = false;
            HarmonyInstance = new Harmony("com.berries.steamidentitybridge");

            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            MethodInfo authMethod = typeof(Auth_Steam).GetMethod(nameof(Auth_Steam.ValidateConnecting), flags);
            MethodInfo authPrefix = typeof(SteamPatch.Auth_SteamPatch).GetMethod("Prefix", flags);
            MethodInfo beginMethod = typeof(Rust.Platform.Steam.SteamPlatform).GetMethod(nameof(Rust.Platform.Steam.SteamPlatform.BeginPlayerSession), flags);
            MethodInfo beginPostfix = typeof(SteamPatch.SteamPlatformBeginPlayer).GetMethod("HarmonyPostfix", flags);

            if (authMethod == null || authPrefix == null || beginMethod == null || beginPostfix == null)
                throw new MissingMethodException("Required Rust Steam authentication methods were not found.");

            if (authMethod.GetParameters().Length != 3 || beginMethod.GetParameters().Length != 2)
                throw new MissingMethodException("Rust Steam authentication method signatures differ from the inspected server API.");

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

        internal static int CountSteamPlayer()
        {
            int count = 0;
            foreach (var player in BasePlayer.activePlayerList)
            {
                if (CheckIsSteamConnection(player.userID))
                    count++;
            }
            return count;
        }

        internal static bool CheckIsSteamConnection(Connection connection)
        {
            if (connection == null)
                return false;

            var steamTicket = new SteamTicket(connection);
            return steamTicket.clientVersion == SteamTicket.ClientVersion.Steam ||
                   Rust.Defines.appID == 480;
        }

        internal static bool CheckIsSteamConnection(ulong userid)
        {
            if (Rust.Defines.appID == 480)
                return true;

            if (!StatusPlayers.ContainsKey(userid))
                return false;

            return StatusPlayers[userid] == BeginAuthResult.OK;
        }

        internal static bool CheckIsValidConnection(ulong userid, SteamTicket steamTicket)
        {
            if (!StatusPlayers.ContainsKey(userid))
                return false;

            bool authResult = false;
            switch (StatusPlayers[userid])
            {
                case BeginAuthResult.OK:
                case BeginAuthResult.GameMismatch:
                    authResult = true;
                    break;
            }

            if (!authResult || steamTicket == null || steamTicket.Token == null || steamTicket.Token.Length == 0)
                return false;

            return steamTicket.Ticket.SteamID == userid;
        }
    }
}