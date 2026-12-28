using HarmonyLib;
using Network;
using Oxide.Ext.NoSteam.Patches;
using Oxide.Ext.NoSteam.Utils;
using Oxide.Ext.NoSteam.Utils.Steam;
using Oxide.Ext.NoSteam.Utils.Steam.Steamworks;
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
            SteamPatch.PatchSteamServerTags();
        }

        private static void DoPatch()
        {
            Harmony.DEBUG = false;
            HarmonyInstance = new Harmony("com.github.rust.nosteam");
            HarmonyInstance.PatchAll(Assembly.GetExecutingAssembly());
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

        internal static void CheckServerParameters()
        {
            if (ConVar.Server.encryption > 0)
                Logger.Print("'server.encryption' should be '0' for NoSteam compatibility.");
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

            // Ticket is a struct in this source; validate its byte payload instead of null-checking it.
            if (!authResult || steamTicket == null || steamTicket.Token == null || steamTicket.Token.Length == 0)
                return false;

            return steamTicket.Ticket.SteamID == userid;
        }
    }
}