using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;

namespace BarrkUI.Skin
{
    // The plaque title, from VALtimaOnline 0.0.7 and later. VALtimaOnline.ValtimaTitles.LocalTitle is a static, read-only string: the
    // local player's title as other players' nameplates show it, and null with no local player, before the first title is worked out,
    // or while the title is hidden with F8. VikingOS has no reference to VALtimaOnline, so this finds the property at run time through
    // the mod's plugin GUID, the way ValtimaMode does. Without the mod nothing is found, and the plaque shows the name alone.
    internal static class ValtimaTitle
    {
        private const string ValtimaGuid = "wubarrk.valtimaonline";
        private const string TitlesTypeName = "VALtimaOnline.ValtimaTitles";
        private const string TitleProperty = "LocalTitle";

        private static PropertyInfo _localTitle;
        private static bool _searched;
        private static bool _faultLogged;

        // The local player's title, or null when there is none. Read on each call: the property is plain, and VALtimaOnline says
        // it can change at any time.
        public static string LocalTitle()
        {
            if (!_searched) Find();
            if (_localTitle == null) return null;

            try
            {
                return _localTitle.GetValue(null) as string;
            }
            catch (Exception ex)
            {
                if (!_faultLogged)
                {
                    _faultLogged = true;
                    Plugin.Log.LogWarning($"plaque title: VALtimaOnline's {TitleProperty} could not be read (non-fatal, the plaque shows the name alone). Reason: {ex.Message}");
                }
                return null;
            }
        }

        // Looks once. The screen that shows the plaque opens after every plugin has loaded, so one look is enough.
        private static void Find()
        {
            _searched = true;
            try
            {
                if (Chainloader.PluginInfos.TryGetValue(ValtimaGuid, out PluginInfo info) && info.Instance != null)
                {
                    Type titles = info.Instance.GetType().Assembly.GetType(TitlesTypeName);
                    PropertyInfo property = titles?.GetProperty(TitleProperty, BindingFlags.Public | BindingFlags.Static);
                    if (property != null && property.CanRead) _localTitle = property;
                }
            }
            catch (Exception ex)
            {
                _localTitle = null;
                Plugin.Log.LogWarning($"plaque title: could not look for VALtimaOnline's title (non-fatal). Reason: {ex.Message}");
            }

            Plugin.Log.LogInfo(_localTitle != null
                ? "plaque title: reading VALtimaOnline's title."
                : "plaque title: VALtimaOnline's title is not there, so the plaque shows the name alone.");
        }
    }
}
