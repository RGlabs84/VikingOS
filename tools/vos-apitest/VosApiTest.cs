// VOSApiTest: another mod's rune stone and HUD widget in VikingOS, the way any mod adds them.
// No reference to VikingOS: it is found by its plugin id, and called through reflection. Works whichever of the two plugins loads
// first (it registers on the first frame in a world, not in Awake), and does nothing - one log line - when VikingOS is not installed.
using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using UnityEngine;

namespace VOSApiTest
{
    [BepInPlugin("wubarrk.vos-apitest", "VikingOS API test", "0.1.0")]
    public class VosApiTest : BaseUnityPlugin
    {
        const string VikingOSId = "wubarrk.VikingOS";

        // Read by VikingOS's client test (phase HK); a real mod needs none of these.
        public static bool SawVikingOS, RuneRegistered, WidgetRegistered;
        public static int Clicks, Measures, Draws;

        private bool _tried;

        private void Update()
        {
            // Late, on purpose: on the first frame in a world, both plugins have long been loaded, in whatever order BepInEx chose.
            if (_tried || Player.m_localPlayer == null) return;
            _tried = true;

            if (!Chainloader.PluginInfos.TryGetValue(VikingOSId, out PluginInfo info) || info?.Instance == null)
            {
                Logger.LogInfo("VikingOS is not installed: nothing to register.");
                return;
            }
            SawVikingOS = true;

            Assembly vikingOS = info.Instance.GetType().Assembly;
            Type runes = vikingOS.GetType("BarrkUI.VikingRunes");
            Type widgets = vikingOS.GetType("BarrkUI.VikingWidgets");
            if (ApiVersion(runes) != 1 || ApiVersion(widgets) != 1)
            {
                Logger.LogWarning("VikingOS is installed, but not with the VikingRunes / VikingWidgets this mod knows (ApiVersion 1): nothing registered.");
                return;
            }

            // A rune stone on the Hall of Arms rune row. label and tip are this mod's own words, already in the player's language.
            RuneRegistered = (bool)runes.GetMethod("RegisterRune").Invoke(null, new object[]
            {
                "VikingOS API test", "vosapitest.rune", "API test", "The VikingOS API test plugin's stone", "\u16A8",
                (Action)(() => Clicks++)
            });

            // A HUD widget, placed, moved, sized and hidden with the HUD by VikingOS.
            WidgetRegistered = (bool)widgets.GetMethod("RegisterWidget").Invoke(null, new object[]
            {
                "VikingOS API test", "vosapitest.widget", "API test", "left", 0.02f, 0.45f,
                (Func<float, bool, Vector2>)Measure,
                (Action<float, float, float, float, float, bool>)Draw
            });
            Logger.LogInfo($"VikingOS found: rune registered {RuneRegistered}, widget registered {WidgetRegistered}.");
        }

        private static int ApiVersion(Type api) =>
            api?.GetField("ApiVersion", BindingFlags.Public | BindingFlags.Static)?.GetRawConstantValue() is int v ? v : 0;

        // The size to draw at, in pixels, at the scale VikingOS passes in. Never zero while preview is true (the layout editor is open).
        private static Vector2 Measure(float scale, bool preview)
        {
            Measures++;
            return new Vector2(150f * scale, 34f * scale);
        }

        // Draws only: VikingOS owns the mouse on the widget, and puts the GUI colours back afterwards.
        private static void Draw(float x, float y, float width, float height, float scale, bool preview)
        {
            Draws++;
            GUI.Label(new Rect(x + 6f, y + 6f, width - 12f, height - 12f), "API test widget");
        }
    }
}
