using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace BarrkUI.Layout
{
    // The health, stamina, eitr and adrenaline bars, which need their own adapter because their width is
    // not a layout property at all - it is a readout.
    //
    // WHAT VALHEIM DOES, EVERY FRAME:
    //
    //     Hud.UpdateHealth     SetHealthBarSize(maxHealth  / 25f * 32f)          (decompile 39919)
    //     Hud.UpdateStamina    SetStaminaBarSize(maxStamina / 25f * 32f)         (decompile 39943)
    //     Hud.UpdateEitr       SetEitrBarSize(maxEitr / 25f * 32f)               (decompile 40012)
    //                          SetAdrenalineBarSize(maxAdrenaline / 25f * 32f * 2f)
    //
    //     private void SetHealthBarSize(float size) {
    //         m_healthBarRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size);
    //         m_healthBarSlow.SetWidth(size);
    //         m_healthBarFast.SetWidth(size);
    //     }                                                                      (decompile 39818)
    //
    // The bar is 32 units wide per 25 max health, recomputed in Update from your current stats. That is why
    // it visibly grows as you eat - the width IS the number.
    //
    // WHY THE SIZE CHANNEL CANNOT DO THIS.
    //
    // Our writes happen in LateUpdate, so a plain sizeDelta write would win the frame - and that is exactly
    // the problem. It would pin the bar to baseline + delta and it would STOP GROWING WITH MAX HEALTH,
    // silently breaking the one thing the bar is for. Worse, only the outer box would change: GuiBar draws
    // its fill from a private m_width captured at Awake and re-set by SetWidth, so a wider box would hold a
    // vanilla-width fill sitting in a gap. The live dump shows exactly that arrangement - healthpanel/Health
    // is size(94,32) with m_width=94 on both GuiBars, and 94 is Mathf.Ceil(73.4 / 25 * 32).
    //
    // So instead of writing the result we adjust the input, one frame at a time, at the point where Valheim
    // computes it. The player's width delta is ADDED to whatever the game asked for, which means the bar
    // still tracks max health exactly as before and their +100 stays +100 on top of it. Root box and both
    // GuiBars go through Valheim's own method, so they cannot disagree with each other.
    //
    // Height is left to the ordinary Size channel: SetSizeWithCurrentAnchors(Horizontal, ...) touches only
    // the width, so nothing fights us there.
    [HarmonyPatch]
    internal static class LayoutBars
    {
        // A bar narrower than this has no readable fill left and looks like a rendering fault rather than a
        // setting. Refused outright rather than allowed and clamped.
        private const float MinBarWidth = 8f;

        // The four bar roots, by instance id, so the size channel knows to leave their WIDTH alone. Height
        // is still ours. Rebuilt whenever the Hud instance changes.
        private static readonly HashSet<int> _widthDriven = new HashSet<int>();
        private static int _knownHud;

        public static void Forget()
        {
            _widthDriven.Clear();
            _knownHud = 0;
        }

        // True for an element whose width Valheim recomputes every frame from a game stat. The size channel
        // must not write it - the patches below handle it instead - or the two would alternate and the bar
        // would flicker between the player's width and the game's.
        public static bool IsWidthDriven(RectTransform rt)
        {
            return rt != null && _widthDriven.Count > 0 && _widthDriven.Contains(rt.GetInstanceID());
        }

        private static void Track(Hud hud)
        {
            if (hud == null) return;

            int id = hud.GetInstanceID();
            if (_knownHud == id) return;

            _knownHud = id;
            _widthDriven.Clear();

            Add(hud.m_healthBarRoot);
            Add(hud.m_staminaBar2Root);
            Add(hud.m_eitrBarRoot);
            Add(hud.m_adrenalineBarRoot);
        }

        private static void Add(RectTransform rt)
        {
            if (rt != null) _widthDriven.Add(rt.GetInstanceID());
        }

        // How much wider the player has made this bar, in canvas units. Read from the Size channel of
        // whichever element the bar root corresponds to, so it is edited the same way as everything else -
        // drag the bar's corner, or type a W in the menu - rather than through a bar-only setting nobody
        // would find.
        private static float WidthDelta(RectTransform root)
        {
            return root == null ? 0f : LayoutEngine.GetSizeFor(root).x;
        }

        // ---- the patches ---------------------------------------------------------------------------
        //
        // Prefixes on private methods, adjusting the argument on its way in. A postfix would be too late -
        // the method has already pushed the value into both GuiBars by then - and a transpiler would be a
        // lot of fragility for an addition.

        [HarmonyPatch(typeof(Hud), "SetHealthBarSize")]
        [HarmonyPrefix]
        private static void HealthBarSize(Hud __instance, ref float size)
        {
            Track(__instance);
            size = Adjust(size, WidthDelta(__instance.m_healthBarRoot));
        }

        [HarmonyPatch(typeof(Hud), "SetStaminaBarSize")]
        [HarmonyPrefix]
        private static void StaminaBarSize(Hud __instance, ref float size)
        {
            Track(__instance);
            size = Adjust(size, WidthDelta(__instance.m_staminaBar2Root));
        }

        [HarmonyPatch(typeof(Hud), "SetEitrBarSize")]
        [HarmonyPrefix]
        private static void EitrBarSize(Hud __instance, ref float size)
        {
            Track(__instance);
            size = Adjust(size, WidthDelta(__instance.m_eitrBarRoot));
        }

        [HarmonyPatch(typeof(Hud), "SetAdrenalineBarSize")]
        [HarmonyPrefix]
        private static void AdrenalineBarSize(Hud __instance, ref float size)
        {
            Track(__instance);
            size = Adjust(size, WidthDelta(__instance.m_adrenalineBarRoot));
        }

        private static float Adjust(float size, float delta)
        {
            if (float.IsNaN(delta) || float.IsInfinity(delta)) return size;
            if (delta == 0f) return size;

            float adjusted = size + delta;
            return float.IsNaN(adjusted) || float.IsInfinity(adjusted)
                ? size
                : Mathf.Max(MinBarWidth, adjusted);
        }
    }
}
