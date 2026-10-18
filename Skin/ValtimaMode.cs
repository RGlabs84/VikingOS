using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;

namespace BarrkUI.Skin
{
    // The VALtima mode signal. VALtimaOnline says when its mode is on: VALtimaOnline.ValtimaMode has a static Active property
    // and a static Changed event, raised once per change. Active is true only while this client is in a world that runs
    // VALtimaOnline (a single-player or listen-server world counts, because its host welcomes itself), so it is false in the
    // main menu and on a server without the mod. VikingOS has no reference to VALtimaOnline, so this finds the type at run
    // time by the mod's plugin GUID. Without the mod nothing is found and nothing is raised. A listener is told the state when
    // it starts and then hears each change, so it works whichever of the two mods loaded first.
    internal static class ValtimaMode
    {
        private const string ValtimaGuid = "wubarrk.valtimaonline";
        private const string ModeTypeName = "VALtimaOnline.ValtimaMode";
        private const int RetryFrames = 240;

        private static bool _listening;
        private static bool _active;
        private static bool _faultLogged;
        private static int _framesToRetry;
        private static Action<bool> _onChanged;

        // Whether VALtima mode is on, as VikingOS last heard it. Always false without VALtimaOnline.
        public static bool Active => _listening && _active;

        // Called every frame from the plugin's OnGUI. Once listening it does nothing. Until then it looks again every few
        // hundred frames, which is cheap, and it covers the case of VALtimaOnline loading after VikingOS.
        public static void Poll()
        {
            if (_listening) return;

            if (_framesToRetry > 0)
            {
                _framesToRetry--;
                return;
            }

            _framesToRetry = RetryFrames;
            try
            {
                TryListen();
            }
            catch (Exception ex)
            {
                if (_faultLogged) return;
                _faultLogged = true;
                Plugin.Log.LogWarning($"VALtima mode: could not listen to VALtimaOnline (non-fatal, VikingOS keeps its default look). Reason: {ex.Message}");
            }
        }

        private static void TryListen()
        {
            // Not installed, or not loaded yet: there is nothing to listen to.
            if (!Chainloader.PluginInfos.TryGetValue(ValtimaGuid, out PluginInfo info) || info.Instance == null) return;

            Type mode = info.Instance.GetType().Assembly.GetType(ModeTypeName);
            if (mode == null) return;   // an older VALtimaOnline without the signal

            PropertyInfo active = mode.GetProperty("Active", BindingFlags.Public | BindingFlags.Static);
            EventInfo changed = mode.GetEvent("Changed", BindingFlags.Public | BindingFlags.Static);
            if (active == null || changed == null) return;

            // At start: if the mode is already on, enter it. Then listen, so a change that comes later is heard too.
            _active = (bool)active.GetValue(null);
            _onChanged = OnChanged;
            changed.AddEventHandler(null, _onChanged);
            _listening = true;

            Plugin.Log.LogInfo($"VALtima mode: listening to VALtimaOnline (mode {(_active ? "on" : "off")}).");
            RefreshPanels();
        }

        private static void OnChanged(bool active)
        {
            _active = active;
            RefreshPanels();
        }

        // The inventory panels are re-skinned when the look changes. The minimap follows on its own, every frame.
        private static void RefreshPanels()
        {
            UI.PanelTheme.OnToggled();
        }
    }
}
