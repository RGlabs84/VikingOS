using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using Splatform;
using UnityEngine;

namespace BarrkUI.ChatOverhaul
{
    // Everything that touches vanilla's chat DISPLAY pipeline lives in one file, because both features
    // here (case preservation, item-share link rendering) reason about the same three methods and the same
    // ordering constraint against Chat.OnNewChatMessage's `<`/`>` strip.
    //
    // 1) CASE PRESERVATION. Verified at IL level: Terminal.AddString(PlatformUserID,...) and
    //    Chat.AddInworldText each run `text = text.ToUpper()` for Talker.Type.Shout and
    //    `text = text.ToLowerInvariant()` for Talker.Type.Whisper (decompile 37834/37838 and 34481/34485),
    //    discarding whatever case the player typed. Those are LOCAL VARIABLE reassignments inside the
    //    method bodies, not something a prefix or postfix can intercept - hence a transpiler that deletes
    //    just those call instructions. Removing a 0-argument (string in, string out) call is stack-neutral,
    //    so what remains is `text = text`, leaving the original case intact without touching a byte of the
    //    surrounding Xbox-display-name and formatting logic, which we do not want to fork and re-maintain.
    //
    //    Two details confirmed by disassembly rather than assumed, because both would fail silently:
    //      - vanilla calls the PARAMETERLESS ToUpper()/ToLowerInvariant(), not the CultureInfo overloads,
    //        so AccessTools.Method(..., Type.EmptyTypes) matches and the transpiler is not a no-op;
    //      - those are the ONLY ToUpper/ToLower calls in any of the patched bodies, so nothing on a
    //        username, command keyword or comparison key is stripped as collateral.
    //
    //    Terminal.AddString(string title, ...) is patched too and contains the same case forcing, but it
    //    has zero call sites anywhere in vanilla - chat uses the PlatformUserID overload (34393). It is
    //    patched for the benefit of other mods that call it directly, not because vanilla needs it.
    //
    // 2) ITEM-SHARE LINK RENDERING. See ItemShareProtocol.cs for the sentinel scheme and ItemShareRpc.cs
    //    for why the item data arrives in the same message as the text. The prefix on OnNewChatMessage
    //    expands a share sentinel into a bracket-ESCAPED <link> fragment before that method's own strip
    //    runs (so the strip never sees a real angle bracket), and the output-stage prefixes below convert
    //    those escapes into real markup for the chat log, or drop them entirely for world-space text,
    //    after the strip has already happened.
    [HarmonyPatch]
    internal static class ChatMessagePatch
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.Chat");

        // ---- 1) case preservation ------------------------------------------------------------------------

        private static readonly MethodInfo ToUpperMethod =
            AccessTools.Method(typeof(string), nameof(string.ToUpper), Type.EmptyTypes);
        private static readonly MethodInfo ToLowerInvariantMethod =
            AccessTools.Method(typeof(string), nameof(string.ToLowerInvariant), Type.EmptyTypes);

        // Each patched body contains exactly one ToUpper() (Shout) and one ToLowerInvariant() (Whisper).
        private const int ExpectedRemovalsPerMethod = 2;

        // A transpiler that matches nothing still reports success - Harmony has no opinion about whether
        // your edit did anything. So if a game update moves or rewrites these calls, case preservation
        // would silently stop working with a completely clean log. Counting the removals and reporting
        // them through Diagnostics.Health turns that into a visible warning.
        //
        // The tail of an iterator runs when the enumeration completes, and Harmony fully enumerates a
        // transpiler's output before compiling it, so the report is guaranteed to fire exactly once per
        // patched method.
        private static IEnumerable<CodeInstruction> RemoveForcedCase(IEnumerable<CodeInstruction> instructions, string target)
        {
            int removed = 0;

            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(ToUpperMethod) || instruction.Calls(ToLowerInvariantMethod))
                {
                    removed++;
                    continue; // drop the call - the string already on the stack is left exactly as it was
                }
                yield return instruction;
            }

            ReportCaseFix(target, removed);
        }

        private static void ReportCaseFix(string target, int removed)
        {
            string feature = $"Case preservation ({target})";

            if (removed == ExpectedRemovalsPerMethod)
            {
                Diagnostics.Health(feature, true, $"removed {removed} case-forcing calls as expected");
                return;
            }

            if (removed > 0)
            {
                // A PARTIAL match is unambiguous: the calls are still recognisable, but there are not as
                // many as there should be. Nobody else removing them would leave a partial count.
                Diagnostics.Health(feature, false,
                    $"removed {removed} case-forcing call(s), expected {ExpectedRemovalsPerMethod}. Valheim has changed this " +
                    "method; case preservation may be partial (one channel fixed, the other not). Please report the game version.");
                return;
            }

            // Zero is genuinely AMBIGUOUS, and reporting it as a failure would cry wolf on a common setup.
            // A transpiler only ever sees the instruction stream as previous transpilers left it, and KG
            // Chat ships one that removes these exact two calls from this exact method (compat-against
            // decompile :18845) - NOPing them rather than deleting them, so if it ran first our
            // instruction.Calls() test matches nothing and we legitimately remove zero. The feature is fine
            // in that case: the calls are gone either way.
            //
            // The two causes cannot be told apart from inside the transpiler, so say so plainly and give
            // the one-line test that settles it, rather than guessing and being confidently wrong.
            Diagnostics.HealthUnknown(feature,
                "found no case-forcing calls to remove. Either another chat mod's transpiler already removed them " +
                "(KG Chat does exactly this, and is harmless here - the calls are gone either way), or Valheim has " +
                "changed this method and case preservation is dead. To tell which: shout something in mixed case - " +
                "if it displays as you typed it, this is fine.");
        }

        [HarmonyPatch(typeof(Terminal), nameof(Terminal.AddString),
            new[] { typeof(PlatformUserID), typeof(string), typeof(Talker.Type), typeof(bool) })]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> AddString_PlatformUserID_CaseFix(IEnumerable<CodeInstruction> instructions)
            => RemoveForcedCase(instructions, "chat log");

        // Patched for other mods' benefit only - this overload has no vanilla call sites, so it is
        // reported separately rather than being allowed to make the chat-log entry look redundant.
        [HarmonyPatch(typeof(Terminal), nameof(Terminal.AddString),
            new[] { typeof(string), typeof(string), typeof(Talker.Type), typeof(bool) })]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> AddString_Title_CaseFix(IEnumerable<CodeInstruction> instructions)
            => RemoveForcedCase(instructions, "titled overload, unused by vanilla");

        [HarmonyPatch(typeof(Chat), "AddInworldText",
            new[] { typeof(GameObject), typeof(long), typeof(Vector3), typeof(Talker.Type), typeof(UserInfo), typeof(string) })]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> AddInworldText_CaseFix(IEnumerable<CodeInstruction> instructions)
            => RemoveForcedCase(instructions, "floating world text");

        // ---- 2) item-share link rendering ----------------------------------------------------------------

        // Runs before OnNewChatMessage's body, and therefore before its `<`/`>` strip - the whole reason
        // this is a prefix. Verified at IL level that the mutation lands: the method's first instructions
        // hoist the `text` ARGUMENT into the closure field the strip later operates on, and a Harmony
        // prefix writes that argument slot before the body runs.
        //
        // senderID is the transport-stamped sender, which ItemShareProtocol checks against the origin
        // encoded in the share id - so a peer cannot pass off another player's share as their own, and a
        // share id lifted out of an older message resolves to inert text.
        [HarmonyPatch(typeof(Chat), nameof(Chat.OnNewChatMessage))]
        [HarmonyPrefix]
        private static void OnNewChatMessage_ResolveLinks(long senderID, ref string text)
        {
            if (!ChatFeatures.Enabled) return;

            try
            {
                if (ItemShareProtocol.ContainsShare(text))
                {
                    text = ItemShareProtocol.ResolveLinks(text, senderID);
                }
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(OnNewChatMessage_ResolveLinks)} failed (non-fatal, item share will show as raw text). Reason: {ex}");
            }
        }

        // Emote tokens expand HERE, at the output stage, and not in OnNewChatMessage - deliberately the
        // same decision as the item-share markup and for the same reason: OnNewChatMessage strips every
        // '<' and '>' from incoming text, so <sprite> markup inserted before that point would be
        // destroyed. A bare :name: token has no angle brackets and survives the strip untouched.
        [HarmonyPatch(typeof(Terminal), nameof(Terminal.AddString),
            new[] { typeof(PlatformUserID), typeof(string), typeof(Talker.Type), typeof(bool) })]
        [HarmonyPrefix]
        private static void AddString_PlatformUserID_Output(ref string text)
            => Apply(ref text, s => EmoteRenderer.Expand(ItemShareProtocol.ForChatLog(s)), nameof(AddString_PlatformUserID_Output));

        [HarmonyPatch(typeof(Terminal), nameof(Terminal.AddString),
            new[] { typeof(string), typeof(string), typeof(Talker.Type), typeof(bool) })]
        [HarmonyPrefix]
        private static void AddString_Title_Output(ref string text)
            => Apply(ref text, s => EmoteRenderer.Expand(ItemShareProtocol.ForChatLog(s)), nameof(AddString_Title_Output));

        [HarmonyPatch(typeof(Chat), "AddInworldText",
            new[] { typeof(GameObject), typeof(long), typeof(Vector3), typeof(Talker.Type), typeof(UserInfo), typeof(string) })]
        [HarmonyPrefix]
        private static void AddInworldText_Output(ref string text)
            => Apply(ref text, s => EmoteRenderer.Expand(ItemShareProtocol.ForWorldText(s)), nameof(AddInworldText_Output));

        // The floaters are TMP texts of their own, so each needs the sprite pages assigned or the markup
        // above renders as a missing-sprite box. The postfix runs right after vanilla created or reused
        // the instance for this message.
        [HarmonyPatch(typeof(Chat), "AddInworldText",
            new[] { typeof(GameObject), typeof(long), typeof(Vector3), typeof(Talker.Type), typeof(UserInfo), typeof(string) })]
        [HarmonyPostfix]
        private static void AddInworldText_AssignSprites(Chat __instance)
        {
            if (!ChatFeatures.Enabled) return;

            try
            {
                foreach (Chat.WorldTextInstance world in __instance.m_worldTexts)
                {
                    EmoteRenderer.AssignTo(world.m_textMeshField);
                }
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(AddInworldText_AssignSprites)} failed (non-fatal, floating text shows emote markup as boxes). Reason: {ex}");
            }
        }

        // The one place every output-stage rewrite passes through, and therefore the one place the
        // server's chat switch has to be checked: with it off, a share link and an emote token reach the
        // log exactly as they were typed, which is what a vanilla client would have shown anyway.
        private static void Apply(ref string text, Func<string, string> stage, string caller)
        {
            if (!ChatFeatures.Enabled) return;

            try
            {
                text = stage(text);
            }
            catch (Exception ex)
            {
                Log.LogError($"{caller} failed (non-fatal, item share markup may show literally). Reason: {ex}");
            }
        }
    }
}
