using System;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;

namespace BarrkUI.Compat
{
    // Stops KG Chat from installing itself, without touching the rest of KG Marketplace & Server NPCs.
    //
    // WHY THIS IS NOT A SKIN-OVER-IT PROBLEM. KG Chat is not a mod that patches chat; it REPLACES it, and
    // it does so destructively. From its own ApplyKGChat (compat-against decompile :19340-19371):
    //
    //     ZRoutedRpc.instance.m_functions.Remove("ChatMessage".GetStableHashCode());
    //     ZRoutedRpc.instance.m_functions.Remove("RPC_TeleportPlayer".GetStableHashCode());
    //     Chat.instance.m_chatWindow.gameObject.SetActive(value: false);
    //     Chat.instance.m_input.gameObject.SetActive(value: false);
    //     Chat.instance.m_output.gameObject.SetActive(value: false);
    //     UnityEngine.Object.DestroyImmediate(Chat.instance);
    //     kgChat = Object.Instantiate(original_KG_Chat, parent).transform.Find("KGChat").GetComponent<Chat>();
    //
    // It unregisters vanilla's own routed RPCs, deactivates the vanilla window/input/output, DESTROYS the
    // vanilla Chat component and instantiates its own Chat from an asset bundle. There is nothing left for
    // VikingOS to attach to: the input field it reads for focus is deactivated, the Chat.instance it talks
    // to is a different object, and the RPC vanilla chat travels on no longer has a handler.
    //
    // WHY THE KILL MUST BE PREEMPTIVE. ApplyKGChat has no teardown branch - it is one-way, and it has
    // already called DestroyImmediate by the time anyone could react. So this blocks the install rather
    // than trying to undo it.
    //
    // WHY BLOCKING THAT ONE METHOD IS SUFFICIENT AND SAFE. Every runtime KG Chat patch is gated on its
    // `kgChat` field being non-null, and that field is assigned nowhere else:
    //     Chat_OnNewChatMessage_Patch  :19155  if (!kgChat) return true;
    //     Chat_AddInworldText_Patch    :19135  if (!kgChat) return true;
    //     Chat_InputText_Patch         :19072  if ((bool)kgChat && ...)
    //     EmojiPatchV2                 :19120  if ((bool)kgChat)
    //     Menu_Patch                   :18806  if ((bool)kgChat)
    //     Chat_isAllowedCommand_Patch  :19196  __result |= (bool)kgChat && ...
    //     Terminal_UpdateChat_Patch    :18873  compares __instance against kgChat
    //     KGChat_Update                :19376  if ((bool)kgChat && ...)
    // With kgChat left null every one of those falls straight through to vanilla behaviour. Nothing else
    // in KG Marketplace reads it, so the marketplace, NPCs and quests are entirely unaffected.
    //
    // Two KG transpilers are NOT gated, because a transpiler is applied at patch time rather than checked
    // at runtime, and both are harmless with the chat module dead:
    //     Chat_Patches2  :18845  removes the same ToUpper()/ToLowerInvariant() calls VikingOS removes -
    //                            see ChatMessagePatch.ReportCaseFix for why that overlap is benign but
    //                            makes our own removal count unreliable as a health signal.
    //     Chat_Patches3  :18814  NOPs KeyCode 323/324 (Mouse0/Mouse1) handling in Chat.Update.
    //
    // SOFT DEPENDENCY, NOT A REFERENCE. VikingOS must build and run with KG Marketplace absent, so nothing
    // here is compile-time bound to it - the type and method are resolved by name at runtime and the patch
    // is only applied if both are found. Plugin.cs declares a BepInDependency soft dependency on
    // "MarketplaceAndServerNPCs" purely to guarantee BepInEx has LOADED that assembly before our Awake
    // runs; without it AccessTools.TypeByName could search a set of assemblies that does not include it yet.
    internal static class KgChatOverride
    {
        private const string KgChatTypeName = "Marketplace.Modules.KG_Chat.KG_Chat";
        private const string ApplyMethodName = "ApplyKGChat";

        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.Compat.KGChat");

        public static void Apply(Harmony harmony)
        {
            try
            {
                Type kgChatType = AccessTools.TypeByName(KgChatTypeName);
                if (kgChatType == null)
                {
                    Diagnostics.Trace(() => "KG Chat not installed - nothing to override.");
                    return;
                }

                if (!Configuration.ConfigManager.killKgChat.Value)
                {
                    Diagnostics.Health("KG Chat override", true,
                        "KG Chat is installed and VikingOS is configured to leave it alone - VikingOS's chat features will not work while it owns the chat window");
                    return;
                }

                MethodInfo applyMethod = AccessTools.Method(kgChatType, ApplyMethodName);
                if (applyMethod == null)
                {
                    Diagnostics.Health("KG Chat override", false,
                        $"found {KgChatTypeName} but not its {ApplyMethodName} method - KG Marketplace has changed. " +
                        "KG Chat will take over the chat window and VikingOS's chat features will not work. Please report this.");
                    return;
                }

                harmony.Patch(applyMethod,
                    prefix: new HarmonyMethod(AccessTools.Method(typeof(KgChatOverride), nameof(SuppressInstall))));

                Diagnostics.Health("KG Chat override", true,
                    "KG Chat install suppressed; the rest of KG Marketplace is untouched");
            }
            catch (Exception ex)
            {
                Diagnostics.Health("KG Chat override", false,
                    $"could not suppress KG Chat, so it will take over the chat window. Reason: {ex.Message}");
                Log.LogError(ex.ToString());
            }
        }

        // Returning false skips ApplyKGChat's body entirely, so `kgChat` is never assigned and the vanilla
        // Chat component is never destroyed. KG re-raises this on every synced-config change, so this can
        // be called many times per session - it stays silent after the first to avoid spamming the log.
        private static bool _announced;

        private static bool SuppressInstall()
        {
            if (!Configuration.ConfigManager.killKgChat.Value)
            {
                return true;
            }

            if (!_announced)
            {
                _announced = true;
                Log.LogInfo("KG Chat tried to replace the vanilla chat window; VikingOS blocked it. " +
                            "The rest of KG Marketplace is unaffected. Set '4 - Compatibility/Disable KG Chat' " +
                            "to false if you would rather keep KG Chat.");
            }

            return false;
        }

        // Called once the world is up, to catch the case where KG Chat installed anyway - for example if a
        // future KG build installs it from somewhere other than ApplyKGChat. Detected by the GameObject name
        // KG gives its own Chat clone (its own Chat_Awake_Patch tests for exactly this at :18769).
        public static void VerifyOutcome()
        {
            try
            {
                if (AccessTools.TypeByName(KgChatTypeName) == null) return;
                if (!Configuration.ConfigManager.killKgChat.Value) return;
                if (Chat.instance == null) return;

                if (Chat.instance.gameObject.name == "KGChat")
                {
                    Diagnostics.Health("KG Chat override", false,
                        "KG Chat took over the chat window despite the override - VikingOS's chat features will not " +
                        "work this session. KG Marketplace has probably changed how it installs. Please report this.");
                }
                else
                {
                    Diagnostics.Trace(() => "Verified: vanilla Chat is still the live chat window.");
                }
            }
            catch (Exception ex)
            {
                Log.LogError($"KG Chat outcome verification failed (non-fatal). Reason: {ex}");
            }
        }
    }
}
