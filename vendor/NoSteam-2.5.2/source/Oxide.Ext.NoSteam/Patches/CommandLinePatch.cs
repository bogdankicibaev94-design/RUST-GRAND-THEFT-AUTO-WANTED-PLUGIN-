using ConVar;
using HarmonyLib;

namespace Oxide.Ext.NoSteam.Patches
{
    // Current Rust does not expose ConVar.Server.secure.
    internal static class CommandLinePatch
    {
        [HarmonyPatch(typeof(Facepunch.CommandLine), "Initalize")]
        private static class EncryptionPatch
        {
            [HarmonyPrefix]
            public static void Prefix()
            {
                Server.encryption = 0;
            }
        }
    }
}