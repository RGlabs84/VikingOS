using HarmonyLib;

namespace BarrkUI.ChatOverhaul
{
    // A persistent mode toggle: while active, every message sent through Chat.SendText goes out as Shout
    // range regardless of what channel the player actually typed (no /w or /s prefix overrides it). Chat.
    // SendText's `type` parameter is the single choke point both the vanilla "/w"/"/s" command parser and
    // any other mod's own chat-sending code funnel through, so patching it here - rather than the input
    // parser - means the override is honoured no matter who or what constructed the outgoing message.
    [HarmonyPatch(typeof(Chat), nameof(Chat.SendText))]
    internal static class AlwaysShoutPatch
    {
        [HarmonyPrefix]
        private static void Prefix(ref Talker.Type type)
        {
            if (!ChatFeatures.Enabled) return;

            if (Configuration.ConfigManager.alwaysShout.Value)
            {
                type = Talker.Type.Shout;
            }
        }
    }
}
