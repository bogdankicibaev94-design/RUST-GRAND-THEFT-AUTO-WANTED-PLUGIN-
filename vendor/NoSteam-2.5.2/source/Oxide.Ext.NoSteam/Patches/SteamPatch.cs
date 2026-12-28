using HarmonyLib;
using Oxide.Core;
using Oxide.Ext.NoSteam.Utils;
using Oxide.Ext.NoSteam.Utils.Steam.Steamworks;
using Rust.Platform.Steam;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Oxide.Ext.NoSteam.Patches
{
    internal static class SteamPatch
    {
        private static Dictionary<ulong, BeginAuthResult> StatusPlayers => Core.StatusPlayers;

        internal static void PatchSteamBeginPlayer()
        {
            if (SteamworksLoader.Assembly == null)
                throw new InvalidOperationException("Facepunch Steamworks assembly was not found in the Oxide extension directory.");

            var type = SteamworksLoader.Assembly.DefinedTypes.FirstOrDefault(x => x.Name == "ISteamGameServer");
            MethodBase beginAuthSession = type == null ? null : type.GetDeclaredMethod("BeginAuthSession");

            if (beginAuthSession == null)
                throw new MissingMethodException("ISteamGameServer.BeginAuthSession was not found.");

            var harmonyMethod = new HarmonyMethod(typeof(SteamPlatformBeginPlayer2).GetMethod("HarmonyPostfix", BindingFlags.Public | BindingFlags.Static));
            Core.HarmonyInstance.Patch(beginAuthSession, null, harmonyMethod);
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
                Logger.Print("SteamIdentityBridge: skipped Steam ticket network-identity rejection for allowlisted SteamID " + steamid + ".");
                return false;
            }
        }

        [HarmonyPatch(typeof(SteamPlatform), nameof(SteamPlatform.BeginPlayerSession))]
        internal static class SteamPlatformBeginPlayer
        {
            [HarmonyPostfix]
            public static void HarmonyPostfix(ulong userId, byte[] authToken, ref bool __result)
            {
                if (!Core.IsSteamAuthBypassAllowed(userId))
                    return;

                var connection = ConnectionAuth.m_AuthConnection.FirstOrDefault(x => x.userid == userId);
                if (connection == null)
                {
                    __result = false;
                    Logger.Print("SteamIdentityBridge: allowlisted connection was not found for " + userId + ".");
                    return;
                }

                // Bypass only Steam ticket network-identity validation for this exact SteamID.
                // EAC status is not changed; Rust performs its normal EAC flow.
                connection.authStatusSteam = "ok";
                connection.authStatusNexus = "ok";
                connection.authStatusCentralizedBans = "ok";
                __result = true;

                object reason = Interface.CallHook("OnBeginPlayerSession", connection, true);
                if (reason != null)
                {
                    ConnectionAuth.Reject(connection, reason.ToString(), null);
                    return;
                }

                Logger.Print("SteamIdentityBridge: Steam auth bypass applied to " + userId + "; native EAC remains enabled.");
            }
        }

        internal static class SteamPlatformBeginPlayer2
        {
            public static void HarmonyPostfix(IntPtr pAuthTicket, int cbAuthTicket, SteamId steamID, ref BeginAuthResult __result)
            {
                ulong userId = (ulong)steamID;
                if (!Core.IsSteamAuthBypassAllowed(userId))
                    return;

                __result = BeginAuthResult.OK;
                StatusPlayers[userId] = BeginAuthResult.OK;
                Logger.Print("SteamIdentityBridge: Steam ticket result overridden for allowlisted SteamID " + userId + ".");
            }
        }
    }
}