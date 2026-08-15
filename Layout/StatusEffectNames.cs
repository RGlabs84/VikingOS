using TMPro;
using UnityEngine;
using System.Collections.Generic;

namespace BarrkUI.Layout
{
    // Turns the status effect names the right way round.
    //
    // VANILLA WRITES THEM READING BOTTOM TO TOP. Each buff entry lays its name vertically beside the
    // icon, rotated so the first letter is at the BOTTOM - authored that way in the prefab, so it looks
    // identical on a stock install and no amount of keeping text "upright" changes it: LayoutUpright
    // deliberately preserves every node's own baseline rotation, and this rotation IS the baseline.
    // Asked for as *"would like to have the SEs read properly from top to bottom"* (2026-08-14).
    //
    // A HALF TURN IS THE WHOLE FIX. Sideways text turned 180 degrees is sideways text reading the other
    // way - the same word on the other side of a book spine. So: find the text nodes whose AUTHORED
    // rotation reads upward, and compose 180 onto that baseline. Detection is by the authored angle, not
    // by name, so a modded buff (Seasons and friends clone the same template) gets the same treatment,
    // and text vanilla already writes downward or horizontally is recognised and left alone.
    //
    // WHY THIS RUNS BEFORE LayoutEngine.LateUpdate, AND WHY THAT ORDER IS LOAD-BEARING. If the player
    // also rotates the strip, LayoutUpright collects these very nodes and holds them at their collected
    // baseline. Running first means that by the time it collects, the flip is already worn - so its
    // baseline embeds the flip and the two compose by construction instead of by coordination. The one
    // remaining overlap - a node LayoutUpright actively held THIS pass - is skipped here via
    // ClaimedLastPass, or the two would each rewrite the other's answer every frame.
    //
    // THE REBUILD PROBLEM IS THE 0.9.4 ONE. Hud.UpdateStatusEffects destroys every entry and clones the
    // row again whenever the count changes (decompile 40459-40474), so held nodes die wholesale. Same
    // answer as LayoutUpright: childCount is an exact O(1) rebuild signal, plus a torn flag for a
    // same-count rebuild noticed mid-walk.
    internal static class StatusEffectNames
    {
        private sealed class Held
        {
            public RectTransform Transform;
            public Quaternion Baseline;
        }

        private static readonly List<Held> _held = new List<Held>();
        private static readonly Quaternion Flip = Quaternion.Euler(0f, 0f, 180f);

        private static int _rootId;
        private static int _childCount = -1;
        private static bool _torn;
        private static bool _applied;

        public static void LateUpdate()
        {
            if (!SessionState.PlayerReady) return;

            Hud hud = Hud.instance;
            RectTransform root = hud != null ? hud.m_statusEffectListRoot : null;
            if (root == null) return;

            bool wanted = Configuration.ConfigManager.hudSeNamesDown == null
                          || Configuration.ConfigManager.hudSeNamesDown.Value;

            bool stale = root.GetInstanceID() != _rootId || root.childCount != _childCount || _torn;

            if (stale)
            {
                // Nothing held survives a rebuild worth keeping: the destroyed nodes restore themselves by
                // ceasing to exist, and their replacements are freshly cloned from the template - already
                // wearing the authored rotation, never our flip - so collecting them cold is safe.
                Collect(root);
            }

            if (!wanted)
            {
                // Put them back exactly once, then leave them to vanilla and its flash Animator.
                if (!_applied) return;

                _applied = false;
                foreach (Held held in _held)
                {
                    if (held.Transform != null) held.Transform.localRotation = held.Baseline;
                }
                return;
            }

            _applied = true;

            foreach (Held held in _held)
            {
                if (held.Transform == null) { _torn = true; continue; }

                // LayoutUpright held this node in the engine pass (the player has the strip rotated);
                // its baseline already contains our flip, so writing here would only fight it.
                if (LayoutUpright.ClaimedLastPass(held.Transform.GetInstanceID())) continue;

                Quaternion target = held.Baseline * Flip;
                Quaternion current = held.Transform.localRotation;

                // ⚠️ ONLY TOUCH A NODE THAT IS WHERE WE OR VANILLA LEFT IT. A node wearing anything other
                // than its collected baseline or our flip has been posed by someone else - LayoutUpright
                // restoring after a strip reset is the known case - and enforcing a stale baseline onto it
                // is how the tester's timer got STUCK sideways: a pose collected mid-cancellation became
                // "authored", and the flip of that wrong answer was rewritten every frame with nothing left
                // to correct it. A foreign pose marks the set torn instead, so the next frame recollects
                // from what is actually on screen.
                if (current != target && current != held.Baseline) { _torn = true; continue; }

                if (current != target) held.Transform.localRotation = target;
            }
        }

        private static void Collect(RectTransform root)
        {
            _rootId = root.GetInstanceID();
            _childCount = root.childCount;
            _torn = false;
            _held.Clear();

            // Inactive included: TimeText spends most of its life switched off, and a name that only
            // exists while its buff does must not be missed because the collect ran between buffs.
            foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (!(text.transform is RectTransform rt)) continue;

                // ⚠️ NEVER COLLECT A NODE LayoutUpright IS HOLDING. While the strip is rotated, every text
                // node under it is wearing a cancellation - a horizontal timer reads as vertical, exactly
                // the shape this loop is looking for. Collecting that pose as "authored" is the poisoning
                // that stuck the tester's timer sideways after a reset. Skipped nodes are picked up by the
                // recollect that follows the next rebuild or torn pass, once their true pose is visible.
                if (LayoutUpright.ClaimedLastPass(rt.GetInstanceID())) continue;

                // The AUTHORED angle: locals accumulated from the node up to the list root, exclusive -
                // rotations about a shared axis just add - so the strip's own pose (and anything the
                // player has done to it through the layout engine, which applies at or above the root)
                // never enters the answer. (45, 135) is "reads bottom to top": the case to reverse.
                // (-135, -45) already reads downward and near-zero is horizontal; both are left alone.
                float z = 0f;
                for (Transform t = rt; t != null && t != root; t = t.parent)
                {
                    z += t.localEulerAngles.z;
                }
                z = Mathf.DeltaAngle(0f, z);

                if (z <= 45f || z >= 135f) continue;

                _held.Add(new Held { Transform = rt, Baseline = rt.localRotation });
            }
        }
    }
}
