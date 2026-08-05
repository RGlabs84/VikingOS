using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BarrkUI.Layout
{
    // Keeps text readable inside a rotated element.
    //
    // Turning the health bar on its side turns its numbers on their side too, because that is what rotating
    // a transform means - the whole subtree comes with it. A vertical bar reading "17.3/300" sideways is a
    // worse UI than the horizontal one it replaced, which makes the rotation channel much less useful than
    // it looks.
    //
    // WHY THE OBVIOUS FIX DOES NOT WORK. The honest suggestion - rotate the text child back by hand - needs
    // the text to be an adjustable element, and it is not: HealthText lives at healthpanel/Health/fast/bar/
    // HealthText, four levels down, and discovery stops at two. It is a child of the BAR FILL, whose width
    // GuiBar rewrites every frame from the player's current health. There is no sensible way to hand a
    // player a handle on that.
    //
    // THE MATHS, which is simpler than it looks. Every rotation in this UI is about z, and rotations about a
    // shared axis commute. So for a text node T somewhere under a rotated element E, the cumulative rotation
    // from E down to T is R_e * C, and turning E by theta makes it R_e * Rz(theta) * C. Because Rz(theta)
    // commutes with C, multiplying T's own local rotation by Rz(-theta) cancels it exactly, at any depth,
    // without needing to know what lies in between:
    //
    //     T.localRotation = baseline * Quaternion.Euler(0, 0, -theta)
    //
    // The text keeps the POSITION the rotation gave it - it still travels along the bar, which is what makes
    // a vertical bar look right - and only its own orientation is undone.
    internal static class LayoutUpright
    {
        private sealed class Held
        {
            public RectTransform Transform;
            public Quaternion Baseline;
        }

        private sealed class Subtree
        {
            public int OwnerId;              // instance of the rotated element these were collected under
            public List<Held> Text = new List<Held>();
            public bool Applied;
        }

        private static readonly Dictionary<string, Subtree> _subtrees = new Dictionary<string, Subtree>();

        // Claimed this frame. Nested rotated elements would otherwise each cancel the same text node, so the
        // outermost one wins - discovery is depth-first, so it simply gets there first.
        private static readonly HashSet<int> _claimed = new HashSet<int>();

        public static void Forget()
        {
            _subtrees.Clear();
            _claimed.Clear();
        }

        public static void BeginFrame()
        {
            _claimed.Clear();
        }

        // Cancel `rotation` out of every text node under `element`. A rotation of zero puts them all back,
        // once, and then stops touching them.
        public static void Apply(string id, RectTransform element, float rotation)
        {
            if (!Configuration.ConfigManager.layoutUprightText.Value) return;

            bool wanted = !Mathf.Approximately(rotation, 0f);

            if (!_subtrees.TryGetValue(id, out Subtree subtree) || subtree.OwnerId != element.GetInstanceID())
            {
                if (!wanted) return;         // nothing rotated and nothing held - never go looking

                subtree = Collect(element);
                _subtrees[id] = subtree;
            }

            if (!wanted)
            {
                // Put them back exactly once. Leaving them cancelled would be invisible until the day
                // something else rotated, and re-writing every frame would fight anything that animates
                // text - the status effect "flash" trigger drives an Animator on these very nodes.
                if (!subtree.Applied) return;

                subtree.Applied = false;
                foreach (Held held in subtree.Text)
                {
                    if (held.Transform == null) continue;
                    held.Transform.localRotation = held.Baseline;
                }
                return;
            }

            Quaternion cancel = Quaternion.Euler(0f, 0f, -rotation);
            subtree.Applied = true;

            foreach (Held held in subtree.Text)
            {
                if (held.Transform == null) continue;
                if (!_claimed.Add(held.Transform.GetInstanceID())) continue;

                Quaternion target = held.Baseline * cancel;
                if (held.Transform.localRotation != target) held.Transform.localRotation = target;
            }
        }

        private static Subtree Collect(RectTransform element)
        {
            var subtree = new Subtree { OwnerId = element.GetInstanceID() };

            // Inactive included: several of these nodes are hidden until they have something to say - the
            // status effect timer, the stack count on an empty slot - and collecting only what happens to be
            // visible right now would leave them sideways the moment they appeared.
            foreach (TMP_Text text in element.GetComponentsInChildren<TMP_Text>(true))
            {
                Add(subtree, text);
            }

            foreach (Text text in element.GetComponentsInChildren<Text>(true))
            {
                Add(subtree, text);
            }

            return subtree;
        }

        private static void Add(Subtree subtree, Component text)
        {
            if (text == null) return;

            // TMP builds hidden helper objects under a text node to render fallback glyphs and sprites.
            // They are not text you can read; they are geometry belonging to the node above, and rotating
            // one detaches it from the glyphs it is drawing.
            if (text is TMP_SubMeshUI || text is TMP_SubMesh) return;

            if (!(text.transform is RectTransform rt)) return;

            subtree.Text.Add(new Held { Transform = rt, Baseline = rt.localRotation });
        }
    }
}
