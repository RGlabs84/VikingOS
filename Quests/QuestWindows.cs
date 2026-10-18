using System;
using System.Collections.Generic;
using BarrkUI.Configuration;
using BepInEx.Configuration;
using BarrkUI.Skin;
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
    // INPUT. An open dialog or journal is modal, as VALtima's own are: it frees the cursor and holds the game's input through SharedUI.UIFocus
    // (raised from Update, not OnGUI - see UIFocus gotcha 3 for the frame this saves). Esc closes it from OnGUI, where the key event lives,
    // and Menu.Show is held off for the frame so the same press does not also open the pause menu (the Menu's own Esc test reads the chat
    // INPUT's focus, not the Chat.HasFocus the claim raises, so the claim alone would not stop it).
    internal static class QuestWindows
    {
        public const string WindowId = "VikingOS_QuestWindows";

        private static readonly BepInEx.Logging.ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.Quests");

        private const float ReadInterval = 0.4f;
        private const float ClaimRetrySeconds = 2f;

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
        private static int _closedFrame = -10;
        private static bool _hooked;

        private static readonly Dictionary<string, int> Picked = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> Refused = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Queue<Action> Pending = new Queue<Action>();

        // ---- what the rest of the mod asks ----------------------------------------------------------------------------------------------

        // VikingOS holds the quest UI and is drawing it.
        public static bool Active => _claimed && !_failed;

        // The journal is open AND there is something to draw in it. A journal that is "open" with no document read would hold the cursor and
        // the game's input with nothing on screen to explain why, so the two are never allowed to differ.
        private static bool JournalShown => _journalOpen && _journal != null;

        public static bool WindowOpen => Active && (_dialog != null || JournalShown);

        private static readonly List<TrackerBlock> NoBlocks = new List<TrackerBlock>();
        private static List<TrackerBlock> _blocks = NoBlocks;
        private static int _blocksMore;
        private static bool _blocksDirty = true;

        // The quests the player has pinned to the screen, as blocks for the HUD panel. Empty unless VikingOS is drawing the quest windows: with
        // VALtima's own in charge, its tracker is the one on screen and a second would double it. Rebuilt when the journal or the pins change,
        // not on each of the several OnGUI passes a frame makes.
        public static List<TrackerBlock> PinnedBlocks
        {
            get
            {
                if (!Active || _journal == null) return NoBlocks;
                if (_blocksDirty)
                {
                    _blocks = QuestTracker.Build(_journal, QuestPins.IsPinned, out _blocksMore);
                    _blocksDirty = false;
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
                return _dialog != null ? DialogFrame.Rect : JournalFrame.Rect;
            }
        }

        // The pause menu is held off while a window is open, and for the frame after one closed on Esc.
        public static bool SwallowsMenu => Active && (WindowOpen || Time.frameCount - _closedFrame <= 1);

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
                ValtimaQuestBridge.Poll();
                HookEvents();

                bool want = !_failed && ConfigManager.questWindows != null && ConfigManager.questWindows.Value
                            && ValtimaQuestBridge.Bound && ValtimaMode.Active;

                if (want && !_claimed) TryClaim();
                else if (!want && _claimed) Unclaim("no longer wanted");

                if (!_claimed) return;

                Player me = Player.m_localPlayer;
                if (me == null || me.IsDead())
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
                WheelScroll();
            }
            catch (Exception ex)
            {
                Fail("Tick", ex);
            }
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

        // The claim on the game's cursor and input, raised from Update (UIFocus gotcha 3).
        public static void PumpInputClaim()
        {
            bool up = false;
            try
            {
                up = WindowOpen && Player.m_localPlayer != null;
            }
            catch (Exception)
            {
                up = false;
            }

            UIFocus.SetWantsCursor(WindowId, up);
            UIFocus.SetBlocksGameInput(WindowId, up);
        }

        // Called when a world ends: nothing that belonged to the old session may stand.
        public static void ResetSession()
        {
            try
            {
                if (_claimed) Unclaim("the world ended");
                ClearState();
                UIFocus.SetWantsCursor(WindowId, false);
                UIFocus.SetBlocksGameInput(WindowId, false);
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
            DialogFrame.Reset();
            JournalFrame.Reset();
            _dialogScroll = _journalListScroll = _journalDetailScroll = Vector2.zero;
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
                UIFocus.SetWantsCursor(WindowId, false);
                UIFocus.SetBlocksGameInput(WindowId, false);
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
                // Closed from VALtima's side (or by our own CloseAll, which has already done this).
                _closedFrame = Time.frameCount;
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
                Tell("No quest journal yet - the world may have quests switched off.");
                return;
            }

            _journalOpen = true;
            _armedAbandon = null;
            _journalDetailScroll = Vector2.zero;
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
                    if (wasOpen) _closedFrame = Time.frameCount;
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
            _dialogScroll = Vector2.zero;
            Picked.Clear();
            Refused.Clear();
        }

        private static void CloseAll()
        {
            if (_journalOpen || _dialog != null) _closedFrame = Time.frameCount;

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
        }

        // ---- the pause menu ------------------------------------------------------------------------------------------------------------

        [HarmonyPatch(typeof(Menu), nameof(Menu.Show))]
        internal static class MenuShowPatch
        {
            private static bool Prefix()
            {
                try
                {
                    // The Hall of Arms window (P) closes on Esc the same way, and shares this patch rather than adding a second one.
                    return !SwallowsMenu && !HallOfArms.HallOfArmsWindow.SwallowsMenu;
                }
                catch (Exception)
                {
                    return true;
                }
            }
        }

        // ---- the wheel -----------------------------------------------------------------------------------------------------------------
        //
        // Scrolled through ZInput, which is the one reading of the wheel known to reach the game here (LayoutEditor's header says why the
        // IMGUI ScrollWheel event is not trusted). But if IMGUI does deliver a ScrollWheel event over a scroll view, that notch is taken from
        // the event instead and marked used, and the ZInput reading of the same notch is dropped - one notch must never scroll twice.
        private static float _wheel;

        private static void WheelScroll()
        {
            _wheel = WindowOpen ? ZInput.GetMouseScrollWheel() : 0f;
        }

        // `inside` is the scroll view's rect in the window's own space (where Event.mousePosition is, inside a GUI.Window), and
        // `windowRect` places that on the screen (where Input.mousePosition is). Returns how far to move the scroll position.
        private static float TakeWheel(Rect inside, Rect windowRect)
        {
            Event e = Event.current;
            if (e != null && e.type == EventType.ScrollWheel && inside.Contains(e.mousePosition))
            {
                float eventStep = Mathf.Sign(e.delta.y) * GiltFrameTheme.S(54f);
                e.Use();
                _wheel = 0f;
                return eventStep;
            }

            if (Mathf.Approximately(_wheel, 0f) || !Cursor.visible) return 0f;
            if (!WindowToScreen(windowRect, inside).Contains(GuiMouse())) return 0f;

            float step = -Mathf.Sign(_wheel) * GiltFrameTheme.S(54f);
            _wheel = 0f;
            return step;
        }

        private static Vector2 GuiMouse()
        {
            Vector3 m = Input.mousePosition;
            return new Vector2(m.x, Screen.height - m.y);
        }

        // ---- drawing -------------------------------------------------------------------------------------------------------------------

        public static void Draw()
        {
            if (!Active)
            {
                DialogFrame.Hide();
                JournalFrame.Hide();
                return;
            }

            try
            {
                if (!WindowOpen)
                {
                    DialogFrame.Hide();
                    JournalFrame.Hide();
                    return;
                }

                ConfigManager.ApplyTheme();
                EnsureStyles();

                // Esc, from here: the key event is IMGUI's, and a press that closes the window must not also reach the pause menu
                // (SwallowsMenu covers the Update that already ran this frame).
                Event e = Event.current;
                if (e != null && e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
                {
                    CloseAll();
                    e.Use();
                    return;
                }

                if (_dialog != null)
                {
                    JournalFrame.Hide();
                    DrawDialog();
                    Drawn();
                }
                else if (JournalShown)
                {
                    DialogFrame.Hide();
                    DrawJournal();
                    Drawn();
                }
                else
                {
                    DialogFrame.Hide();
                    JournalFrame.Hide();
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

        // ---- styles --------------------------------------------------------------------------------------------------------------------
        //
        // Built from the theme's own, and rebuilt when the theme rebuilds (its style objects are replaced, never mutated, so a reference
        // compare is a sound cache key). RICH TEXT IS OFF on every style that draws a quest's words: a title or a line of dialog is somebody
        // else's text, and the theme's own styles would obey markup in it.
        private static GUIStyle _body, _bodyMuted, _quote, _line, _lineDone, _count, _tag, _tagReady, _tagLocked, _option, _small, _hint, _entryTitle, _rowText, _rowBright;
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
            _small = Plain(GiltFrameTheme.Key, GiltFrameTheme.Muted, TextAnchor.MiddleCenter, false);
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

        // ---- the windows' frame: placement and dragging ------------------------------------------------------------------------------------

        // Each window keeps its own rect, placed from the config's centre fractions while nothing is being dragged and written back when a
        // drag ends. The config is the truth between drags, so a layout preset that moves the window moves it on the next frame.
        private sealed class WindowFrame
        {
            public Rect Rect;
            private bool _shown;
            private bool _wasDown;
            private Vector2 _downAt;

            public void Reset()
            {
                Rect = default;
                _shown = false;
                _wasDown = false;
            }

            public void Hide()
            {
                _shown = false;
                _wasDown = false;
            }

            public void Layout(Vector2 size, ConfigEntry<float> cx, ConfigEntry<float> cy)
            {
                bool down = Input.GetMouseButton(0);

                if (_shown && _wasDown && !down && Vector2.Distance(Rect.position, _downAt) > 0.5f)
                {
                    // A drag ended: remember where the middle of the window is, as a fraction.
                    cx.Value = Mathf.Clamp01(Rect.center.x / Mathf.Max(1f, Screen.width));
                    cy.Value = Mathf.Clamp01(Rect.center.y / Mathf.Max(1f, Screen.height));
                }

                if (down && !_wasDown) _downAt = Rect.position;
                _wasDown = down && _shown;

                Rect.width = size.x;
                Rect.height = size.y;

                if (!down || !_shown)
                {
                    Rect.x = Mathf.Clamp01(cx.Value) * Screen.width - size.x * 0.5f;
                    Rect.y = Mathf.Clamp01(cy.Value) * Screen.height - size.y * 0.5f;
                }

                // A minimised screen reports 0, and Clamp with min > max alternates rather than settling (the TradeWindow's note).
                if (Screen.width >= 1 && Screen.height >= 1)
                {
                    float margin = GiltFrameTheme.S(28f);
                    Rect.x = Mathf.Clamp(Rect.x, -Rect.width + margin, Mathf.Max(-Rect.width + margin, Screen.width - margin));
                    Rect.y = Mathf.Clamp(Rect.y, 0f, Mathf.Max(0f, Screen.height - margin));
                }

                _shown = true;
            }
        }

        private static readonly WindowFrame DialogFrame = new WindowFrame();
        private static readonly WindowFrame JournalFrame = new WindowFrame();
        private static readonly int DialogWindowId = "VikingOS_QuestDialog".GetStableHashCode();
        private static readonly int JournalWindowId = "VikingOS_QuestJournal".GetStableHashCode();

        private static Vector2 _dialogScroll, _journalListScroll, _journalDetailScroll;

        // ---- a column of things drawn top to bottom, measured first -----------------------------------------------------------------------
        //
        // IMGUI wants to know the height of a scroll view's content before it draws any of it, and wrapped text has no height until it is
        // measured against its width. So each window lays itself out twice: once with Drawing off, which only adds up heights, and once with
        // it on. Explicit rectangles, not GUILayout, on purpose: the quest windows change shape between events (an entry accepted, a
        // reward picked) and GUILayout throws when the control count differs between its Layout and Repaint passes.
        private sealed class Flow
        {
            public float X, Y, Width;
            public bool Drawing;

            public Flow(float width, bool drawing)
            {
                Width = width;
                Drawing = drawing;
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

            public bool Button(string label, GUIStyle style, float width, float height, bool enabled = true)
            {
                bool clicked = false;
                if (Drawing)
                {
                    bool was = GUI.enabled;
                    GUI.enabled = was && enabled;
                    clicked = GUI.Button(new Rect(X, Y, width, height), label, style);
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
            f.Text("Reward: " + line, _bodyMuted);
        }

        // The progress of a quest as a coloured tag: "Ready to hand in", "Quest gone", or nothing.
        private static GUIStyle TagStyle(string state) => state == "ready" || state == "report" ? _tagReady : state == "locked" || state == "retired" ? _tagLocked : _tag;

        // ---- the giver's dialog --------------------------------------------------------------------------------------------------------

        private static void DrawDialog()
        {
            Vector2 size = new Vector2(
                Mathf.Min(GiltFrameTheme.S(600f), Screen.width * 0.94f),
                Mathf.Min(GiltFrameTheme.S(560f), Screen.height * 0.9f));

            DialogFrame.Layout(size, ConfigManager.questDialogX, ConfigManager.questDialogY);
            DialogFrame.Rect = GUI.Window(DialogWindowId, DialogFrame.Rect, DialogWindow, GUIContent.none, GUIStyle.none);
        }

        private static void DialogWindow(int id)
        {
            QuestDialog d = _dialog;
            if (d == null) return;

            var win = new Rect(0f, 0f, DialogFrame.Rect.width, DialogFrame.Rect.height);
            DrawChrome(win, d.NpcName.Length > 0 ? d.NpcName : "Quests");

            Rect body = GiltFrameTheme.Body(win);
            float buttonH = GiltFrameTheme.S(32f);
            float gap = GiltFrameTheme.S(8f);
            float top = body.y;

            if (d.PlayerTitle.Length > 0)
            {
                string greeting = "Well met, " + d.PlayerTitle + ".";
                float gh = _bodyMuted.CalcHeight(new GUIContent(greeting), body.width);
                GUI.Label(new Rect(body.x, top, body.width, gh), greeting, _bodyMuted);
                top += gh + gap * 0.5f;
            }

            var viewport = new Rect(body.x, top, body.width, Mathf.Max(GiltFrameTheme.S(60f), body.yMax - buttonH - gap - top));
            float contentW = viewport.width - GiltFrameTheme.S(18f);

            float height = LayDialog(d, new Flow(contentW, false));
            var content = new Rect(0f, 0f, contentW, Mathf.Max(height, viewport.height - 1f));

            _dialogScroll.y += TakeWheel(viewport, DialogFrame.Rect);
            _dialogScroll.y = Mathf.Clamp(_dialogScroll.y, 0f, Mathf.Max(0f, content.height - viewport.height));

            _dialogScroll = GUI.BeginScrollView(viewport, _dialogScroll, content);
            LayDialog(d, new Flow(contentW, true));
            GUI.EndScrollView();

            float closeW = GiltFrameTheme.S(140f);
            if (GUI.Button(new Rect(body.xMax - closeW, body.yMax - buttonH, closeW, buttonH), "Close", GiltFrameTheme.Button))
            {
                Pending.Enqueue(CloseAll);
            }

            GUI.Label(new Rect(body.x, body.yMax - buttonH, body.width - closeW - gap, buttonH), "Esc closes.", _small);

            GUI.DragWindow(new Rect(0f, 0f, win.width, GiltFrameTheme.Band + GiltFrameTheme.TitleHeight));
        }

        // Lays the whole dialog out into a Flow. Returns its height. With Drawing on it also draws, and queues what a click should do.
        private static float LayDialog(QuestDialog d, Flow f)
        {
            if (d.Entries.Count == 0)
            {
                f.Gap(GiltFrameTheme.S(6f));
                f.Text(d.NothingText.Length > 0 ? d.NothingText : "...", _body);
                return f.Y;
            }

            for (int i = 0; i < d.Entries.Count; i++)
            {
                if (i > 0) f.Rule();
                LayEntry(d.Entries[i], f);
            }
            return f.Y + GiltFrameTheme.S(6f);
        }

        private static void LayEntry(DialogEntry e, Flow f)
        {
            f.Gap(GiltFrameTheme.S(4f));
            string tag = e.State == "progress" ? "In progress" : e.State == "report" ? "Ready to hand in" : e.State == "locked" ? "Locked" : "";
            f.Pair(e.Title, _entryTitle, tag, TagStyle(e.State));

            if (e.State == "locked")
            {
                f.Text(e.Reason, _bodyMuted);
                return;
            }

            if (e.State == "cooldown")
            {
                f.Text("Available again in " + QuestText.Duration(e.TimeLeftS) + ".", _bodyMuted);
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
                f.Text("Choose your reward:", _bodyMuted);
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
            float bw = Mathf.Min(GiltFrameTheme.S(150f), (f.Width - GiltFrameTheme.S(10f)) * 0.5f);

            if (e.State == "offer")
            {
                if (f.Button("Accept", GiltFrameTheme.Primary, bw, bh))
                {
                    string quest = e.QuestId;
                    Pending.Enqueue(() => ValtimaQuestBridge.Accept(quest));
                }

                float x = f.X;
                f.X += bw + GiltFrameTheme.S(10f);
                if (f.Button("Decline", GiltFrameTheme.Button, bw, bh))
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
                // The server checks the hand-in; this only waits until the window itself can see every objective done.
                if (f.Button("Complete", GiltFrameTheme.Primary, bw, bh, e.AllObjectivesDone))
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
                clicked = GUI.Button(row, GUIContent.none, GiltFrameTheme.Row);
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

        private static void DrawJournal()
        {
            Vector2 size = new Vector2(
                Mathf.Min(GiltFrameTheme.S(780f), Screen.width * 0.95f),
                Mathf.Min(GiltFrameTheme.S(560f), Screen.height * 0.9f));

            JournalFrame.Layout(size, ConfigManager.questJournalX, ConfigManager.questJournalY);
            JournalFrame.Rect = GUI.Window(JournalWindowId, JournalFrame.Rect, JournalWindow, GUIContent.none, GUIStyle.none);
        }

        private static void JournalWindow(int id)
        {
            QuestJournal j = _journal;
            if (j == null) return;

            var win = new Rect(0f, 0f, JournalFrame.Rect.width, JournalFrame.Rect.height);
            DrawChrome(win, "Journal");

            Rect body = GiltFrameTheme.Body(win);
            float gap = GiltFrameTheme.S(12f);
            float listW = Mathf.Max(GiltFrameTheme.S(210f), body.width * 0.33f);

            var left = new Rect(body.x, body.y, listW, body.height);
            var right = new Rect(body.x + listW + gap, body.y, body.width - listW - gap, body.height);

            GiltFrameTheme.DrawFill(new Rect(left.xMax + gap * 0.5f, body.y, 1f, body.height), GiltFrameTheme.Metal(0.30f));

            DrawJournalList(j, left);
            DrawJournalDetail(j, right);

            GiltFrameTheme.DrawShadowed(GiltFrameTheme.FooterLine(win), JournalKeysText() + " closes.", GiltFrameTheme.Footer);

            GUI.DragWindow(new Rect(0f, 0f, win.width, GiltFrameTheme.Band + GiltFrameTheme.TitleHeight));
        }

        private const string PinHint = "Tick a quest to pin it to your screen.";

        private static void DrawJournalList(QuestJournal j, Rect area)
        {
            float tabH = GiltFrameTheme.S(28f);
            float half = (area.width - 4f) * 0.5f;

            string activeLabel = "Quests " + j.Active.Count + (j.MaxActive > 0 ? "/" + j.MaxActive : "");
            if (GUI.Button(new Rect(area.x, area.y, half, tabH), activeLabel, _showFinished ? GiltFrameTheme.Button : GiltFrameTheme.Primary) && _showFinished)
            {
                Pending.Enqueue(() => { _showFinished = false; _journalListScroll = Vector2.zero; });
            }

            if (GUI.Button(new Rect(area.x + half + 4f, area.y, half, tabH), "Finished " + j.Done.Count, _showFinished ? GiltFrameTheme.Primary : GiltFrameTheme.Button) && !_showFinished)
            {
                Pending.Enqueue(() => { _showFinished = true; _journalListScroll = Vector2.zero; });
            }

            // What the ticks are for, said once under the list, where the eye goes after it has seen them.
            float hintH = _showFinished ? 0f : Mathf.Ceil(_hint.CalcHeight(new GUIContent(PinHint), area.width)) + GiltFrameTheme.S(6f);
            var viewport = new Rect(area.x, area.y + tabH + GiltFrameTheme.S(6f), area.width, area.height - tabH - GiltFrameTheme.S(6f) - hintH);
            GiltFrameTheme.DrawInset(viewport);

            float rowH = GiltFrameTheme.S(30f);
            int rows = _showFinished ? j.Done.Count : j.Active.Count;
            float contentH = Mathf.Max(rows * rowH, viewport.height - 4f);
            var content = new Rect(0f, 0f, viewport.width - GiltFrameTheme.S(18f), contentH);

            _journalListScroll.y += TakeWheel(viewport, JournalFrame.Rect);
            _journalListScroll.y = Mathf.Clamp(_journalListScroll.y, 0f, Mathf.Max(0f, content.height - viewport.height));

            _journalListScroll = GUI.BeginScrollView(viewport, _journalListScroll, content);

            if (rows == 0)
            {
                GUI.Label(new Rect(6f, 6f, content.width - 12f, GiltFrameTheme.S(60f)), _showFinished ? "Nothing finished yet." : "No quests in progress.", _bodyMuted);
            }
            else if (_showFinished)
            {
                for (int i = 0; i < j.Done.Count; i++)
                {
                    DoneQuest q = j.Done[i];
                    var row = new Rect(0f, i * rowH, content.width, rowH);
                    GUI.Label(new Rect(row.x + 8f, row.y, row.width - 16f, row.height), q.Times > 1 ? q.Title + "  x" + q.Times : q.Title, _rowText);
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
                    // row's button spans the tick, so drawn the other way round it would take every click that was meant for the box.
                    if (canPin && GUI.Button(new Rect(row.x, row.y, GiltFrameTheme.S(32f), row.height), GUIContent.none, GUIStyle.none))
                    {
                        string pin = q.Id;
                        Pending.Enqueue(() => TogglePin(pin));
                    }

                    if (GUI.Button(row, GUIContent.none, GiltFrameTheme.Row))
                    {
                        string id = q.Id;
                        Pending.Enqueue(() => { _selected = id; _armedAbandon = null; _journalDetailScroll = Vector2.zero; });
                    }
                    if (isSelected) GiltFrameTheme.DrawSelection(row);

                    if (canPin) DrawCheckbox(new Rect(row.x + GiltFrameTheme.S(9f), row.y + (row.height - box) * 0.5f, box, box), pinned);

                    string mark = q.IsReady ? "ready" : q.IsRetired ? "gone" : "";
                    float markW = mark.Length > 0 ? Mathf.Ceil(_tag.CalcSize(new GUIContent(mark)).x) + 8f : 0f;
                    float textX = row.x + GiltFrameTheme.S(32f);

                    GUI.Label(new Rect(textX, row.y, row.width - (textX - row.x) - markW - 6f, row.height), q.Title, isSelected ? _rowBright : _rowText);
                    if (mark.Length > 0) GUI.Label(new Rect(row.xMax - markW - 4f, row.y + 5f, markW, row.height - 5f), mark, TagStyle(q.State));
                }
            }

            GUI.EndScrollView();

            if (!_showFinished) GUI.Label(new Rect(area.x, viewport.yMax + GiltFrameTheme.S(4f), area.width, hintH - GiltFrameTheme.S(4f)), PinHint, _hint);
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

        // "J, L or Esc" - the keys that shut the journal: VikingOS's own, VALtima's if it is a different one, and Esc.
        private static string JournalKeysText()
        {
            string ours = ConfigManager.questJournalKey != null ? ConfigManager.questJournalKey.Value.ToString() : null;
            string theirs = ValtimaQuestBridge.JournalKeyText();

            var keys = new List<string>(3);
            if (!string.IsNullOrEmpty(ours) && ours != "Not set") keys.Add(ours);
            if (!string.IsNullOrEmpty(theirs) && theirs != "Not set" && !keys.Contains(theirs)) keys.Add(theirs);
            keys.Add("Esc");

            return keys.Count == 1 ? keys[0] : string.Join(", ", keys.GetRange(0, keys.Count - 1)) + " or " + keys[keys.Count - 1];
        }

        // The quest the right-hand pane shows: the one chosen, else the first.
        private static string SelectedId(QuestJournal j)
        {
            if (j.Find(_selected) != null) return _selected;
            return j.Active.Count > 0 ? j.Active[0].Id : null;
        }

        private static void DrawJournalDetail(QuestJournal j, Rect area)
        {
            JournalQuest q = j.Find(SelectedId(j));
            if (q == null)
            {
                GUI.Label(new Rect(area.x, area.y + GiltFrameTheme.S(8f), area.width, GiltFrameTheme.S(60f)),
                    j.Active.Count == 0 ? "Speak with the people of the land to find work." : "Pick a quest to read it.", _bodyMuted);
                return;
            }

            float buttonH = GiltFrameTheme.S(32f);
            float gap = GiltFrameTheme.S(8f);
            var viewport = new Rect(area.x, area.y, area.width, area.height - buttonH - gap);
            float contentW = viewport.width - GiltFrameTheme.S(18f);

            float height = LayJournalQuest(q, j, new Flow(contentW, false));
            var content = new Rect(0f, 0f, contentW, Mathf.Max(height, viewport.height - 1f));

            _journalDetailScroll.y += TakeWheel(viewport, JournalFrame.Rect);
            _journalDetailScroll.y = Mathf.Clamp(_journalDetailScroll.y, 0f, Mathf.Max(0f, content.height - viewport.height));

            _journalDetailScroll = GUI.BeginScrollView(viewport, _journalDetailScroll, content);
            LayJournalQuest(q, j, new Flow(contentW, true));
            GUI.EndScrollView();

            float bw = Mathf.Min(GiltFrameTheme.S(170f), (area.width - gap) * 0.5f);
            float y = area.yMax - buttonH;
            string id = q.Id;

            if (!q.IsRetired)
            {
                bool pinned = QuestPins.IsPinned(id);
                if (GUI.Button(new Rect(area.x, y, bw, buttonH), pinned ? "Unpin" : "Pin to screen", pinned ? GiltFrameTheme.Primary : GiltFrameTheme.Button))
                {
                    Pending.Enqueue(() => TogglePin(id));
                }
            }

            bool armed = _armedAbandon == id;
            if (GUI.Button(new Rect(area.xMax - bw, y, bw, buttonH), armed ? "Click again to abandon" : "Abandon", armed ? GiltFrameTheme.Primary : GiltFrameTheme.Button))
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
            f.Gap(GiltFrameTheme.S(2f));
            string tag = q.IsReady ? "Ready to hand in" : q.IsRetired ? "No longer available" : QuestPins.IsPinned(q.Id) ? "Pinned" : "";
            f.Pair(q.Title, _entryTitle, tag, TagStyle(q.State == "active" ? "" : q.State));

            if (q.GiverName.Length > 0)
            {
                f.Gap(GiltFrameTheme.S(2f));
                f.Text("Given by " + q.GiverName + (q.GiverTown.Length > 0 ? " (" + q.GiverTown + ")" : ""), _bodyMuted);
            }

            if (q.TurnInName.Length > 0)
            {
                f.Text("Hand in to " + q.TurnInName + (q.TurnInHint.Length > 0 ? " (" + q.TurnInHint + ")" : ""), _bodyMuted);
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
                f.Text("Time left: " + QuestText.Duration(q.TimeLeftS), _bodyMuted);
            }

            if (q.Credit.Length > 0)
            {
                f.Gap(GiltFrameTheme.S(4f));
                f.Text(QuestText.Credit(q.Credit), _quote);
            }

            return f.Y + GiltFrameTheme.S(6f);
        }

        // ---- chrome ---------------------------------------------------------------------------------------------------------------------

        // Panel, frame and title, the way the trade window draws them, so every VikingOS window reads as one family. The title is somebody
        // else's text drawn through a rich-text style, hence Plain.
        private static void DrawChrome(Rect win, string title)
        {
            GiltFrameTheme.DrawPanelFill(win);
            Skin.ValtimaTrim.DrawFrame(win);

            GiltFrameTheme.DrawShadowed(
                new Rect(GiltFrameTheme.Band + 14f, GiltFrameTheme.Band + 8f, win.width - GiltFrameTheme.Band * 2f - 28f, GiltFrameTheme.TitleHeight - 20f),
                QuestText.Plain(title).ToUpperInvariant(), GiltFrameTheme.Title);

            GiltFrameTheme.DrawRule(new Rect(GiltFrameTheme.Band + GiltFrameTheme.Pad, GiltFrameTheme.Band + GiltFrameTheme.TitleHeight - 12f,
                win.width - 2f * (GiltFrameTheme.Band + GiltFrameTheme.Pad), 1f));
        }

        // A rect inside a GUI.Window callback is in the window's own space; the mouse (Input.mousePosition) is in the screen's.
        private static Rect WindowToScreen(Rect windowRect, Rect inside)
        {
            return new Rect(windowRect.x + inside.x, windowRect.y + inside.y, inside.width, inside.height);
        }
    }
}
