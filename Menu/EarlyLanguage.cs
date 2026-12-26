// A WORD ASKED FOR TOO EARLY (0.14.0; found on 2026-12-26 by a client that held nothing but a mod pack).
//
// Many mods ask the game for a word while they load (Localization.instance in their Awake). The first one makes Localization read the stored language
// (1.0.32 assembly_guiutils, Localization.SetStartupLanguage). When none is stored, Valheim asks Steam whether this is a Steam Deck (assembly_utils,
// PlatformPrefs.MigratePlatformKeyIfNeeded) and then for the account's own language (SetLanguageFromLocale), and Steam is not up that early: the
// exception goes through the mod's Awake, the mod stays half loaded, and a server that needs it refuses the player as a wrong version. Valheim stores a
// language at its first start, but only when Steam names one: on Linux it names none, so there it happens at every start until the settings are saved.
//
// So this plugin, whose name puts it before every other (BepInEx loads by GUID where nothing depends on anything), LENDS the game "English" when no
// language is stored, and takes it back at the start screen, where Steam is up: Valheim then settles the language in its own way. A stored language is
// never touched. Client only: a server has no language to settle.
using System;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace BarrkUI
{
    [BepInPlugin("0.wubarrk.VikingOS.EarlyLanguage", "VikingOS Early Language", Plugin.PluginVersion)]
    public sealed class EarlyLanguage : BaseUnityPlugin
    {
        private const string Key = "language", Lent = "English";
        internal static bool IsLent { get; private set; }

        private void Awake()
        {
            try
            {
                if (Application.isBatchMode || PlayerPrefs.HasKey(Key)) return;
                PlayerPrefs.SetString(Key, Lent);
                IsLent = true;
                Logger.LogInfo("Valheim has no language stored yet: English is lent until Steam is up, so that mods which ask for a word while they load do load");
            }
            catch (Exception e) { Logger.LogWarning("no language could be lent: " + e.Message); }
        }

        // the game is closed before its start screen: what was lent is not left behind as the player's choice (Unity writes the store after this)
        private void OnApplicationQuit() { if (IsLent) PlayerPrefs.DeleteKey(Key); }

        /// <summary>At the start screen: what was lent is taken back, and Valheim's own start-up reads the language as if nothing had been stored: an
        /// older Steam Deck's own key ("deck_language") first, then the language of the Steam account.</summary>
        internal static void Settle()
        {
            if (!IsLent) return;
            IsLent = false;
            try
            {
                PlayerPrefs.DeleteKey(Key);
                Localization words = Localization.instance;
                AccessTools.Method(typeof(Localization), "SetStartupLanguage").Invoke(words, null);
                string own = PlatformPrefs.GetString(Key);
                if (own.Length > 0 && own != Lent)
                {
                    // Its words now lie over the English ones, as after any start with a stored language. Not Localization.SetLanguage: that empties the
                    // table first and loads one column only, so every word without a translation would show as [its_key] until the next start.
                    object cache = AccessTools.Field(typeof(Localization), "m_cache").GetValue(words);
                    AccessTools.Method(cache.GetType(), "EvictAll").Invoke(cache, null);
                    Localization.OnLanguageChange?.Invoke();                    // what was already written on screen, the game's and the mods', is written again
                }
                Plugin.Log.LogInfo($"the language is Valheim's own again: {(own.Length > 0 ? own : "Steam names none, so English until one is chosen in the settings")}");
            }
            catch (Exception e) { Plugin.Log.LogWarning("the language could not be settled: " + (e.InnerException ?? e).Message); }
        }
    }
}
