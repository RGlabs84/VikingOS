using System;
using System.Collections.Generic;
using BarrkUI.Configuration;
using BarrkUI.Skin;
using BarrkUI.UI;
using HarmonyLib;
using SharedUI;
using UnityEngine;

namespace BarrkUI.Quests
{
    // THE QUEST WINDOWS: a giver's dialog and the journal, in VikingOS's gilt frame, drawn from what VALtimaOnline's quest facade says. The
    // pinned-quest display is a HUD widget and lives in UI/HudWidgets.cs with the others; this file feeds it (PinnedBlocks) and owns
    // everything else.
    //
    // WHO DECIDES WHAT. VALtimaOnline's server decides every quest question and its client sends the answer down as JSON. This file draws
    // that JSON and sends the player's clicks back through ValtimaQuestBridge; it holds no quest state of its own beyond what is on screen
    // (which entry is selected, which reward is picked, which window is open). A click only SENDS a request: the dialog or journal that
    // comes back is what changes the picture.
    //
    // WHEN IT ACTS. Only in a world running VALtimaOnline (Skin/ValtimaMode), only with the setting on, and only when the bridge found a
    // facade it can use. It then CLAIMS the quest UI, which hides VALtima's plain windows; and it lets the claim go the moment any of that
    // stops being true - including when its own drawing throws, so a bug here costs the player VikingOS's windows and never the quest UI.
    //
    // THE WINDOWS (Menus schema v2, 0.11.4). Each is a UI.VosWindow registered with UI.VosWindows - "VikingOS.QuestDialog" and
    // "VikingOS.QuestJournal" - and modal, as VALtima's own are: the cursor is free and the game's input is held, Esc closes the newest, the
    // pause menu stays shut on that press, the wheel does not zoom the camera, and the window shuts for the pause menu and the map. That
    // is the registry's, not this file's: what this file used to do for itself (its own frame and drag, the 28-pixel clamp, the saved
    // centre, UIFocus claims raised from Update, Esc read from OnGUI, a Menu.Show gate and the wheel through ZInput) is gone.
    // The journal is registered WITH the inventory: the Hall of Arms' journal rune is clicked inside the open inventory and opens it
    // there (RuneActions), which a window that shuts when the inventory is up could not do.
    //
    // The windows follow the quest state, not the other way round: SyncWindows opens a VosWindow when the dialog or the journal is up and
    // closes it when that state goes (a read, a fault, a key, a giver walking away, the registry's Esc), so there is one truth.
    internal static class QuestWindows
    {
        private static readonly BepInEx.Logging.ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.Quests");

        private const float ReadInterval = 0.4f;
        private const float ClaimRetrySeconds = 2f;

        // ---- the two windows -----------------------------------------------------------------------------------------------------------
        //
        // Their entries hold the window's CENTRE as a fraction of the screen (defaults 0.5 / 0.46), which is what legacyFractions reads;
        // the first drag writes pixels.

        private static readonly VosWindow DialogWin = new VosWindow("VikingOS.QuestDialog", DialogSize,
            () => ConfigManager.questDialogX, () => ConfigManager.questDialogY, legacyFractions: true);

        private static readonly VosWindow JournalWin = new VosWindow("VikingOS.QuestJournal", JournalSize,
            () => ConfigManager.questJournalX, () => ConfigManager.questJournalY, legacyFractions: true);

        static QuestWindows()
        {
            // Both close through CloseAll (Esc, the pause menu, the map, another window opening): it is safe when nothing is open.
            VosWindows.Register(DialogWin.Id, () => DialogShown, CloseAll, modal: true);
            VosWindows.Register(JournalWin.Id, () => JournalWinShown, CloseAll, modal: true, withInventory: true);
        }

        // ---- state ---------------------------------------------------------------------------------------------------------------------

        private static bool _claimed;
        private static bool _failed;
        private static float _claimRetryAt;
        private static string _refusedBy;

        private static QuestJournal _journal;
        private static string _journalText;
        private static QuestDialog _dialog;
        private static string _dialogText;

        private static bool _journalOpen;
        private static bool _showFinished;
        private static string _selected;
        private static string _armedAbandon;
        private static float _nextRead;
        private static bool _readNow;
        private static bool _hooked;

        private static readonly Dictionary<string, int> Picked = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> Refused = new Dictionary<string, string>(StringComparer.Ordinal);

        // Everything a click starts that changes what exists (rule 11): queued by the window's callback, run by Draw after the window
        // has been laid out. Kept as this file's own queue rather than moved onto VosWindow.Queue: the actions are not about one window
        // (a pin changes the tracker, a reward pick the dialog, an abandon the journal), the two windows share it, and it already
        // runs on every event, so moving it would change nothing but the risk.
        private static readonly Queue<Action> Pending = new Queue<Action>();

        // ---- what the rest of the mod asks ----------------------------------------------------------------------------------------------

        // VikingOS holds the quest UI and is drawing it.
        public static bool Active => _claimed && !_failed;

        // The journal is open AND there is something to draw in it. A journal that is "open" with no document read would hold the cursor and
        // the game's input with nothing on screen to explain why, so the two are never allowed to differ.
        private static bool JournalShown => _journalOpen && _journal != null;

        public static bool WindowOpen => Active && (_dialog != null || JournalShown);

        // What the registry asks: the dialog is up, the journal is up and no giver is talking (the dialog comes first).
        private static bool DialogShown => Active && _dialog != null && DialogWin.IsOpen;
        private static bool JournalWinShown => Active && JournalShown && _dialog == null && JournalWin.IsOpen;

        private static readonly List<TrackerBlock> NoBlocks = new List<TrackerBlock>();
        private static List<TrackerBlock> _blocks = NoBlocks;
        private static int _blocksMore;
        private static bool _blocksDirty = true;
        private static string _blocksLanguage;

        // The quests the player has pinned to the screen, as blocks for the HUD panel. Empty unless VikingOS is drawing the quest windows: with
        // VALtima's own in charge, its tracker is the one on screen and a second would double it. Rebuilt when the journal or the pins change
        // - or the game's language does, the status lines in the blocks being words - not on each of the several OnGUI passes a frame makes.
        public static List<TrackerBlock> PinnedBlocks
        {
            get
            {
                if (!Active || _journal == null) return NoBlocks;
                if (_blocksDirty || _blocksLanguage != VosText.Language)
                {
                    _blocks = QuestTracker.Build(_journal, QuestPins.IsPinned, out _blocksMore);
                    _blocksDirty = false;
                    _blocksLanguage = VosText.Language;
                }
                return _blocks;
            }
        }

        // Pinned quests the panel had no room for (see PinnedBlocks, which must be read first).
        public static int PinnedOverflow => _blocksDirty ? 0 : _blocksMore;

        // The rect of whichever window is up, for ChatOverhaulWindow.OverOwnChrome: a click on it must count as VikingOS chrome.
        public static Rect PanelRect
        {
            get
            {
                if (!WindowOpen) return default;
                if (DialogWin.IsOpen) return DialogWin.Rect;
                return JournalWin.IsOpen ? JournalWin.Rect : default;
            }
        }

        // For the test driver: the two window objects (Rect, IsOpen); the registry ids are their Id.
        internal static VosWindow DialogWindow => DialogWin;
        internal static VosWindow JournalWindow => JournalWin;

        public static string Describe()
        {
            string state = !ConfigManager.questWindows.Value ? "switched off"
                : _failed ? "FAILED this session (VALtima's own windows are serving)"
                : _claimed ? "drawing"
                : _refusedBy != null ? "not drawing: the quest UI is held by " + _refusedBy
                : !ValtimaQuestBridge.Bound ? "not drawing: " + ValtimaQuestBridge.Problem
                : !ValtimaMode.Active ? "waiting (not in a VALtima world)"
                : "waiting";

            return $"{state}; journal {(_journal != null ? _journal.Active.Count + " active, " + _journal.Done.Count + " finished" : "not read")}, {QuestPins.Count} pinned; "
                   + $"dialog {(_dialog != null ? "open with " + _dialog.NpcName : "closed")}; journal window {(JournalShown ? "open" : "closed")}";
        }

        // ---- the frame, every Update -----------------------------------------------------------------------------------------------------

        public static void Tick()
        {
            try
            {
                TickCore();
            }
            catch (Exception ex)
            {
                Fail("Tick", ex);
            }

            // However the state moved this frame (a read, a key, a fault, the registry's Esc), the windows follow it.
            try
            {
                SyncWindows();
            }
            catch (Exception ex)
            {
                Fail("the windows", ex);
            }
        }

        private static void TickCore()
        {
            ValtimaQuestBridge.Poll();
            HookEvents();

            bool want = !_failed && ConfigManager.questWindows != null && ConfigManager.questWindows.Value
                        && ValtimaQuestBridge.Bound && ValtimaMode.Active;

            if (want && !_claimed) TryClaim();
            else if (!want && _claimed) Unclaim("no longer wanted");

            if (!_claimed) return;

            // Rule 12: the player is dead, gone, or in a cutscene - the window has nobody to talk to. (A giver who is out of reach is
            // VALtima's to decide: it closes the dialog from its side, and OnDialogChanged follows.)
            Player me = Player.m_localPlayer;
            if (me == null || me.IsDead() || me.InCutscene())
            {
                if (_journalOpen || _dialog != null) CloseAll();
                return;
            }

            // The character's pins are loaded once per character. A journal read before they were could not forget the stale ones, so
            // the load prunes against whatever journal is already in hand.
            if (QuestPins.Sync(me))
            {
                _blocksDirty = true;
                if (_journal != null) QuestPins.Prune(_journal);
            }

            float now = Time.unscaledTime;
            if (_readNow || now >= _nextRead)
            {
                _readNow = false;
                _nextRead = now + ReadInterval;
                Refresh();

                // An unreadable document hands the quest UI back (Fail), and nothing below should act on what that just cleared.
                if (_failed || !_claimed) return;
            }

            HandleJournalKeys();

            // The journal's document went away under an open window (a new character, a reload): there is nothing left to show.
            if (_journalOpen && _journal == null) _journalOpen = false;

            Watchdog(now);
        }

        // The VosWindows are open exactly while there is something to show in them: a giver's dialog, or the journal with no giver talking.
        // Closes first, so a window going away never holds the registry's "newest" over one that is coming.
        private static void SyncWindows()
        {
            bool wantDialog = Active && _dialog != null;
            bool wantJournal = Active && JournalShown && _dialog == null;

            if (!wantDialog && DialogWin.IsOpen) DialogWin.Close();
            if (!wantJournal && JournalWin.IsOpen) JournalWin.Close();

            if (wantDialog && !DialogWin.IsOpen) DialogWin.Open();
            if (wantJournal && !JournalWin.IsOpen) JournalWin.Open();
        }

        // A window that is open while nothing draws it is the worst thing this file could do: the cursor is free and the game's input is held,
        // with nothing on screen to explain why. It can happen if something earlier in Plugin.OnGUI throws every frame (OnGUI stops at the
        // first exception), so Draw never gets its turn. The emoji and GIF pickers carry a watchdog for the same reason; this is theirs.
        //
        // It asks for BOTH a stretch of time and a run of frames. One long frame - an autosave, a garbage collection, the desktop holding the
        // window by its title bar - makes the clock jump by seconds inside a single Update, and a window that was only waiting for that frame
        // is not broken; twenty frames with nothing drawn are. A trip closes the windows; three trips with no drawn frame between them are
        // not a hiccup, and the quest UI goes back to VALtima.
        private const float WatchdogSeconds = 1.5f;
        private const int WatchdogFrames = 20;
        private static float _lastDrawAt = -10f;
        private static int _lastDrawFrame = -100;
        private static float _openSince = -1f;
        private static int _openFrame;
        private static int _watchdogTrips;

        private static void Watchdog(float now)
        {
            if (!WindowOpen)
            {
                _openSince = -1f;
                return;
            }

            if (_openSince < 0f)
            {
                _openSince = now;
                _openFrame = Time.frameCount;
            }

            if (now - Mathf.Max(_openSince, _lastDrawAt) <= WatchdogSeconds) return;
            if (Time.frameCount - Math.Max(_openFrame, _lastDrawFrame) < WatchdogFrames) return;

            _openSince = -1f;
            _watchdogTrips++;
            Log.LogWarning($"quests: a quest window was open for {WatchdogFrames}+ frames over {WatchdogSeconds:F1} s without being drawn (something earlier in OnGUI is probably failing), so it was closed to give the cursor and the keyboard back (trip {_watchdogTrips} of 3).");
            CloseAll();

            if (_watchdogTrips >= 3) Fail("the watchdog", new InvalidOperationException("the quest windows were open but never drawn, three times in a row"));
        }

        // A window was drawn: the proof the watchdog waits for, and the end of any run of trips.
        private static void Drawn()
        {
            _lastDrawAt = Time.unscaledTime;
            _lastDrawFrame = Time.frameCount;
            _watchdogTrips = 0;
        }

        // The cursor and input claims are the registry's now (UI.VosWindows.Tick raises them for every registered window that is open).
        // Kept only because Plugin.cs still calls it each frame; it does nothing.
        public static void PumpInputClaim()
        {
        }

        // Called when a world ends: nothing that belonged to the old session may stand.
        public static void ResetSession()
        {
            try
            {
                if (_claimed) Unclaim("the world ended");
                ClearState();
            }
            catch (Exception ex)
            {
                Log.LogWarning($"quests: reset failed (non-fatal). Reason: {ex.Message}");
            }
        }

        // ---- claim and release ---------------------------------------------------------------------------------------------------------

        private static void TryClaim()
        {
            if (Time.unscaledTime < _claimRetryAt) return;

            if (ValtimaQuestBridge.ClaimUi())
            {
                _claimed = true;
                _refusedBy = null;
                _readNow = true;
                Log.LogInfo("quests: VikingOS now draws VALtima's quest windows.");
                return;
            }

            // Another skin holds it. Ask again now and then - it may let go - but say so once.
            _claimRetryAt = Time.unscaledTime + ClaimRetrySeconds;
            string owner = ValtimaQuestBridge.UiOwner();
            if (_refusedBy != (owner ?? "another skin"))
            {
                _refusedBy = owner ?? "another skin";
                Log.LogInfo($"quests: the quest UI is held by {_refusedBy}, so VikingOS leaves the quest windows to it.");
            }
        }

        private static void Unclaim(string why)
        {
            if (_claimed)
            {
                ValtimaQuestBridge.ReleaseUi();
                Log.LogInfo($"quests: VikingOS gave the quest UI back ({why}).");
            }

            _claimed = false;
            ClearState();
        }

        private static void ClearState()
        {
            _journal = null;
            _journalText = null;
            _dialog = null;
            _dialogText = null;
            _journalOpen = false;
            _showFinished = false;
            _selected = null;
            _armedAbandon = null;
            _readNow = false;
            Picked.Clear();
            Refused.Clear();
            Pending.Clear();
            QuestPins.Reset();
            _blocks = NoBlocks;
            _blocksMore = 0;
            _blocksDirty = true;
            _journalListScroll = Vector2.zero;

            // Rule 12 for the whole session going: nothing is left to show, so the windows (and with them the registry's claims) go too.
            DialogWin.Close();
            JournalWin.Close();
        }

        // A fault in this file hands the quest UI straight back to VALtima: the player keeps a working (plain) quest window, and the log says why.
        private static void Fail(string where, Exception ex)
        {
            if (_failed) return;
            _failed = true;
            Log.LogError($"quests: VikingOS's quest windows failed in {where} and are off for this session; VALtima's own windows take over. Reason: {ex}");
            try
            {
                Unclaim("a fault");
            }
            catch (Exception)
            {
            }
        }

        // ---- reading what the facade says ------------------------------------------------------------------------------------------------

        private static void HookEvents()
        {
            if (_hooked || !ValtimaQuestBridge.Bound) return;
            _hooked = true;
            ValtimaQuestBridge.Changed += () => _readNow = true;
            ValtimaQuestBridge.DialogChanged += OnDialogChanged;
            ValtimaQuestBridge.JournalRequested += OnJournalRequested;
        }

        private static void OnDialogChanged(string npcId)
        {
            _readNow = true;
            if (npcId == null && _dialog != null)
            {
                // Closed from VALtima's side (or by our own CloseAll, which has already done this). SyncWindows closes the window.
                _dialog = null;
                _dialogText = null;
                Picked.Clear();
                Refused.Clear();
            }
        }

        // VALtimaOnline's own journal key (L unless changed), reported to the skin that holds the quest UI. VALtima raises it only while the
        // game's input is free, so in practice it is an opening.
        private static void OnJournalRequested()
        {
            if (!Active || _dialog != null) return;
            ToggleJournal();
        }

        private static int _toggledFrame = -1;

        // Opens the journal, or closes it. Two keys can ask in the same frame - VikingOS's own and VALtima's, when a player sets both to one
        // key - and the second ask is the same keypress: ignored, or the journal would open and shut in a single frame.
        private static void ToggleJournal()
        {
            if (_toggledFrame == Time.frameCount) return;
            _toggledFrame = Time.frameCount;

            if (_journalOpen)
            {
                CloseAll();
                return;
            }

            // Nothing to show until the server's journal has been read; no empty window holding the cursor in the meantime. But the key is
            // never silent: while VikingOS holds the quest UI VALtima's own key says nothing either, and a world with quests switched off
            // never sends a journal at all.
            _readNow = true;
            if (_journal == null)
            {
                Tell(VosText.L("vos_quest_no_journal"));
                return;
            }

            // A trade is not given up for a journal: the trade window is a holder in the registry, so a journal opened over it would be
            // shut again on the spot, and silently. Say why instead. The journal key cannot get here (the trade window holds the game's
            // input, so the key's own test says no); the Hall of Arms' journal rune, clicked inside the open inventory beside the
            // trade, can.
            if (Trading.TradeWindow.IsOpen)
            {
                Tell(VosText.L("vos_quest_trade_busy"));
                return;
            }

            if (_dialog != null) return;   // a giver is talking: the dialog comes first

            _journalOpen = true;
            _armedAbandon = null;
        }

        // The Hall of Arms journal rune: the same toggle as the journal key. False when VikingOS is not drawing the VALtima quest windows.
        internal static bool ToggleJournalFromHall()
        {
            if (!Active) return false;
            ToggleJournal();
            return true;
        }

        // A line at the top left of the screen, the way the game itself talks to the player.
        private static void Tell(string text)
        {
            try
            {
                Player me = Player.m_localPlayer;
                if (me != null) me.Message(MessageHud.MessageType.TopLeft, text);
            }
            catch (Exception)
            {
            }
        }

        private static void HandleJournalKeys()
        {
            bool ours = ConfigManager.questJournalKey != null && ConfigManager.questJournalKey.Value.IsDown();

            // VALtima stops reporting its key while a VikingOS window holds the game's input (its own test for "is the game free" sees the
            // claim), so closing with ITS key is read here, from its setting. Opening with it is the event above.
            bool theirs = _journalOpen && ValtimaQuestBridge.JournalKeyPressed();

            if (!ours && !theirs) return;
            if (_dialog != null) return;                    // a giver is talking: the dialog comes first
            if (TypingInChat()) return;
            if (!_journalOpen && !InputFree()) return;      // opening needs the game free; closing is ours to do

            ToggleJournal();
        }

        // The rules VALtimaOnline's own windows use for "may a hotkey act now": not in a text box, a menu, the console, the map, the
        // inventory or a shop. Chat.HasFocus is the game's own question and also answers yes for any VikingOS window holding the input.
        private static bool InputFree()
        {
            try
            {
                if (Console.IsVisible() || TextInput.IsVisible() || Menu.IsVisible()) return false;
                if (Chat.instance != null && Chat.instance.HasFocus()) return false;
                return !(InventoryGui.IsVisible() || Minimap.IsOpen() || StoreGui.IsVisible());
            }
            catch (Exception)
            {
                return false;
            }
        }

        // The chat box really has the keyboard. Chat.HasFocus cannot say so while a quest window is up, because the claim makes it true.
        private static bool TypingInChat()
        {
            try
            {
                return Chat.instance != null && Chat.instance.m_input != null && Chat.instance.m_input.isFocused;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void Refresh()
        {
            string j = ValtimaQuestBridge.JournalJson();
            if (!string.Equals(j, _journalText, StringComparison.Ordinal))
            {
                _journalText = j;
                if (j == null)
                {
                    _journal = null;
                    _blocksDirty = true;
                }
                else if (QuestJson.TryParseJournal(j, out QuestJournal parsed, out string error))
                {
                    _journal = parsed;
                    _blocksDirty = true;

                    // A quest that is no longer in the journal - finished, abandoned, failed - is no longer pinned.
                    QuestPins.Prune(parsed);
                }
                else
                {
                    // A document this build cannot read means every window would be guessing. Hand the UI back instead.
                    Fail("reading the journal", new FormatException(error));
                    return;
                }
            }

            string d = ValtimaQuestBridge.DialogJson();
            if (!string.Equals(d, _dialogText, StringComparison.Ordinal))
            {
                bool wasOpen = _dialog != null;
                _dialogText = d;
                if (d == null)
                {
                    _dialog = null;
                }
                else if (QuestJson.TryParseDialog(d, out QuestDialog parsed, out string error))
                {
                    if (!wasOpen || _dialog.NpcId != parsed.NpcId) OnDialogOpened();
                    _dialog = parsed;
                }
                else
                {
                    Fail("reading the dialog", new FormatException(error));
                    return;
                }
            }
        }

        // A giver's dialog has just come up (or another giver's replaced it): start it at the top, with nothing picked or refused.
        private static void OnDialogOpened()
        {
            _journalOpen = false;
            _armedAbandon = null;
            Picked.Clear();
            Refused.Clear();

            // Another giver's dialog while one is open: Open() puts the window back at its saved place and at the top of its body.
            if (DialogWin.IsOpen) DialogWin.Open();
        }

        // Closes whichever of the two is up, and tells VALtima when it was a giver's dialog. The registry's close for both windows.
        private static void CloseAll()
        {
            _journalOpen = false;
            _armedAbandon = null;

            if (_dialog != null)
            {
                _dialog = null;
                _dialogText = null;
                ValtimaQuestBridge.CloseDialog();
            }

            Picked.Clear();
            Refused.Clear();

            DialogWin.Close();
            JournalWin.Close();
        }

        // ---- the pause menu ------------------------------------------------------------------------------------------------------------

        // Plugin.cs registers this class by name, so it stays; it no longer does anything. One Esc closing one thing - the pause menu staying
        // shut on the press that closed a window - is rule 8b, and UI.VosWindows.MenuShowPatch does it for EVERY VikingOS window, these two
        // included. (It used to ask the Hall of Arms window too; that window's own rule 8b is the Hall's, through the same registry.)
        [HarmonyPatch(typeof(Menu), nameof(Menu.Show))]
        internal static class MenuShowPatch
        {
            private static bool Prefix()
            {
                return true;
            }
        }

        // ---- the wheel -----------------------------------------------------------------------------------------------------------------
        //
        // The windows' bodies scroll in the foundation's scroll view. The one list here that scrolls by itself is the journal's list of quests,
        // which is long by nature, and it is scrolled from the wheel the registry keeps for windows (VosWindows.Wheel): the game itself is told 0
        // while a modal window is open, so ZInput would say nothing. But if IMGUI does deliver a ScrollWheel event over the list, that notch is
        // taken from the event instead and marked used, and the registry's reading of the same notch is dropped - one notch must never scroll
        // twice (LayoutEditor's header says why the IMGUI event alone is not trusted).
        private static int _wheelFrame = -1;

        // `viewport` is the list's rect in the space the caller draws in; Event.mousePosition is in that space too. Returns how far to move the
        // scroll position.
        private static float TakeListWheel(Rect viewport)
        {
            Event e = Event.current;
            if (e == null) return 0f;

            if (e.type == EventType.ScrollWheel && viewport.Contains(e.mousePosition))
            {
                float eventStep = Mathf.Sign(e.delta.y) * GiltFrameTheme.S(54f);
                e.Use();
                _wheelFrame = Time.frameCount;
                return eventStep;
            }

            // Otherwise the real wheel, once a frame, on the pass that paints (the one pass with a settled mouse position).
            if (e.type != EventType.Repaint || _wheelFrame == Time.frameCount || !Cursor.visible) return 0f;

            float wheel = VosWindows.Wheel;
            if (Mathf.Approximately(wheel, 0f) || !viewport.Contains(e.mousePosition)) return 0f;

            _wheelFrame = Time.frameCount;
            return -Mathf.Sign(wheel) * GiltFrameTheme.S(54f);
        }

        // ---- drawing -------------------------------------------------------------------------------------------------------------------

        public static void Draw()
        {
            if (!Active)
            {
                // Whatever is left of a window goes with the claim (ClearState did this already; this is the belt to that brace).
                SafeSync();
                return;
            }

            try
            {
                SyncWindows();

                if (!WindowOpen) return;

                ConfigManager.ApplyTheme();
                EnsureStyles();

                // Esc and the pause-menu gate are the registry's (VosWindows.Tick), not read from here any more.
                if (_dialog != null && DialogWin.IsOpen)
                {
                    DrawDialog();
                    Drawn();
                }
                else if (JournalShown && JournalWin.IsOpen)
                {
                    DrawJournal();
                    Drawn();
                }

                // Everything that changes what exists waits until the window function has returned.
                while (Pending.Count > 0)
                {
                    Action a = Pending.Dequeue();
                    try
                    {
                        a();
                    }
                    catch (Exception ex)
                    {
                        Log.LogWarning($"quests: a window action failed (non-fatal). Reason: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                Fail("Draw", ex);
            }
        }

        private static void SafeSync()
        {
            try
            {
                SyncWindows();
            }
            catch (Exception)
            {
            }
        }

        // ---- styles --------------------------------------------------------------------------------------------------------------------
        //
        // Built from the theme's own, and rebuilt when the theme rebuilds (its style objects are replaced, never mutated, so a reference
        // compare is a sound cache key). RICH TEXT IS OFF on every style that draws a quest's words: a title or a line of dialog is somebody
        // else's text, and the theme's own styles would obey markup in it.
        private static GUIStyle _body, _bodyMuted, _quote, _line, _lineDone, _count, _tag, _tagReady, _tagLocked, _option, _hint, _entryTitle, _rowText, _rowBright;
        private static GUIStyle _themeMark;

        private static readonly Color Green = new Color(0.53f, 0.82f, 0.47f, 1f);
        private static readonly Color Red = new Color(0.88f, 0.45f, 0.42f, 1f);

        private static void EnsureStyles()
        {
            if (_body != null && ReferenceEquals(_themeMark, GiltFrameTheme.Button)) return;
            _themeMark = GiltFrameTheme.Button;

            _body = Plain(GiltFrameTheme.Key, GiltFrameTheme.Parchment, TextAnchor.UpperLeft, true);
            _bodyMuted = Plain(GiltFrameTheme.Key, GiltFrameTheme.Muted, TextAnchor.UpperLeft, true);
            _quote = Plain(GiltFrameTheme.Key, GiltFrameTheme.Muted, TextAnchor.UpperLeft, true);
            _quote.fontStyle = FontStyle.Italic;
            _line = Plain(GiltFrameTheme.Key, GiltFrameTheme.Parchment, TextAnchor.UpperLeft, true);
            _lineDone = Plain(GiltFrameTheme.Key, Green, TextAnchor.UpperLeft, true);
            _count = Plain(GiltFrameTheme.Key, GiltFrameTheme.Muted, TextAnchor.UpperRight, false);
            _tag = Plain(GiltFrameTheme.Key, GiltFrameTheme.Muted, TextAnchor.UpperRight, false);
            _tagReady = Plain(GiltFrameTheme.Key, GiltFrameTheme.Gold, TextAnchor.UpperRight, false);
            _tagReady.fontStyle = FontStyle.Bold;
            _tagLocked = Plain(GiltFrameTheme.Key, Red, TextAnchor.UpperRight, false);
            _option = Plain(GiltFrameTheme.Key, GiltFrameTheme.Parchment, TextAnchor.MiddleLeft, true);
            _hint = Plain(GiltFrameTheme.Key, GiltFrameTheme.Muted, TextAnchor.UpperCenter, true);

            // A line in a list is one line, cut at the edge of its row: a wrapped title in a row of fixed height would spill onto the next.
            _rowText = Plain(GiltFrameTheme.Key, GiltFrameTheme.Parchment, TextAnchor.MiddleLeft, false);
            _rowBright = Plain(GiltFrameTheme.Key, GiltFrameTheme.GoldBright, TextAnchor.MiddleLeft, false);

            // A quest's title is the admin's text, so it is drawn with the theme's heading look but not through its rich-text style.
            _entryTitle = Plain(GiltFrameTheme.SubTitle, GiltFrameTheme.Gold, TextAnchor.UpperLeft, true);
        }

        private static GUIStyle Plain(GUIStyle source, Color colour, TextAnchor anchor, bool wrap)
        {
            var s = new GUIStyle(source)
            {
                richText = false,
                wordWrap = wrap,
                alignment = anchor,
                clipping = wrap ? TextClipping.Overflow : TextClipping.Clip
            };
            s.normal.textColor = colour;
            return s;
        }

        // ---- a column of things drawn top to bottom, measured first -----------------------------------------------------------------------
        //
        // IMGUI wants to know the height of a scroll view's content before it draws any of it, and wrapped text has no height until it is
        // measured against its width. So each window lays itself out twice: once with Drawing off, which only adds up heights, and once with
        // it on. Explicit rectangles, not GUILayout, on purpose: the quest windows change shape between events (an entry accepted, a
        // reward picked) and GUILayout throws when the control count differs between its Layout and Repaint passes. The window's body takes
        // ONE layout rect of the measured height (GUILayoutUtility.GetRect), and the drawing pass starts at that rect's corner.
        private sealed class Flow
        {
            public float X, Y, Width;
            public bool Drawing;

            public Flow(float width, bool drawing, float x = 0f, float y = 0f)
            {
                Width = width;
                Drawing = drawing;
                X = x;
                Y = y;
            }

            public void Gap(float h) => Y += h;

            public float TextHeight(string text, GUIStyle style, float width)
            {
                return string.IsNullOrEmpty(text) ? 0f : Mathf.Ceil(style.CalcHeight(new GUIContent(text), width));
            }

            public float Text(string text, GUIStyle style, float indent = 0f)
            {
                if (string.IsNullOrEmpty(text)) return 0f;

                float w = Width - indent;
                float h = TextHeight(text, style, w);
                if (Drawing) GUI.Label(new Rect(X + indent, Y, w, h), text, style);
                Y += h;
                return h;
            }

            // A row with text on the left and a short label on the right (a title and its state, an objective and its count).
            public void Pair(string left, GUIStyle leftStyle, string right, GUIStyle rightStyle, float indent = 0f)
            {
                float rightW = string.IsNullOrEmpty(right) ? 0f : Mathf.Ceil(rightStyle.CalcSize(new GUIContent(right)).x) + GiltFrameTheme.S(8f);
                float leftW = Width - indent - rightW;
                float h = Mathf.Max(TextHeight(left, leftStyle, leftW), string.IsNullOrEmpty(right) ? 0f : Mathf.Ceil(rightStyle.CalcHeight(new GUIContent(right), rightW)));

                if (Drawing)
                {
                    if (!string.IsNullOrEmpty(left)) GUI.Label(new Rect(X + indent, Y, leftW, h), left, leftStyle);
                    if (!string.IsNullOrEmpty(right)) GUI.Label(new Rect(X + Width - rightW, Y, rightW, h), right, rightStyle);
                }
                Y += h;
            }

            // A button as wide as it was asked for (callers size it from its words), with the tooltip that floats at the cursor.
            public bool Button(string label, GUIStyle style, float width, float height, bool enabled = true, string tip = null)
            {
                bool clicked = false;
                if (Drawing)
                {
                    bool was = GUI.enabled;
                    GUI.enabled = was && enabled;
                    clicked = GUI.Button(new Rect(X, Y, width, height), new GUIContent(label, tip ?? string.Empty), style);
                    GUI.enabled = was;
                }
                return clicked;
            }

            public void Rule()
            {
                if (Drawing) GiltFrameTheme.DrawFill(new Rect(X, Y + GiltFrameTheme.S(4f), Width, 1f), GiltFrameTheme.Metal(0.30f));
                Y += GiltFrameTheme.S(9f);
            }
        }

        // The width a body's content may use: the body area inside the frame, less the gutter the scroll bar takes when the body is taller than
        // the window. From the window's own size, so the Layout pass (which cannot ask the layout for a width) and the Repaint pass agree.
        private static float ContentWidth(VosWindow window)
        {
            Rect body = GiltFrameTheme.Body(new Rect(0f, 0f, window.Rect.width, window.Rect.height));
            float gutter = Mathf.Max(GiltFrameTheme.S(18f), GUI.skin.verticalScrollbar.fixedWidth + 2f);
            return Mathf.Max(GiltFrameTheme.S(120f), body.width - gutter);
        }

        // A button as wide as its own words need (a German or Russian label is longer), never narrower than `least`.
        private static bool SizedButton(string text, string tip, GUIStyle style, float least)
        {
            var content = new GUIContent(text, tip);
            float width = Mathf.Max(least, style.CalcSize(content).x + 16f);
            return GUILayout.Button(content, style, GUILayout.Width(width));
        }

        // ---- the pieces both windows use ------------------------------------------------------------------------------------------------

        private static void DrawObjectives(Flow f, List<QuestObjective> objectives)
        {
            float dot = GiltFrameTheme.S(9f);
            float indent = dot + GiltFrameTheme.S(8f);

            foreach (QuestObjective o in objectives)
            {
                string label = o.Label.Length > 0 ? o.Label : o.Id;
                string count = QuestText.Count(o);
                GUIStyle style = o.Done ? _lineDone : _line;

                float countW = Mathf.Ceil(_count.CalcSize(new GUIContent(count)).x) + GiltFrameTheme.S(8f);
                float labelW = f.Width - indent - countW;
                float h = Mathf.Max(f.TextHeight(label, style, labelW), GiltFrameTheme.S(16f));

                if (f.Drawing)
                {
                    Rect dotRect = new Rect(f.X + 2f, f.Y + (GiltFrameTheme.S(16f) - dot) * 0.5f + 1f, dot, dot);
                    GiltFrameTheme.DrawDot(dotRect, o.Done ? Green : GiltFrameTheme.Metal(0.45f));
                    GUI.Label(new Rect(f.X + indent, f.Y, labelW, h), label, style);
                    GUI.Label(new Rect(f.X + f.Width - countW, f.Y, countW, h), count, _count);
                }
                f.Y += h;

                if (!o.IsRawCounter && o.Need > 1)
                {
                    float barH = Mathf.Max(3f, GiltFrameTheme.S(3f));
                    if (f.Drawing)
                    {
                        var bar = new Rect(f.X + indent, f.Y + 1f, f.Width - indent - countW, barH);
                        GiltFrameTheme.DrawFill(bar, new Color(0f, 0f, 0f, 0.45f));
                        GiltFrameTheme.DrawFill(new Rect(bar.x, bar.y, bar.width * o.Fraction, bar.height), o.Done ? Green : GiltFrameTheme.Metal(0.85f));
                    }
                    f.Y += barH + 3f;
                }
                else
                {
                    f.Y += 3f;
                }
            }
        }

        private static void DrawRewardLine(Flow f, List<QuestReward> rewards, bool skipChoose)
        {
            string line = QuestText.RewardsLine(rewards, skipChoose);
            if (line.Length == 0) return;

            f.Gap(GiltFrameTheme.S(4f));
            f.Text(QuestText.Say("vos_quest_reward_line", line), _bodyMuted);
        }

        // The progress of a quest as a coloured tag: "Ready to hand in", "Quest gone", or nothing.
        private static GUIStyle TagStyle(string state) => state == "ready" || state == "report" ? _tagReady : state == "locked" || state == "retired" ? _tagLocked : _tag;

        // ---- the giver's dialog --------------------------------------------------------------------------------------------------------

        private static readonly Action DialogHeaderCallback = DialogHeader;
        private static readonly Action DialogBodyCallback = DialogBody;

        private static Vector2 DialogSize()
        {
            return new Vector2(
                Mathf.Min(GiltFrameTheme.S(600f), Screen.width * 0.94f),
                Mathf.Min(GiltFrameTheme.S(560f), Screen.height * 0.9f));
        }

        private static void DrawDialog()
        {
            QuestDialog d = _dialog;
            if (d == null) return;

            // The NPC's name is the other mod's text, drawn through a rich-text style, hence Plain.
            string title = QuestText.Plain(d.NpcName.Length > 0 ? d.NpcName : VosText.L("vos_quest_title_quests")).ToUpperInvariant();

            // Close (the foundation's button, and Esc) is the way out, and it tells VALtima the dialog is done.
            if (DialogWin.Draw(title, DialogHeaderCallback, DialogBodyCallback, null)) CloseAll();
        }

        // The greeting stays put while the entries scroll under it.
        private static void DialogHeader()
        {
            QuestDialog d = _dialog;
            if (d == null || d.PlayerTitle.Length == 0) return;

            GUILayout.Label(VosText.L("vos_quest_greeting", d.PlayerTitle), _bodyMuted);
            GUILayout.Space(GiltFrameTheme.S(4f));
        }

        private static void DialogBody()
        {
            QuestDialog d = _dialog;
            if (d == null) return;

            float contentW = ContentWidth(DialogWin);
            float height = LayDialog(d, new Flow(contentW, false));

            Rect area = GUILayoutUtility.GetRect(contentW, Mathf.Max(1f, height));
            if (Event.current.type == EventType.Layout) return;   // the space is reserved; nothing is drawn or clicked in a layout pass

            LayDialog(d, new Flow(contentW, true, area.x, area.y));
        }

        // Lays the whole dialog out into a Flow. Returns its height. With Drawing on it also draws, and queues what a click should do.
        private static float LayDialog(QuestDialog d, Flow f)
        {
            float top = f.Y;

            if (d.Entries.Count == 0)
            {
                f.Gap(GiltFrameTheme.S(6f));
                f.Text(d.NothingText.Length > 0 ? d.NothingText : "...", _body);
                return f.Y - top;
            }

            for (int i = 0; i < d.Entries.Count; i++)
            {
                if (i > 0) f.Rule();
                LayEntry(d.Entries[i], f);
            }
            return f.Y + GiltFrameTheme.S(6f) - top;
        }

        private static void LayEntry(DialogEntry e, Flow f)
        {
            f.Gap(GiltFrameTheme.S(4f));
            string tag = e.State == "progress" ? QuestText.Say("vos_quest_tag_progress")
                : e.State == "report" ? QuestText.Say("vos_quest_ready_to_hand_in")
                : e.State == "locked" ? QuestText.Say("vos_quest_tag_locked") : "";
            f.Pair(e.Title, _entryTitle, tag, TagStyle(e.State));

            if (e.State == "locked")
            {
                f.Text(e.Reason, _bodyMuted);
                return;
            }

            if (e.State == "cooldown")
            {
                f.Text(QuestText.Say("vos_quest_cooldown", QuestText.Duration(e.TimeLeftS)), _bodyMuted);
                return;
            }

            f.Gap(GiltFrameTheme.S(2f));
            f.Text(e.Text, _body);

            if (e.Objectives.Count > 0)
            {
                f.Gap(GiltFrameTheme.S(6f));
                DrawObjectives(f, e.Objectives);
            }

            DrawRewardLine(f, e.Rewards, true);

            QuestReward chooser = e.Choice ? e.Chooser : null;
            int picked = 0;
            if (chooser != null && chooser.Options.Count > 0 && e.State != "progress")
            {
                picked = Math.Min(Picked.TryGetValue(e.QuestId, out int p) ? p : 0, chooser.Options.Count - 1);
                f.Gap(GiltFrameTheme.S(6f));
                f.Text(VosText.L("vos_quest_choose_reward"), _bodyMuted);
                for (int i = 0; i < chooser.Options.Count; i++)
                {
                    if (DrawOption(f, QuestText.Reward(chooser.Options[i]), picked == i))
                    {
                        int index = i;
                        string quest = e.QuestId;
                        Pending.Enqueue(() => Picked[quest] = index);
                    }
                }
            }

            if (e.Credit.Length > 0)
            {
                f.Gap(GiltFrameTheme.S(4f));
                f.Text(QuestText.Credit(e.Credit), _quote);
            }

            f.Gap(GiltFrameTheme.S(8f));
            float bh = GiltFrameTheme.S(34f);

            if (e.State == "offer")
            {
                string accept = VosText.L("vos_quest_accept");
                string decline = VosText.L("vos_quest_decline");
                float gap = GiltFrameTheme.S(10f);

                // As wide as the longer of the two words needs (a longer language), and never wider than half the row.
                float bw = Mathf.Max(GiltFrameTheme.S(150f), Mathf.Max(ButtonWidth(accept, GiltFrameTheme.Primary), ButtonWidth(decline, GiltFrameTheme.Button)));
                bw = Mathf.Min(bw, (f.Width - gap) * 0.5f);

                if (f.Button(accept, GiltFrameTheme.Primary, bw, bh, true, VosText.L("vos_quest_accept_tip")))
                {
                    string quest = e.QuestId;
                    Pending.Enqueue(() => ValtimaQuestBridge.Accept(quest));
                }

                float x = f.X;
                f.X += bw + gap;
                if (f.Button(decline, GiltFrameTheme.Button, bw, bh, true, VosText.L("vos_quest_decline_tip")))
                {
                    string quest = e.QuestId;
                    string line = e.Refuse;
                    Pending.Enqueue(() =>
                    {
                        if (line.Length > 0) Refused[quest] = line;
                        ValtimaQuestBridge.Decline(quest);
                    });
                }
                f.X = x;
                f.Y += bh;
            }
            else if (e.State == "report")
            {
                string complete = VosText.L("vos_quest_complete");
                float bw = Mathf.Min(Mathf.Max(GiltFrameTheme.S(150f), ButtonWidth(complete, GiltFrameTheme.Primary)), f.Width);

                // The server checks the hand-in; this only waits until the window itself can see every objective done.
                string tip = VosText.L(e.AllObjectivesDone ? "vos_quest_complete_tip" : "vos_quest_complete_wait_tip");
                if (f.Button(complete, GiltFrameTheme.Primary, bw, bh, e.AllObjectivesDone, tip))
                {
                    string quest = e.QuestId;
                    int choice = chooser != null ? picked : 0;
                    Pending.Enqueue(() => ValtimaQuestBridge.TurnIn(quest, choice));
                }
                f.Y += bh;
            }

            // What the giver says to a refusal, once the player has refused.
            if (Refused.TryGetValue(e.QuestId, out string refusal))
            {
                f.Gap(GiltFrameTheme.S(6f));
                f.Text("\"" + refusal + "\"", _quote);
            }
        }

        private static float ButtonWidth(string text, GUIStyle style)
        {
            return Mathf.Ceil(style.CalcSize(new GUIContent(text)).x) + 16f;
        }

        // A radio row: a dot, and the words. The whole row is the button.
        private static bool DrawOption(Flow f, string text, bool selected)
        {
            float dot = GiltFrameTheme.S(12f);
            float indent = dot + GiltFrameTheme.S(12f);
            float h = Mathf.Max(GiltFrameTheme.S(24f), Mathf.Ceil(_option.CalcHeight(new GUIContent(text), f.Width - indent)) + 6f);
            bool clicked = false;

            if (f.Drawing)
            {
                var row = new Rect(f.X, f.Y, f.Width, h);
                clicked = GUI.Button(row, new GUIContent(string.Empty, VosText.L("vos_quest_reward_pick_tip")), GiltFrameTheme.Row);
                if (selected) GiltFrameTheme.DrawSelection(row);

                var dotRect = new Rect(f.X + GiltFrameTheme.S(6f), f.Y + (h - dot) * 0.5f, dot, dot);
                GiltFrameTheme.DrawDot(dotRect, GiltFrameTheme.Muted);
                if (selected)
                {
                    float inset = dot * 0.28f;
                    GiltFrameTheme.DrawDot(new Rect(dotRect.x + inset, dotRect.y + inset, dot - inset * 2f, dot - inset * 2f), GiltFrameTheme.GoldBright);
                }

                GUI.Label(new Rect(f.X + indent + GiltFrameTheme.S(4f), f.Y, f.Width - indent - GiltFrameTheme.S(4f), h), text, _option);
            }

            f.Y += h + 2f;
            return clicked;
        }

        // ---- the journal ---------------------------------------------------------------------------------------------------------------

        private static readonly Action JournalHeaderCallback = JournalHeader;
        private static readonly Action JournalBodyCallback = JournalBody;
        private static readonly Action JournalButtonsCallback = JournalButtons;

        private static Vector2 JournalSize()
        {
            return new Vector2(
                Mathf.Min(GiltFrameTheme.S(780f), Screen.width * 0.95f),
                Mathf.Min(GiltFrameTheme.S(560f), Screen.height * 0.9f));
        }

        private static void DrawJournal()
        {
            string title = QuestText.Plain(VosText.L("vos_quest_title_journal")).ToUpperInvariant();

            // Pin and Abandon sit in the button row, left of Close; the tabs are the header; the list and the quest in the body.
            if (JournalWin.Draw(title, JournalHeaderCallback, JournalBodyCallback, null, JournalButtonsCallback, "vos_ui_close", JournalFooter())) CloseAll();
        }

        private static string PinHintText => VosText.L("vos_quest_pin_hint");

        // The list takes a third of the width, and never less than 210.
        private static float JournalListWidth(float contentW) => Mathf.Max(GiltFrameTheme.S(210f), contentW * 0.33f);

        // The tabs stay where they are while the list and the quest scroll under them.
        private static void JournalHeader()
        {
            QuestJournal j = _journal;
            if (j == null) return;

            float tabH = GiltFrameTheme.S(28f);
            float listW = JournalListWidth(ContentWidth(JournalWin));
            float half = Mathf.Floor((listW - 4f) * 0.5f);

            string activeLabel = QuestText.Say("vos_quest_tab_active", j.Active.Count + (j.MaxActive > 0 ? "/" + j.MaxActive : ""));
            string doneLabel = QuestText.Say("vos_quest_tab_finished", j.Done.Count);
            var active = new GUIContent(activeLabel, VosText.L("vos_quest_tab_active_tip"));
            var done = new GUIContent(doneLabel, VosText.L("vos_quest_tab_finished_tip"));

            GUIStyle activeStyle = _showFinished ? GiltFrameTheme.Button : GiltFrameTheme.Primary;
            GUIStyle doneStyle = _showFinished ? GiltFrameTheme.Primary : GiltFrameTheme.Button;

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(active, activeStyle, GUILayout.Width(Mathf.Max(half, activeStyle.CalcSize(active).x + 16f)), GUILayout.Height(tabH)) && _showFinished)
            {
                Pending.Enqueue(() => { _showFinished = false; _journalListScroll = Vector2.zero; });
            }

            GUILayout.Space(4f);

            if (GUILayout.Button(done, doneStyle, GUILayout.Width(Mathf.Max(half, doneStyle.CalcSize(done).x + 16f)), GUILayout.Height(tabH)) && !_showFinished)
            {
                Pending.Enqueue(() => { _showFinished = true; _journalListScroll = Vector2.zero; });
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(GiltFrameTheme.S(6f));
        }

        // The list on the left (its own scroll: it is long by nature) and the chosen quest on the right (flowing, so the body scrolls).
        private static void JournalBody()
        {
            QuestJournal j = _journal;
            if (j == null) return;

            float contentW = ContentWidth(JournalWin);
            float gap = GiltFrameTheme.S(12f);
            float listW = JournalListWidth(contentW);
            float rightW = Mathf.Max(GiltFrameTheme.S(100f), contentW - listW - gap);

            // What it takes to show the list under the tabs and above the button row at the window's design size, so the body does not
            // scroll for the sake of a few pixels. A shorter window gets a shorter list.
            float hintH = _showFinished ? 0f : Mathf.Ceil(_hint.CalcHeight(new GUIContent(PinHintText), listW)) + GiltFrameTheme.S(6f);
            Rect bodyBox = GiltFrameTheme.Body(new Rect(0f, 0f, JournalWin.Rect.width, JournalWin.Rect.height));
            float listH = Mathf.Max(GiltFrameTheme.S(160f), bodyBox.height - GiltFrameTheme.S(90f) - hintH);

            JournalQuest q = j.Find(SelectedId(j));
            float detailH = q == null ? GiltFrameTheme.S(70f) : LayJournalQuest(q, j, new Flow(rightW, false));

            float total = Mathf.Max(listH + hintH, detailH);
            Rect area = GUILayoutUtility.GetRect(contentW, Mathf.Max(1f, total));
            if (Event.current.type == EventType.Layout) return;   // the space is reserved; nothing is drawn or clicked in a layout pass

            DrawJournalList(j, new Rect(area.x, area.y, listW, listH), hintH);
            GiltFrameTheme.DrawFill(new Rect(area.x + listW + gap * 0.5f, area.y, 1f, total), GiltFrameTheme.Metal(0.30f));
            DrawJournalDetail(j, q, new Rect(area.x + listW + gap, area.y, rightW, total));
        }

        private static void DrawJournalList(QuestJournal j, Rect viewport, float hintH)
        {
            GiltFrameTheme.DrawInset(viewport);

            float rowH = GiltFrameTheme.S(30f);
            int rows = _showFinished ? j.Done.Count : j.Active.Count;
            float contentH = Mathf.Max(rows * rowH, viewport.height - 4f);
            var content = new Rect(0f, 0f, viewport.width - GiltFrameTheme.S(18f), contentH);

            _journalListScroll.y += TakeListWheel(viewport);
            _journalListScroll.y = Mathf.Clamp(_journalListScroll.y, 0f, Mathf.Max(0f, content.height - viewport.height));

            _journalListScroll = GUI.BeginScrollView(viewport, _journalListScroll, content);

            if (rows == 0)
            {
                GUI.Label(new Rect(6f, 6f, content.width - 12f, GiltFrameTheme.S(60f)), _showFinished ? VosText.L("vos_quest_none_finished") : VosText.L("vos_quest_none_active"), _bodyMuted);
            }
            else if (_showFinished)
            {
                for (int i = 0; i < j.Done.Count; i++)
                {
                    DoneQuest q = j.Done[i];
                    var row = new Rect(0f, i * rowH, content.width, rowH);
                    GUI.Label(new Rect(row.x + 8f, row.y, row.width - 16f, row.height), q.Times > 1 ? QuestText.Say("vos_quest_done_times", q.Title, q.Times) : q.Title, _rowText);
                }
            }
            else
            {
                string selected = SelectedId(j);
                float box = GiltFrameTheme.S(14f);

                for (int i = 0; i < j.Active.Count; i++)
                {
                    JournalQuest q = j.Active[i];
                    var row = new Rect(0f, i * rowH, content.width, rowH);
                    bool isSelected = q.Id == selected;
                    bool canPin = !q.IsRetired;
                    bool pinned = canPin && QuestPins.IsPinned(q.Id);

                    // The tick's own button comes FIRST. IMGUI hands a press to the first control under the pointer in code order, and the
                    // row's button spans the tick, so drawn the other way round it would take every click that was meant for the box. (The row
                    // has no tooltip of its own, so the one the tick carries is the one that shows over it.)
                    var tickTip = new GUIContent(string.Empty, VosText.L(pinned ? "vos_quest_tick_unpin_tip" : "vos_quest_tick_pin_tip"));
                    if (canPin && GUI.Button(new Rect(row.x, row.y, GiltFrameTheme.S(32f), row.height), tickTip, GUIStyle.none))
                    {
                        string pin = q.Id;
                        Pending.Enqueue(() => TogglePin(pin));
                    }

                    if (GUI.Button(row, GUIContent.none, GiltFrameTheme.Row))
                    {
                        string id = q.Id;
                        Pending.Enqueue(() => { _selected = id; _armedAbandon = null; });
                    }
                    if (isSelected) GiltFrameTheme.DrawSelection(row);

                    if (canPin) DrawCheckbox(new Rect(row.x + GiltFrameTheme.S(9f), row.y + (row.height - box) * 0.5f, box, box), pinned);

                    string mark = q.IsReady ? QuestText.Say("vos_quest_mark_ready") : q.IsRetired ? QuestText.Say("vos_quest_mark_gone") : "";
                    float markW = mark.Length > 0 ? Mathf.Ceil(_tag.CalcSize(new GUIContent(mark)).x) + 8f : 0f;
                    float textX = row.x + GiltFrameTheme.S(32f);

                    GUI.Label(new Rect(textX, row.y, row.width - (textX - row.x) - markW - 6f, row.height), q.Title, isSelected ? _rowBright : _rowText);
                    if (mark.Length > 0) GUI.Label(new Rect(row.xMax - markW - 4f, row.y + 5f, markW, row.height - 5f), mark, TagStyle(q.State));
                }
            }

            GUI.EndScrollView();

            // What the ticks are for, said once under the list, where the eye goes after it has seen them.
            if (!_showFinished) GUI.Label(new Rect(viewport.x, viewport.yMax + GiltFrameTheme.S(4f), viewport.width, hintH - GiltFrameTheme.S(4f)), PinHintText, _hint);
        }

        // A box that is gold-filled when ticked. Drawn from the theme's own primitives, not a glyph: a font that lacks a tick mark would draw
        // nothing, and this is the control the whole pinning feature hangs from.
        private static void DrawCheckbox(Rect r, bool on)
        {
            GiltFrameTheme.DrawFill(r, new Color(0f, 0f, 0f, 0.55f));
            GiltFrameTheme.DrawOutline(r, GiltFrameTheme.Metal(on ? 1f : 0.65f), 1f);
            if (!on) return;

            float inset = Mathf.Max(3f, r.width * 0.24f);
            GiltFrameTheme.DrawFill(new Rect(r.x + inset, r.y + inset, r.width - inset * 2f, r.height - inset * 2f), GiltFrameTheme.GoldBright);
        }

        // Pins the quest, or unpins it. Run after the window function has returned, like every other action a click starts.
        private static void TogglePin(string questId)
        {
            QuestPins.Toggle(questId);
            _blocksDirty = true;
        }

        // The footer: the keys that shut the journal - VikingOS's own, VALtima's if it is a different one, and Esc - then how to move it. The
        // keys are the player's settings, so the line is composed here, in the player's language, and handed to the window as the text itself
        // (VosText.L gives back a key it does not know as it is). Rebuilt only when the language or a key changes.
        private static string _footerText, _footerFor;

        private static string JournalFooter()
        {
            string ours = ConfigManager.questJournalKey != null ? ConfigManager.questJournalKey.Value.ToString() : null;
            string theirs = ValtimaQuestBridge.JournalKeyText();
            string stamp = VosText.Language + "|" + ours + "|" + theirs;

            if (_footerText == null || stamp != _footerFor)
            {
                _footerFor = stamp;
                _footerText = VosText.L("vos_quest_journal_footer", JournalKeysText(ours, theirs));
            }
            return _footerText;
        }

        // "J, L or Esc" - the keys that shut the journal.
        private static string JournalKeysText(string ours, string theirs)
        {
            var keys = new List<string>(3);
            if (!string.IsNullOrEmpty(ours) && ours != "Not set") keys.Add(ours);
            if (!string.IsNullOrEmpty(theirs) && theirs != "Not set" && !keys.Contains(theirs)) keys.Add(theirs);
            keys.Add("Esc");

            return keys.Count == 1 ? keys[0] : VosText.L("vos_quest_keys_or", string.Join(", ", keys.GetRange(0, keys.Count - 1)), keys[keys.Count - 1]);
        }

        // The quest the right-hand pane shows: the one chosen, else the first.
        private static string SelectedId(QuestJournal j)
        {
            if (j.Find(_selected) != null) return _selected;
            return j.Active.Count > 0 ? j.Active[0].Id : null;
        }

        private static Vector2 _journalListScroll;

        private static void DrawJournalDetail(QuestJournal j, JournalQuest q, Rect area)
        {
            if (q == null)
            {
                GUI.Label(new Rect(area.x, area.y + GiltFrameTheme.S(8f), area.width, GiltFrameTheme.S(60f)),
                    j.Active.Count == 0 ? VosText.L("vos_quest_find_work") : VosText.L("vos_quest_pick"), _bodyMuted);
                return;
            }

            LayJournalQuest(q, j, new Flow(area.width, true, area.x, area.y));
        }

        // Pin / Unpin and Abandon for the quest on the right: the journal's own buttons, left of Close.
        private static void JournalButtons()
        {
            QuestJournal j = _journal;
            if (j == null) return;

            JournalQuest q = j.Find(SelectedId(j));
            if (q == null) return;

            string id = q.Id;
            float least = GiltFrameTheme.S(130f);

            if (!q.IsRetired)
            {
                bool pinned = QuestPins.IsPinned(id);
                if (SizedButton(pinned ? VosText.L("vos_quest_unpin") : VosText.L("vos_quest_pin"),
                        pinned ? VosText.L("vos_quest_unpin_tip") : VosText.L("vos_quest_pin_tip"),
                        pinned ? GiltFrameTheme.Primary : GiltFrameTheme.Button, least))
                {
                    Pending.Enqueue(() => TogglePin(id));
                }

                GUILayout.Space(GiltFrameTheme.S(6f));
            }

            bool armed = _armedAbandon == id;
            if (SizedButton(armed ? VosText.L("vos_quest_abandon_again") : VosText.L("vos_quest_abandon"),
                    armed ? VosText.L("vos_quest_abandon_again_tip") : VosText.L("vos_quest_abandon_tip"),
                    armed ? GiltFrameTheme.Primary : GiltFrameTheme.Button, least))
            {
                Pending.Enqueue(() =>
                {
                    if (_armedAbandon == id)
                    {
                        _armedAbandon = null;
                        ValtimaQuestBridge.Abandon(id);
                    }
                    else
                    {
                        _armedAbandon = id;
                    }
                });
            }
        }

        private static float LayJournalQuest(JournalQuest q, QuestJournal j, Flow f)
        {
            float top = f.Y;

            f.Gap(GiltFrameTheme.S(2f));
            string tag = q.IsReady ? QuestText.Say("vos_quest_ready_to_hand_in")
                : q.IsRetired ? QuestText.Say("vos_quest_tag_gone")
                : QuestPins.IsPinned(q.Id) ? QuestText.Say("vos_quest_tag_pinned") : "";
            f.Pair(q.Title, _entryTitle, tag, TagStyle(q.State == "active" ? "" : q.State));

            if (q.GiverName.Length > 0)
            {
                f.Gap(GiltFrameTheme.S(2f));
                f.Text(q.GiverTown.Length > 0 ? QuestText.Say("vos_quest_given_by_town", q.GiverName, q.GiverTown) : QuestText.Say("vos_quest_given_by", q.GiverName), _bodyMuted);
            }

            if (q.TurnInName.Length > 0)
            {
                f.Text(q.TurnInHint.Length > 0 ? QuestText.Say("vos_quest_hand_in_to_hint", q.TurnInName, q.TurnInHint) : QuestText.Say("vos_quest_hand_in_to", q.TurnInName), _bodyMuted);
            }

            if (q.Text.Length > 0)
            {
                f.Gap(GiltFrameTheme.S(6f));
                f.Text(q.Text, _body);
            }

            if (q.Objectives.Count > 0)
            {
                f.Gap(GiltFrameTheme.S(8f));
                DrawObjectives(f, q.Objectives);
            }

            DrawRewardLine(f, q.Rewards, false);

            if (q.TimeLeftS >= 0)
            {
                f.Gap(GiltFrameTheme.S(4f));
                f.Text(QuestText.Say("vos_quest_time_left", QuestText.Duration(q.TimeLeftS)), _bodyMuted);
            }

            if (q.Credit.Length > 0)
            {
                f.Gap(GiltFrameTheme.S(4f));
                f.Text(QuestText.Credit(q.Credit), _quote);
            }

            return f.Y + GiltFrameTheme.S(6f) - top;
        }
    }
}
