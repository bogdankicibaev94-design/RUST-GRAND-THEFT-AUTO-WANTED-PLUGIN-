using ConVar;
using HarmonyLib;
using Oxide.Core;
using Oxide.Ext.NoSteam.Utils;
using Oxide.Ext.NoSteam.Utils.Steam;
using Oxide.Ext.NoSteam.Utils.Steam.Steamworks;
using Rust.Platform.Steam;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Oxide.Ext.NoSteam.Patches
{
    internal static class SteamPatch
    {
        private static Dictionary<ulong, BeginAuthResult> StatusPlayers => Core.StatusPlayers;

        internal static void PatchSteamBeginPlayer()
        {
            var type = SteamworksLoader.Assembly.DefinedTypes.First(x => x.Name == "ISteamGameServer");
            MethodBase onBeginPlayerSession = type.GetDeclaredMethod("BeginAuthSession");
            var harmonyMethod = new HarmonyMethod(typeof(SteamPlatformBeginPlayer2), "HarmonyPostfix");
            Core.HarmonyInstance.Patch(onBeginPlayerSession, null, harmonyMethod);
        }

        internal static void PatchSteamServerTags()
        {
            var type = SteamworksLoader.Assembly.DefinedTypes.First(x => x.Name == "SteamServer");
            MethodBase setGameTags = type.GetDeclaredMethod("set_GameTags");
            var harmonyMethod = new HarmonyMethod(typeof(SteamServerPatch3), "Prefix");
            Core.HarmonyInstance.Patch(setGameTags, harmonyMethod);
        }

        private static readonly System.Random rnd = new System.Random();
        private static readonly Regex steamCountRegex = new Regex(@"cp*[0-9]+", RegexOptions.Compiled);

        internal static class SteamServerPatch3
        {
            [HarmonyPrefix]
            public static void Prefix(ref string value)
            {
                int count = Core.CountSteamPlayer();
                object intValue = Interface.CallHook("OnSetTagsCountPlayers", count);

                if (intValue is int)
                    count = (int)intValue;

                if (Config.configData.fakePlayers.Enabled)
                {
                    int rndCount = rnd.Next(Config.configData.fakePlayers.MinCount, Config.configData.fakePlayers.MaxCount);
                    count += rndCount;
                }

                if (count >= Server.maxplayers)
                    count = Server.maxplayers - 1;

                value = steamCountRegex.Replace(value, "cp" + count);
            }
        }

        [HarmonyPatch(typeof(SteamInventory), "UpdateSteamInventory")]
        internal static class SteamInventoryPatch
        {
            [HarmonyPrefix]
            public static bool Prefix(BaseEntity.RPCMessage msg)
            {
                if (Rust.Defines.appID == 480)
                    return false;

                return Core.CheckIsSteamConnection(msg.connection);
            }
        }

        [HarmonyPatch(typeof(SteamPlatform), nameof(SteamPlatform.UpdatePlayerSession))]
        internal static class SteamPlatformUpdatePlayer
        {
            [HarmonyPrefix]
            public static bool Prefix(ulong userId, string userName)
            {
                return Core.CheckIsSteamConnection(userId);
            }
        }

        [HarmonyPatch(typeof(Auth_Steam), nameof(Auth_Steam.ValidateConnecting))]
        internal static class Auth_SteamPatch
        {
            [HarmonyPrefix]
            public static bool Prefix(ulong steamid, ulong ownerSteamID, AuthResponse response, ref bool __result)
            {
                if (!Core.IsSteamAuthBypassAllowed(steamid))
                    return true;

                __result = true;
                Logger.Print("NoSteam: bypassed Steam ValidateConnecting for allowlisted SteamID " + steamid + ".");
                return false;
            }
        }

        [HarmonyPatch(typeof(SteamPlatform), nameof(SteamPlatform.EndPlayerSession))]
        internal static class SteamPlatformEndPlayer
        {
            [HarmonyPrefix]
            public static bool Prefix(ulong userId)
            {
                bool result = Core.CheckIsSteamConnection(userId);

                if (StatusPlayers.ContainsKey(userId))
                    StatusPlayers.Remove(userId);

                return result;
            }
        }

        [HarmonyPatch(typeof(SteamPlatform), nameof(SteamPlatform.BeginPlayerSession))]
        internal static class SteamPlatformBeginPlayer
        {
            [HarmonyPostfix]
            public static void HarmonyPostfix(ulong userId, byte[] authToken, ref bool __result)
            {
                Core.CheckServerParameters();

                if (Core.IsSteamAuthBypassAllowed(userId))
                {
                    var allowedConnection = ConnectionAuth.m_AuthConnection.FirstOrDefault(x => x.userid == userId);
                    if (allowedConnection == null)
                    {
                        __result = false;
                        Logger.Print("NoSteam: allowlisted connection was not found for " + userId + ".");
                        return;
                    }

                    // Only this configured SteamID bypasses the Steam ticket network-identity check.
                    // EAC is deliberately left to Rust's original EACServer flow.
                    allowedConnection.authStatusSteam = "ok";
                    allowedConnection.authStatusNexus = "ok";
                    allowedConnection.authStatusCentralizedBans = "ok";
                    __result = true;

                    object allowedReason = Interface.CallHook("OnBeginPlayerSession", allowedConnection, true);
                    if (allowedReason != null)
                        ConnectionAuth.Reject(allowedConnection, allowedReason.ToString(), null);

                    Logger.Print("NoSteam: allowlisted SteamID " + userId + " passed the Steam network-identity bypass; EAC remains enabled.");
                    return;
                }

                SteamTicket ticket;

                try
                {
                    if (authToken == null || authToken.Length == 0)
                    {
                        __result = false;
                        Logger.Print("NoSteam: empty authentication ticket for " + userId);
                        return;
                    }

                    ticket = new SteamTicket(authToken);
                }
                catch (Exception ex)
                {
                    __result = false;
                    Logger.Print("NoSteam: ticket parsing failed for " + userId + ": " + ex.Message);
                    return;
                }

                if (Core.CheckIsValidConnection(userId, ticket) == false)
                {
                    __result = false;
                    if (NoSteamExtension.DEBUG)
                        Logger.Print("CheckIsValidConnection: " + userId);
                    return;
                }

                bool isLicense = ticket.clientVersion == SteamTicket.ClientVersion.Steam;
                var connections = ConnectionAuth.m_AuthConnection;
                var connection = connections.FirstOrDefault(x => x.userid == userId);

                if (connection == null)
                {
                    __result = false;
                    Logger.Print("NoSteam: authenticated connection was not found for " + userId);
                    return;
                }

                connection.authStatusSteam = "ok";
                connection.authStatusEAC = "ok";
                connection.authStatusNexus = "ok";
                connection.authStatusCentralizedBans = "ok";
                __result = true;

                object reason = Interface.CallHook("OnBeginPlayerSession", connection, isLicense);
                if (reason != null)
                    ConnectionAuth.Reject(connection, reason.ToString(), null);
            }
        }

        internal static class SteamPlatformBeginPlayer2
        {
            [HarmonyPostfix]
            public static void HarmonyPostfix(IntPtr pAuthTicket, int cbAuthTicket, SteamId steamID, ref BeginAuthResult __result)
            {
                if (Core.IsSteamAuthBypassAllowed((ulong)steamID))
                {
                    __result = BeginAuthResult.OK;
                    Logger.Print("NoSteam: ignored Steam network-identity result for allowlisted SteamID " + steamID + ".");
                }

                if (NoSteamExtension.DEBUG)
                    Logger.Print("SteamPlatformBeginPlayer2: " + steamID + " " + __result);

                if (StatusPlayers.ContainsKey(steamID))
                    StatusPlayers[steamID] = __result;
                else
                    StatusPlayers.Add(steamID, __result);
            }
        }

        [HarmonyPatch(typeof(SteamPlatform), nameof(SteamPlatform.LoadPlayerStats))]
        private static class SteamPlatformLoadPlayerStats
        {
            [HarmonyPrefix]
            private static bool Prefix(ulong userId, ref Task<bool> __result)
            {
                if (Core.CheckIsSteamConnection(userId) == false || Rust.Defines.appID == 480)
                {
                    __result = Task.FromResult(true);
                    return false;
                }

                return true;
            }
        }
    }
}