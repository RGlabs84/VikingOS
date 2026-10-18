using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;

namespace BarrkUI.Quests
{
    // THE BRIDGE TO VALTIMAONLINE'S QUEST FACADE (VALtimaOnline.ValtimaQuests, API version 1), found the way Skin/ValtimaMode.cs and
    // Skin/ValtimaTitle.cs find the mode and the title: by name, at run time, through the mod's plugin GUID. VikingOS has no reference
    // to that DLL, so either mod installs alone and neither can break the other's load.
    //
    // WHAT THE FACADE IS FOR. VALtimaOnline owns every quest decision (the server does), and ships a plain fallback set of windows. It also
    // publishes this facade so a skin can draw the real ones: two JSON documents (the journal, and the open giver's dialog), six commands,
    // four events, and a claim - while a skin holds ClaimUi the fallback windows stay hidden and the journal key raises JournalRequested
    // instead. This file is the whole of VikingOS's contact with it; QuestWindows is the only caller.
    //
    // THE RULE THAT SHAPES IT: NEVER CLAIM WHAT CANNOT BE DRAWN. Taking the claim hides the only quest windows the player has, so the claim is
    // offered only when every member of the facade was found, with the signature VikingOS expects, and ApiVersion says 1. A VALtimaOnline that
    // is older, newer, or missing one member is simply left to serve its own fallback. Nothing in here may throw into the game: every call is
    // guarded, a command that fails answers false, and a fault is logged once.
    internal static class ValtimaQuestBridge
    {
        public const string Owner = "VikingOS";

        private const string ValtimaGuid = "wubarrk.valtimaonline";
        private const string FacadeTypeName = "VALtimaOnline.ValtimaQuests";
        private const string JournalKeyName = "Journal Key";
        private const int SupportedApiVersion = 1;
        private const int RetryFrames = 240;

        private static bool _bound;
        private static bool _gaveUp;
        private static string _problem = "not looked for yet";
        private static int _apiVersion = -1;
        private static int _framesToRetry;
        private static readonly HashSet<string> _faultsLogged = new HashSet<string>();

        private static Func<bool> _ready;
        private static Func<string> _journal;
        private static Func<string> _dialog;
        private static Func<string, bool> _accept, _decline, _abandon, _claim, _release;
        private static Func<string, int, bool> _turnIn;
        private static Func<string, bool, bool> _track;
        private static Func<bool> _closeDialog;
        private static Func<string> _uiOwner;

        // Where the bridge writes its notes. Settable so the binding can be exercised against a VALtimaOnline.dll outside the game.
        internal static Action<string> Info = message => Plugin.Log.LogInfo(message);
        internal static Action<string> Warn = message => Plugin.Log.LogWarning(message);

        private static BaseUnityPlugin _plugin;
        private static bool _keySearched;
        private static ConfigEntryBase _journalKey;

        // The facade's own events, re-raised here so a handler that throws cannot reach VALtimaOnline's Update.
        public static event Action Changed;
        public static event Action<string> DialogChanged;
        public static event Action JournalRequested;

        public static bool Bound => _bound;
        public static int ApiVersion => _apiVersion;

        // Why the bridge is not bound, for vikingos_questcheck and the log. Empty once it is.
        public static string Problem => _bound ? "" : _problem;

        // ---- finding the facade --------------------------------------------------------------------------------------------------------

        // Called from the plugin's Update. Once bound it does nothing; until then it looks again every few hundred frames, which covers
        // VALtimaOnline loading after VikingOS, and stops for good the moment it finds a facade it cannot use (that assembly will not change).
        public static void Poll()
        {
            if (_bound || _gaveUp) return;

            if (_framesToRetry > 0)
            {
                _framesToRetry--;
                return;
            }

            _framesToRetry = RetryFrames;
            try
            {
                TryBind();
            }
            catch (Exception ex)
            {
                _gaveUp = true;
                _problem = "binding failed: " + ex.Message;
                Warn($"quests: could not bind to VALtimaOnline's quest facade (non-fatal, VALtima's own windows keep serving). Reason: {ex.Message}");
            }
        }

        private static void TryBind()
        {
            if (!Chainloader.PluginInfos.TryGetValue(ValtimaGuid, out PluginInfo info) || info.Instance == null)
            {
                _problem = "VALtimaOnline is not loaded";
                return;
            }

            Type facade = info.Instance.GetType().Assembly.GetType(FacadeTypeName);
            if (facade == null)
            {
                Refuse("this VALtimaOnline has no quest facade");
                return;
            }

            BindFacade(facade, info.Instance);
        }

        // Everything after the type is found. Separate so the real binding can be run against a real VALtimaOnline.dll in a test harness,
        // where there is no Chainloader to ask. `plugin` is only used to find the journal key in the mod's config, and may be null.
        internal static bool BindFacade(Type facade, BaseUnityPlugin plugin)
        {
            FieldInfo version = facade.GetField("ApiVersion", BindingFlags.Public | BindingFlags.Static);
            if (version == null)
            {
                Refuse("the facade does not say which API version it is");
                return false;
            }

            object raw = version.IsLiteral ? version.GetRawConstantValue() : version.GetValue(null);
            _apiVersion = raw is int v ? v : -1;
            if (_apiVersion != SupportedApiVersion)
            {
                Refuse($"the facade is API version {_apiVersion}; this VikingOS draws version {SupportedApiVersion}");
                return false;
            }

            // Every member is bound before any is used. One missing is the whole facade refused - a half-bound facade is how a claim is
            // taken for windows that cannot be completed.
            string missing = null;
            _ready = Getter<bool>(facade, "Ready", ref missing);
            _journal = Method<Func<string>>(facade, "GetJournalJson", ref missing);
            _dialog = Method<Func<string>>(facade, "GetDialogJson", ref missing);
            _accept = Method<Func<string, bool>>(facade, "Accept", ref missing);
            _decline = Method<Func<string, bool>>(facade, "Decline", ref missing);
            _abandon = Method<Func<string, bool>>(facade, "Abandon", ref missing);
            _turnIn = Method<Func<string, int, bool>>(facade, "TurnIn", ref missing);
            _track = Method<Func<string, bool, bool>>(facade, "Track", ref missing);
            _closeDialog = Method<Func<bool>>(facade, "CloseDialog", ref missing);
            _claim = Method<Func<string, bool>>(facade, "ClaimUi", ref missing);
            _release = Method<Func<string, bool>>(facade, "ReleaseUi", ref missing);
            _uiOwner = Getter<string>(facade, "UiOwner", ref missing);

            Action changed = OnChanged;
            Action<string> dialogChanged = OnDialogChanged;
            Action journalRequested = OnJournalRequested;
            Subscribe(facade, "Changed", changed, ref missing);
            Subscribe(facade, "DialogChanged", dialogChanged, ref missing);

            // Added after version 1 shipped, and without it the claim would take away the player's only way to open the journal: the key
            // raises this event instead of opening the fallback. An older facade is therefore not claimed.
            Subscribe(facade, "JournalRequested", journalRequested, ref missing);

            if (missing != null)
            {
                Refuse("the facade lacks " + missing);
                return false;
            }

            _plugin = plugin;
            _bound = true;
            _problem = "";
            Info($"quests: bound to VALtimaOnline's quest facade (API version {_apiVersion}).");
            return true;
        }

        private static void Refuse(string why)
        {
            _gaveUp = true;
            _problem = why;
            Info($"quests: not drawing VALtima's quest windows - {why}. VALtima's own plain windows stay in use.");
        }

        // For the harness: forget a binding so the next BindFacade starts from nothing.
        internal static void UnbindForTest()
        {
            _bound = false;
            _gaveUp = false;
            _problem = "not looked for yet";
            _apiVersion = -1;
            _plugin = null;
            _keySearched = false;
            _journalKey = null;
        }

        private static T Method<T>(Type facade, string name, ref string missing) where T : class
        {
            try
            {
                MethodInfo invoke = typeof(T).GetMethod("Invoke");
                ParameterInfo[] ps = invoke.GetParameters();
                var types = new Type[ps.Length];
                for (int i = 0; i < ps.Length; i++) types[i] = ps[i].ParameterType;

                MethodInfo m = facade.GetMethod(name, BindingFlags.Public | BindingFlags.Static, null, types, null);
                if (m == null || m.ReturnType != invoke.ReturnType)
                {
                    missing = missing == null ? name : missing + ", " + name;
                    return null;
                }
                return (T)(object)Delegate.CreateDelegate(typeof(T), m);
            }
            catch (Exception)
            {
                missing = missing == null ? name : missing + ", " + name;
                return null;
            }
        }

        private static Func<TResult> Getter<TResult>(Type facade, string name, ref string missing)
        {
            try
            {
                PropertyInfo p = facade.GetProperty(name, BindingFlags.Public | BindingFlags.Static);
                MethodInfo get = p != null && p.PropertyType == typeof(TResult) ? p.GetGetMethod() : null;
                if (get != null) return (Func<TResult>)Delegate.CreateDelegate(typeof(Func<TResult>), get);
            }
            catch (Exception)
            {
            }

            missing = missing == null ? name : missing + ", " + name;
            return null;
        }

        private static void Subscribe(Type facade, string name, Delegate handler, ref string missing)
        {
            try
            {
                EventInfo e = facade.GetEvent(name, BindingFlags.Public | BindingFlags.Static);
                if (e != null && e.EventHandlerType == handler.GetType())
                {
                    e.AddEventHandler(null, handler);
                    return;
                }
            }
            catch (Exception)
            {
            }

            missing = missing == null ? "event " + name : missing + ", event " + name;
        }

        // ---- the events, re-raised -----------------------------------------------------------------------------------------------------

        private static void OnChanged() => Raise(Changed, "Changed");
        private static void OnJournalRequested() => Raise(JournalRequested, "JournalRequested");

        private static void OnDialogChanged(string npcId)
        {
            Action<string> handlers = DialogChanged;
            if (handlers == null) return;

            foreach (Delegate d in handlers.GetInvocationList())
            {
                try
                {
                    ((Action<string>)d)(npcId);
                }
                catch (Exception ex)
                {
                    Fault("DialogChanged handler", ex);
                }
            }
        }

        private static void Raise(Action handlers, string name)
        {
            if (handlers == null) return;

            foreach (Delegate d in handlers.GetInvocationList())
            {
                try
                {
                    ((Action)d)();
                }
                catch (Exception ex)
                {
                    Fault(name + " handler", ex);
                }
            }
        }

        // ---- reads ---------------------------------------------------------------------------------------------------------------------

        // The journal for this character has arrived from the server.
        public static bool Ready
        {
            get
            {
                if (!_bound) return false;
                try
                {
                    return _ready();
                }
                catch (Exception ex)
                {
                    Fault("Ready", ex);
                    return false;
                }
            }
        }

        public static string JournalJson() => Read(_journal, "GetJournalJson");

        // Rebuilt by the facade on every call, so ask when something changed or on a timer - not every frame.
        public static string DialogJson() => Read(_dialog, "GetDialogJson");

        public static string UiOwner() => Read(_uiOwner, "UiOwner");

        private static string Read(Func<string> source, string name)
        {
            if (!_bound || source == null) return null;
            try
            {
                return source();
            }
            catch (Exception ex)
            {
                Fault(name, ex);
                return null;
            }
        }

        // ---- commands ------------------------------------------------------------------------------------------------------------------
        //
        // Each returns true when the request was SENT. The server decides, and the answer comes back as a changed journal or dialog.

        public static bool Accept(string questId) => Send(_accept, questId, "Accept");
        public static bool Decline(string questId) => Send(_decline, questId, "Decline");
        public static bool Abandon(string questId) => Send(_abandon, questId, "Abandon");

        public static bool TurnIn(string questId, int rewardChoice)
        {
            if (!_bound || _turnIn == null) return false;
            try
            {
                return _turnIn(questId, rewardChoice);
            }
            catch (Exception ex)
            {
                Fault("TurnIn", ex);
                return false;
            }
        }

        public static bool Track(string questId, bool on)
        {
            if (!_bound || _track == null) return false;
            try
            {
                return _track(questId, on);
            }
            catch (Exception ex)
            {
                Fault("Track", ex);
                return false;
            }
        }

        public static bool CloseDialog()
        {
            if (!_bound || _closeDialog == null) return false;
            try
            {
                return _closeDialog();
            }
            catch (Exception ex)
            {
                Fault("CloseDialog", ex);
                return false;
            }
        }

        private static bool Send(Func<string, bool> command, string questId, string name)
        {
            if (!_bound || command == null || string.IsNullOrEmpty(questId)) return false;
            try
            {
                return command(questId);
            }
            catch (Exception ex)
            {
                Fault(name, ex);
                return false;
            }
        }

        // ---- the claim -----------------------------------------------------------------------------------------------------------------

        // False when another skin holds it (or the bridge is not bound). True when VikingOS has it, including when it already did.
        public static bool ClaimUi() => Send(_claim, Owner, "ClaimUi");

        public static void ReleaseUi() => Send(_release, Owner, "ReleaseUi");

        // ---- the journal key -----------------------------------------------------------------------------------------------------------

        // The key that opens the journal is VALtimaOnline's setting, and while VikingOS's window is open VALtima does not report it (the
        // window holds the game's input, which is what its own key handling stands down for). So VikingOS reads the key itself to CLOSE the
        // journal with it. The facade does not publish the key, so it is found in the mod's own config by its name; if that ever fails,
        // Esc and the Close button still close the window.
        public static bool JournalKeyPressed()
        {
            if (!_bound) return false;

            try
            {
                if (!_keySearched) FindJournalKey();
                if (_journalKey == null) return false;

                object value = _journalKey.BoxedValue;
                return value is KeyboardShortcut shortcut && shortcut.IsDown();
            }
            catch (Exception ex)
            {
                Fault("journal key", ex);
                _journalKey = null;
                return false;
            }
        }

        // What the footer says: the key's name, or null when it could not be found.
        public static string JournalKeyText()
        {
            if (!_bound) return null;
            try
            {
                if (!_keySearched) FindJournalKey();
                return _journalKey != null && _journalKey.BoxedValue is KeyboardShortcut s ? s.ToString() : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void FindJournalKey()
        {
            _keySearched = true;
            ConfigFile config = _plugin != null ? _plugin.Config : null;
            if (config == null) return;

            foreach (ConfigDefinition definition in config.Keys)
            {
                if (!string.Equals(definition.Key, JournalKeyName, StringComparison.Ordinal)) continue;

                ConfigEntryBase entry = config[definition];
                if (entry != null && entry.SettingType == typeof(KeyboardShortcut))
                {
                    _journalKey = entry;
                    return;
                }
            }
        }

        // ---- reporting -----------------------------------------------------------------------------------------------------------------

        public static string Describe()
        {
            if (!_bound) return "not bound: " + _problem;

            string owner = UiOwner();
            return $"bound, API version {_apiVersion}, journal {(Ready ? "ready" : "not arrived")}, UI owner {(string.IsNullOrEmpty(owner) ? "none" : owner)}, journal key "
                   + (JournalKeyText() ?? "not found (Esc and Close still work)");
        }

        private static void Fault(string what, Exception ex)
        {
            if (!_faultsLogged.Add(what)) return;
            Warn($"quests: VALtimaOnline's quest facade failed in {what} (non-fatal, logged once). Reason: {ex.Message}");
        }
    }
}
