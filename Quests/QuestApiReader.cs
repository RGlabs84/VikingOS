using System;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using UnityEngine;

namespace BarrkUI.Quests
{
    // VikingOS's side of the quest mod's public API (QuestMod.QuestingQuestAPI, ApiVersion 1; the contract is QuestieMcTreasure
    // docs\QUESTINGQUEST-API.contract.txt, W6 commit 7ba2859, and the members used are QuestApiShape.Used).
    //
    // A SOFT dependency: no reference to the quest mod. The type is looked up late (the first Tick in a world, long after the chainloader
    // has finished), every member is bound once into a typed delegate, and a member that is missing or of another shape switches the whole
    // reader off for the process with one log line. Nothing here ever throws into the game.
    //
    // What it wires:
    //  - the journal rune: RuneActions.JournalToggle calls ToggleJournal() while JournalAvailable;
    //  - the pinned quests: VikingOS's widget 4 (HudWidgets.Pinned*) hosts MeasurePinned/DrawPinned while VikingOS holds the claim.
    //
    // The claim (the lead's decision, 2026-12-13, answered to W6): VikingOS releases the claim ITSELF in every case it would stop calling
    // MeasurePinned - no player (death until respawn, the menu), the widget switched off, or the reader stood down after faults - and claims
    // again as soon as it hosts again. A hidden HUD keeps the claim: the quest mod's silence rule does not count time while the HUD is
    // hidden (its QuestingQuestAPI.cs DropSilentClaim). Faults: three in a session and the reader stands down and gives the readout back.
    internal static class QuestApiReader
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.Quests");

        private const int StrikesToStandDown = 3;
        private const float ClaimRetrySeconds = 1f;

        private static bool _resolved, _available;
        private static Func<bool> _ready, _journalAvailable, _journalOpen, _toggleJournal;
        private static Func<string, bool> _has, _claim;
        private static Action<string> _release;
        private static Func<string> _journalLabel, _journalTip, _pinnedOwner, _pinnedLabel;
        private static Func<float, bool, Vector2> _measure;
        private static Action<float, float, float, float, float, bool> _draw;

        // Per world.
        private static bool _holding, _stoodDown, _refusedLogged, _capsKnown, _hasPinned, _hasJournal;
        private static int _strikes;
        private static float _nextClaimTry;

        // Raised by the quest mod's Changed (journal, pins or marks changed). The rune row compares this to the value it built with.
        internal static int ChangedVersion { get; private set; }

        internal static bool Available { get { if (!_resolved) Resolve(); return _available; } }
        internal static bool HoldsPinned => _holding;

        internal static bool JournalAvailable => Ask(_journalAvailable, false) && _hasJournal;
        internal static bool JournalOpen => Ask(_journalOpen, false);
        internal static string JournalLabel => Ask(_journalLabel, null);
        internal static string JournalTip => Ask(_journalTip, null);
        internal static string PinnedLabel => Ask(_pinnedLabel, null);

        private static T Ask<T>(Func<T> f, T fallback)
        {
            if (!_available || f == null) return fallback;
            try { return f(); } catch (Exception) { return fallback; }
        }

        private static void Resolve()
        {
            _resolved = true;
            try
            {
                if (!Chainloader.PluginInfos.TryGetValue(QuestApiShape.Guid, out BepInEx.PluginInfo info) || info?.Instance == null) return;
                Type api = info.Instance.GetType().Assembly.GetType(QuestApiShape.TypeName);
                if (api == null) { Off(info, "no type " + QuestApiShape.TypeName); return; }

                FieldInfo version = api.GetField("ApiVersion", BindingFlags.Public | BindingFlags.Static);
                object v = version != null && version.IsLiteral ? version.GetRawConstantValue() : null;
                if (!(v is int iv) || iv != QuestApiShape.ApiVersion) { Off(info, "ApiVersion " + (v ?? "missing") + ", this build reads " + QuestApiShape.ApiVersion); return; }

                _ready = Bind<Func<bool>>(api, "get_Ready");
                _has = Bind<Func<string, bool>>(api, "Has");
                _journalAvailable = Bind<Func<bool>>(api, "get_JournalAvailable");
                _journalOpen = Bind<Func<bool>>(api, "get_JournalOpen");
                _toggleJournal = Bind<Func<bool>>(api, "ToggleJournal");
                _journalLabel = Bind<Func<string>>(api, "get_JournalLabel");
                _journalTip = Bind<Func<string>>(api, "get_JournalTip");
                _claim = Bind<Func<string, bool>>(api, "ClaimPinned");
                _release = Bind<Action<string>>(api, "ReleasePinned");
                _pinnedOwner = Bind<Func<string>>(api, "get_PinnedOwner");
                _pinnedLabel = Bind<Func<string>>(api, "get_PinnedLabel");
                _measure = Bind<Func<float, bool, Vector2>>(api, "MeasurePinned");
                _draw = Bind<Action<float, float, float, float, float, bool>>(api, "DrawPinned");
                Action<Action> addChanged = Bind<Action<Action>>(api, "add_Changed");
                Action<Action> removeChanged = Bind<Action<Action>>(api, "remove_Changed");

                if (_ready == null || _has == null || _journalAvailable == null || _journalOpen == null || _toggleJournal == null
                    || _journalLabel == null || _journalTip == null || _claim == null || _release == null || _pinnedOwner == null
                    || _pinnedLabel == null || _measure == null || _draw == null || addChanged == null || removeChanged == null)
                {
                    Off(info, "a member VikingOS uses is missing or has another shape (see QuestApiShape.Used)");
                    return;
                }

                addChanged(OnChanged);
                _available = true;
                HallOfArms.RuneActions.JournalToggle = ToggleJournal;
                Log.LogInfo($"Reading the quest mod's API ({info.Metadata.Name} {info.Metadata.Version}, ApiVersion {iv}): the journal rune and the pinned-quests widget are hosted by VikingOS.");
            }
            catch (Exception ex)
            {
                _available = false;
                Log.LogWarning("The quest mod's API could not be read (non-fatal; no journal rune or pinned quests from VikingOS). " + ex);
            }
        }

        private static void Off(BepInEx.PluginInfo info, string why)
        {
            _available = false;
            Log.LogWarning($"{info.Metadata.Name} {info.Metadata.Version} is installed but its QuestingQuestAPI is not the one this build reads ({why}): no journal rune or pinned quests from VikingOS; the quest mod draws its own.");
        }

        private static T Bind<T>(Type api, string name) where T : Delegate
        {
            MethodInfo invoke = typeof(T).GetMethod("Invoke");
            ParameterInfo[] ps = invoke.GetParameters();
            Type[] types = new Type[ps.Length];
            for (int i = 0; i < ps.Length; i++) types[i] = ps[i].ParameterType;
            MethodInfo m = api.GetMethod(name, BindingFlags.Public | BindingFlags.Static, null, types, null);
            if (m == null || m.ReturnType != invoke.ReturnType) return null;
            return (T)Delegate.CreateDelegate(typeof(T), m, false);
        }

        private static void OnChanged() => ChangedVersion++;

        private static bool ToggleJournal()
        {
            if (!_available || !_hasJournal) return false;
            try { return _journalAvailable() && _toggleJournal(); }
            catch (Exception ex) { Log.LogWarning("The quest mod's ToggleJournal failed (non-fatal). " + ex.Message); return false; }
        }

        // From Plugin.Update, on a client, every frame. Takes, keeps and gives back the pinned-quests claim (the rule in the header).
        internal static void Tick()
        {
            if (!_resolved && SessionState.PlayerReady) Resolve();
            if (!_available) return;

            try
            {
                if (!_capsKnown && SessionState.PlayerReady)
                {
                    _capsKnown = true;
                    _hasPinned = _has("pinned");
                    _hasJournal = _has("journal");
                }

                bool host = !_stoodDown && _hasPinned && SessionState.PlayerReady
                    && Configuration.ConfigManager.hudQuestTracker != null && Configuration.ConfigManager.hudQuestTracker.Value;

                if (!host)
                {
                    if (_holding) Release("not hosting");
                    return;
                }

                if (_holding)
                {
                    // Lost by the quest mod's silence rule (a frame over two seconds long) or by a world change on its side: stop
                    // drawing at once, claim again below on the next try.
                    if (!string.Equals(_pinnedOwner(), QuestApiShape.Owner, StringComparison.Ordinal))
                    {
                        _holding = false;
                        Unhost();
                        Log.LogInfo("The pinned-quests claim was lost on the quest mod's side; claiming it again.");
                    }
                    else return;
                }

                if (Time.unscaledTime < _nextClaimTry) return;
                _nextClaimTry = Time.unscaledTime + ClaimRetrySeconds;
                if (_claim(QuestApiShape.Owner))
                {
                    _holding = true;
                    _refusedLogged = false;
                    UI.HudWidgets.PinnedMeasure = _measure;
                    UI.HudWidgets.PinnedDraw = _draw;
                    UI.HudWidgets.PinnedFault = OnFault;
                }
                else if (!_refusedLogged)
                {
                    _refusedLogged = true;
                    Log.LogInfo($"The pinned quests are hosted by {_pinnedOwner() ?? "another mod"}: VikingOS's widget stays empty while they are.");
                }
            }
            catch (Exception ex)
            {
                OnFault(ex);
            }
        }

        private static void OnFault(Exception ex)
        {
            _strikes++;
            Log.LogError($"The quest mod's pinned quests failed in VikingOS's widget ({_strikes} of {StrikesToStandDown}, non-fatal). " + ex);
            if (_strikes < StrikesToStandDown) return;
            _stoodDown = true;
            if (_holding) Release("stood down after " + StrikesToStandDown + " faults");
            else Unhost();
            Log.LogWarning("VikingOS stood down from hosting the pinned quests for this world; the quest mod draws its own.");
        }

        private static void Release(string why)
        {
            _holding = false;
            Unhost();
            try { _release(QuestApiShape.Owner); }
            catch (Exception ex) { Log.LogWarning("ReleasePinned failed (non-fatal). " + ex.Message); }
            if (why != null) Log.LogDebug("Released the pinned-quests claim: " + why + ".");
        }

        private static void Unhost()
        {
            UI.HudWidgets.PinnedMeasure = null;
            UI.HudWidgets.PinnedDraw = null;
            UI.HudWidgets.PinnedFault = null;
        }

        // SessionState's teardown (leaving a world). A living host releases at logout itself (the contract's point 3), then starts clean.
        internal static void ResetSession()
        {
            if (_available && _holding) Release("leaving the world");
            _holding = false;
            Unhost();
            _stoodDown = false;
            _refusedLogged = false;
            _capsKnown = false;
            _hasPinned = _hasJournal = false;
            _strikes = 0;
            _nextClaimTry = 0f;
        }
    }
}
