using System;
using System.Collections.Generic;
using BepInEx.Logging;
using HarmonyLib;

namespace BarrkUI
{
    // VikingOS's debug mode, and the health register underneath it.
    //
    // There are TWO different things here and conflating them would defeat the point of both:
    //
    //   TRACE  - verbose per-message/per-action narration, gated on the "99 - Debug/Debug Logging"
    //            setting and off by default. Answers "what happened". Noisy on purpose.
    //
    //   HEALTH - one line per feature, recorded at patch time, NEVER gated. Answers "does this feature
    //            still exist". This mod's two highest-risk mechanisms both fail SILENTLY: a transpiler
    //            whose target instruction has moved simply matches nothing and reports success, and an
    //            RPC registered against a null/replaced ZRoutedRpc never fires and logs nothing. Both
    //            would present to a player as "the mod stopped working" with a clean log. So every
    //            feature reports whether it actually attached, and anything that did not attach warns
    //            unconditionally.
    //
    // Trace takes a Func<string> rather than a string because these calls sit on per-frame and
    // per-message paths - passing an interpolated string would build it every time regardless of
    // whether debug is on, which is exactly the cost the gate is supposed to avoid.
    internal static class Diagnostics
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.Debug");

        // Insertion-ordered so the status dump reads in the order things actually attached.
        private static readonly List<string> _healthOrder = new List<string>();
        private static readonly Dictionary<string, string> _health = new Dictionary<string, string>();

        public static bool Enabled =>
            Configuration.ConfigManager.debugLogging != null && Configuration.ConfigManager.debugLogging.Value;

        public static bool OverlayEnabled =>
            Configuration.ConfigManager.debugOverlay != null && Configuration.ConfigManager.debugOverlay.Value;

        // ---- trace -----------------------------------------------------------------------------------

        public static void Trace(Func<string> message)
        {
            if (!Enabled) return;

            try
            {
                Log.LogInfo(message());
            }
            catch (Exception ex)
            {
                Log.LogWarning($"A trace message threw while being built (the traced operation itself is unaffected): {ex.Message}");
            }
        }

        // ---- health ----------------------------------------------------------------------------------

        // `ok == false` always warns, whatever the debug setting says. That is the entire contract.
        public static void Health(string feature, bool ok, string detail)
        {
            string line = (ok ? "OK      " : "DEGRADED") + $"  {feature}  -  {detail}";

            if (!_health.ContainsKey(feature)) _healthOrder.Add(feature);
            _health[feature] = line;

            if (ok)
            {
                Trace(() => "health: " + line);
            }
            else
            {
                Log.LogWarning($"{feature} is not working: {detail}");
            }
        }

        // A third state, for when we genuinely cannot tell whether a feature is working. Logged at INFO,
        // not as a warning: crying wolf on a benign, KNOWN cause trains people to ignore the warnings that
        // do matter. The detail must name the likely benign cause and how to tell the difference.
        public static void HealthUnknown(string feature, string detail)
        {
            string line = $"UNKNOWN   {feature}  -  {detail}";

            if (!_health.ContainsKey(feature)) _healthOrder.Add(feature);
            _health[feature] = line;

            Log.LogInfo($"{feature}: {detail}");
        }

        public static IEnumerable<string> StatusLines()
        {
            yield return $"{Plugin.PluginName} v{Plugin.PluginVersion}  -  debug logging {(Enabled ? "ON" : "off")}, overlay {(OverlayEnabled ? "ON" : "off")}";

            if (_healthOrder.Count == 0)
            {
                yield return "  (nothing has reported in yet - patches attach on load, RPCs on entering a world)";
                yield break;
            }

            foreach (string feature in _healthOrder)
            {
                yield return "  " + _health[feature];
            }
        }

        // ---- console command -------------------------------------------------------------------------

        // Registered directly at plugin Awake, with NO Harmony patch and no lifecycle anchor, because none
        // is needed: a ConsoleCommand registers itself into Terminal's static `commands` dictionary as it
        // is constructed (decompile 35518), that dictionary is a plain static field initialiser (35659),
        // and Terminal.InitTerminal only ever ADDS to it (35721 onwards) - it never clears or rebuilds it.
        //
        // The obvious-looking anchor, a postfix on Terminal.InitTerminal, is actually WORSE here: it is
        // called from Terminal.Awake (37658), so if any Terminal in the start scene wakes before BepInEx
        // has applied our patches, the guard at 35717 makes it a no-op forever and the command silently
        // never exists. Registering straight into a dictionary that is never emptied has no such window.
        //
        // Not a cheat command: it reports on and toggles this mod's own logging, and gives a player one
        // thing to run and paste when reporting a problem. It changes nothing in the world.
        private static bool _commandRegistered;

        public static void RegisterConsoleCommand()
        {
            if (_commandRegistered) return;

            try
            {
                new Terminal.ConsoleCommand("vikingos_debug",
                    "[on|off] - VikingOS:print feature status, and optionally turn debug logging on or off",
                    delegate (Terminal.ConsoleEventArgs args)
                    {
                        if (args.Args.Length > 1)
                        {
                            string arg = args.Args[1].ToLowerInvariant();
                            if (arg == "on" || arg == "1" || arg == "true")
                            {
                                Configuration.ConfigManager.debugLogging.Value = true;
                            }
                            else if (arg == "off" || arg == "0" || arg == "false")
                            {
                                Configuration.ConfigManager.debugLogging.Value = false;
                            }
                            else
                            {
                                args.Context.AddString("vikingos_debug: expected 'on' or 'off'.");
                                return;
                            }
                        }

                        foreach (string line in StatusLines())
                        {
                            args.Context.AddString(line);
                        }

                        args.Context.AddString("  session   : " + SessionState.Describe());
                        args.Context.AddString("  chat      : " + ChatOverhaul.ChatFeatures.Describe());
                        args.Context.AddString($"  shares    : {ChatOverhaul.ItemShareCache.Count} cached this session");
                        args.Context.AddString($"  gifs      : " + (ChatOverhaul.GifSearch.Configured ? (ChatOverhaul.GifSearch.UsingBuiltInKey ? "API key set (the shared one built into the mod)" : "API key set (your own)") : "no API key") +
                            $", server {(ChatOverhaul.GifSearch.AllowedByServer ? "allows" : "forbids")} sharing, " +
                            $"{ChatOverhaul.GifShareCache.Count} shared cached, {ChatOverhaul.GifMedia.Count} loaded (vikingos_gifcheck for a full check)");
                        args.Context.AddString($"  whisper   : " + (ChatOverhaul.WhisperRpc.CanReply
                            ? "/r replies to " + ChatOverhaul.WhisperRpc.LastFromName
                            : "nobody has whispered you yet"));
                        args.Context.AddString($"  trade     : {Trading.TradeRpc.State}" +
                            (Trading.TradeRpc.Busy ? $" with {Trading.TradeRpc.PartnerName}" : string.Empty) +
                            $"   escrow held here: {Trading.TradeEscrow.Count}");
                        args.Context.AddString($"  quests    : {Quests.QuestWindows.Describe()} (vikingos_questcheck for a full check)");
                    });

                // Layout state is verbose enough to deserve its own command rather than another dozen lines
                // on vikingos_debug, and 'reset' needs somewhere to live that is not a config-file edit.
                //
                // These were barrkui_* up to 0.5.2 and renamed with everything else at 0.6.0. No aliases:
                // nothing had shipped, so the only muscle memory to break was our own tester's.
                new Terminal.ConsoleCommand("vikingos_layout",
                    "[edit|reset|reset <element>] - VikingOS:show every movable UI element and its current offset",
                    delegate (Terminal.ConsoleEventArgs args)
                    {
                        if (args.Args.Length > 1 && args.Args[1].ToLowerInvariant() == "edit")
                        {
                            if (!SessionState.PlayerReady)
                            {
                                args.Context.AddString($"vikingos_layout: not in a world yet ({SessionState.Describe()}).");
                                return;
                            }

                            Layout.LayoutEditor.Toggle();
                            args.Context.AddString($"vikingos_layout: edit mode {(Layout.LayoutEditor.Active ? "on" : "off")}.");
                            return;
                        }

                        if (args.Args.Length > 1 && args.Args[1].ToLowerInvariant() == "reset")
                        {
                            if (args.Args.Length > 2)
                            {
                                string wanted = string.Join(" ", args.Args, 2, args.Args.Length - 2);
                                Layout.LayoutTarget target = FindTarget(wanted);
                                if (target == null)
                                {
                                    args.Context.AddString($"vikingos_layout: no element matching '{wanted}'. Run 'vikingos_layout' for the list.");
                                    return;
                                }

                                Layout.LayoutEngine.Reset(target);
                                args.Context.AddString($"vikingos_layout: {target.Label} reset to where the game left it.");
                                return;
                            }

                            Layout.LayoutEngine.ResetAll();
                            args.Context.AddString("vikingos_layout: every element reset.");
                            return;
                        }

                        foreach (string line in Layout.LayoutEngine.Describe().Split('\n'))
                        {
                            args.Context.AddString(line.TrimEnd('\r'));
                        }
                    });

                // Separate command rather than a flag on vikingos_debug: this one writes a file and is the
                // thing to ask a player to run and send, so it wants its own obvious name.
                new Terminal.ConsoleCommand("vikingos_dumpui",
                    "VikingOS: write the live UI tree (canvases, scalers, every RectTransform) to a file",
                    delegate (Terminal.ConsoleEventArgs args)
                    {
                        if (!SessionState.IsLive)
                        {
                            args.Context.AddString($"vikingos_dumpui: not in a world yet ({SessionState.Describe()}).");
                            return;
                        }

                        try
                        {
                            args.Context.AddString("vikingos_dumpui: wrote " + UiDump.Write());
                        }
                        catch (Exception ex)
                        {
                            args.Context.AddString("vikingos_dumpui failed: " + ex.Message);
                            Log.LogError(ex.ToString());
                        }
                    });

                // The trade self-test. Its own command rather than a flag on vikingos_debug because it is
                // the only one of these that MOVES anything, and a thing that moves items should have to be
                // typed on purpose. The body lives in Trade/TradeTest.cs; only the registration is here, so
                // "where are the console commands registered" keeps one answer.
                new Terminal.ConsoleCommand("vikingos_tradetest",
                    "[roundtrip|swap|dupe|refund|status|claim] - VikingOS:drive the real trade settlement path solo",
                    delegate (Terminal.ConsoleEventArgs args)
                    {
                        try
                        {
                            Trading.TradeTest.Run(args);
                        }
                        catch (Exception ex)
                        {
                            args.Context.AddString("vikingos_tradetest failed: " + ex.Message);
                            Log.LogError(ex.ToString());
                        }
                    });

                // The whisper half of the same problem trading had: client-to-client, one tester, nobody to
                // talk to. Whispers yourself, which the picker and /w will never offer.
                // GIF search: settings, the checks that need no network, then the ones that do. 'send' also
                // shares KLIPY's documentation example with yourself through the real path. See Chat/GifCheck.cs.
                new Terminal.ConsoleCommand("vikingos_gifcheck",
                    "[send] - VikingOS:check GIF search (settings, address safety, KLIPY reachable, a GIF decodes); 'send' shares a test GIF with yourself",
                    delegate (Terminal.ConsoleEventArgs args)
                    {
                        bool send = args.Args.Length > 1 && args.Args[1].ToLowerInvariant() == "send";
                        ChatOverhaul.GifCheck.Run(line => args.Context.AddString(line), send);
                    });

                // Hall of Arms. 'status' reads only; 'cells', 'guards', 'migrate' and 'arrows' work on throwaway inventories, never yours. Body: HallOfArms/Engine/SlotsTest.cs.
                new Terminal.ConsoleCommand("vikingos_slotstest",
                    "[status|cells|guards|migrate|arrows|all] - VikingOS:Hall of Arms slots - what is where, and the self-tests (on throwaway inventories)",
                    delegate (Terminal.ConsoleEventArgs args)
                    {
                        try
                        {
                            HallOfArms.SlotsTest.Run(line => args.Context.AddString(line), args.Args.Length > 1 ? args.Args[1] : "status");
                        }
                        catch (Exception ex)
                        {
                            args.Context.AddString("vikingos_slotstest failed: " + ex.Message);
                            Log.LogError(ex.ToString());
                        }
                    });

                // Moves items, so its own command: turns Hall of Arms off and empties its rows into the bag. Run before removing VikingOS.
                new Terminal.ConsoleCommand("vikingos_slots_unpack",
                    "VikingOS:turn Hall of Arms off and move everything in its rows into your bag (gear stays worn) - run before removing VikingOS",
                    delegate (Terminal.ConsoleEventArgs args)
                    {
                        try
                        {
                            HallOfArms.SlotsTest.Unpack(line => args.Context.AddString(line));
                        }
                        catch (Exception ex)
                        {
                            args.Context.AddString("vikingos_slots_unpack failed: " + ex.Message);
                            Log.LogError(ex.ToString());
                        }
                    });

                // The VALtima quest windows: is the facade found, what does it say, does the reader understand it. Reads only.
                new Terminal.ConsoleCommand("vikingos_questcheck",
                    "VikingOS:check the VALtima quest windows (facade found, journal and dialog readable, the reader's offline self-test)",
                    delegate (Terminal.ConsoleEventArgs args)
                    {
                        try
                        {
                            Quests.QuestCheck.Run(line => args.Context.AddString(line));
                        }
                        catch (Exception ex)
                        {
                            args.Context.AddString("vikingos_questcheck failed: " + ex.Message);
                            Log.LogError(ex.ToString());
                        }
                    });

                new Terminal.ConsoleCommand("vikingos_whispertest",
                    "VikingOS: whisper yourself and check the whole path - sanitiser, reply target, privacy",
                    delegate (Terminal.ConsoleEventArgs args)
                    {
                        try
                        {
                            ChatOverhaul.WhisperTest.Run(args);
                        }
                        catch (Exception ex)
                        {
                            args.Context.AddString("vikingos_whispertest failed: " + ex.Message);
                            Log.LogError(ex.ToString());
                        }
                    });

                _commandRegistered = true;
                Health("Console command", true,
                    "'vikingos_debug', 'vikingos_dumpui', 'vikingos_layout', 'vikingos_tradetest', " +
                    "'vikingos_gifcheck', 'vikingos_questcheck' and 'vikingos_whispertest' registered");
            }
            catch (Exception ex)
            {
                Health("Console command", false, $"'vikingos_debug' could not be registered. Reason: {ex.Message}");
                Log.LogError(ex.ToString());
            }
        }

        // Matches on the element's id ("Hud.Stamina") or its label ("Stamina bar"), case-insensitively, so
        // a player can type what they saw in the listing without worrying which column it came from.
        private static Layout.LayoutTarget FindTarget(string wanted)
        {
            foreach (Layout.LayoutTarget target in Layout.LayoutEngine.Targets)
            {
                if (string.Equals(target.Id, wanted, StringComparison.OrdinalIgnoreCase)) return target;
                if (string.Equals(target.Label, wanted, StringComparison.OrdinalIgnoreCase)) return target;
            }
            return null;
        }
    }
}
