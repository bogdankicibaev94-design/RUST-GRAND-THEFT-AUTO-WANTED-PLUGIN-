using HarmonyLib;
using Oxide.Core;
using Oxide.Ext.NoSteam.Utils;
using System.Linq;

namespace Oxide.Ext.NoSteam.Patches
{
    internal static class SteamPatch
    {
        [HarmonyPatch(typeof(Auth_Steam), nameof(Auth_Steam.ValidateConnecting))]
        internal static class Auth_SteamPatch
        {
            // The unused third Rust parameter is intentionally omitted from the Harmony signature.
            [HarmonyPrefix]
            public static bool Prefix(ulong steamid, ref bool __result)
            {
                if (!Core.IsSteamAuthBypassAllowed(steamid))
                    return true;

                __result = true;
                Logger.Print("SteamIdentityBridge: skipped Steam ticket network-identity rejection for allowlisted SteamID " + steamid + ".");
                return false;
            }
        }

        [HarmonyPatch(typeof(Rust.Platform.Steam.SteamPlatform), nameof(Rust.Platform.Steam.SteamPlatform.BeginPlayerSession))]
        internal static class SteamPlatformBeginPlayer
        {
            // Only the allowlisted account is changed. All other accounts keep Rust's original result.
            [HarmonyPostfix]
            public static void HarmonyPostfix(ulong userId, ref bool __result)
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
                // EAC status is deliberately not changed; Rust performs its native EAC flow.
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
    }
}