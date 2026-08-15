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

            // ⚠️ THE SUBTREE IS NOT STABLE, AND ASSUMING IT WAS IS WHY ROTATED STATUS EFFECTS CAME BACK
            // SIDEWAYS. Hud.UpdateStatusEffects (decompile 40455-40474) does not add or remove one entry
            // when a buff changes - the moment the COUNT differs it Destroys every entry it has and
            // Instantiates the whole row again from m_statusEffectTemplate. So the list collected when the
            // panel was rotated describes objects that no longer exist, and the replacements have never
            // been through Apply at all: rotate the row, eat a mushroom, and the new icon and its timer are
            // the only things on the strip lying on their side.
            //
            // The entries are DIRECT children of the element (m_statusEffectListRoot IS hudroot/
            // StatusEffects - live dump, and the clones are parented straight to it), so childCount is an
            // exact and O(1) signal for the rebuild. Kept alongside the null check below rather than
            // instead of it: the two catch different things, and a subtree that is rebuilt with the same
            // number of children as before would slip past this one alone.
            public int ChildCount;

            // Set by the apply loop when it walks over a destroyed node - free, because it is iterating
            // that list anyway, and it catches a rebuild the count cannot see.
            public bool Torn;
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

        // Whether the engine's most recent pass held this node upright - consulted by StatusEffectNames,
        // which must stand down for any node this class is actively driving. "Last pass" because that
        // caller runs BEFORE the engine in LateUpdate, so the set it reads is the previous frame's; the
        // one-frame race where a rotation starts or stops costs a single doubly-written frame and settles.
        public static bool ClaimedLastPass(int instanceId)
        {
            return _claimed.Contains(instanceId);
        }

        // Cancel `rotation` out of every text node under `element`. A rotation of zero puts them all back,
        // once, and then stops touching them.
        public static void Apply(string id, RectTransform element, float rotation)
        {
            if (!Configuration.ConfigManager.layoutUprightText.Value) return;

            bool wanted = !Mathf.Approximately(rotation, 0f);

            bool have = _subtrees.TryGetValue(id, out Subtree subtree);
            bool stale = !have
                         || subtree.OwnerId != element.GetInstanceID()
                         || subtree.ChildCount != element.childCount
                         || subtree.Torn;

            if (stale)
            {
                if (!wanted)
                {
                    // Nothing rotated. Anything we were holding is either gone or about to be put back by
                    // the branch below, so there is nothing to go looking for.
                    if (!have) return;
                }
                else
                {
                    // ⚠️ PUT THE OLD SET BACK BEFORE COLLECTING THE NEW ONE. A node that survived the
                    // rebuild is currently wearing OUR cancellation, and collecting it now would record
                    // that as its baseline - then the next Apply would cancel the cancellation and the
                    // node would drift a little further every time the subtree changed. This is the "never
                    // let a restore record its own output as the original" trap that 0.8.2 hit from the
                    // other direction, and it costs one pass over a list we are about to throw away.
                    if (have) Restore(subtree);

                    subtree = Collect(element);
                    _subtrees[id] = subtree;
                }
            }

            if (!wanted)
            {
                // Put them back exactly once. Leaving them cancelled would be invisible until the day
                // something else rotated, and re-writing every frame would fight anything that animates
                // text - the status effect "flash" trigger drives an Animator on these very nodes.
                if (!subtree.Applied) return;

                subtree.Applied = false;
                Restore(subtree);
                return;
            }

            Quaternion cancel = Quaternion.Euler(0f, 0f, -rotation);
            subtree.Applied = true;
            subtree.Torn = false;

            foreach (Held held in subtree.Text)
            {
                // A destroyed node means the subtree has been rebuilt under us - see Subtree.Torn. Noted
                // rather than acted on here, so this frame finishes with a consistent set and the next one
                // starts from a fresh collect.
                if (held.Transform == null) { subtree.Torn = true; continue; }
                if (!_claimed.Add(held.Transform.GetInstanceID())) continue;

                Quaternion target = held.Baseline * cancel;
                if (held.Transform.localRotation != target) held.Transform.localRotation = target;
            }
        }

        private static void Restore(Subtree subtree)
        {
            foreach (Held held in subtree.Text)
            {
                if (held.Transform == null) continue;
                held.Transform.localRotation = held.Baseline;
            }
        }

        private static Subtree Collect(RectTransform element)
        {
            var subtree = new Subtree
            {
                OwnerId = element.GetInstanceID(),
                ChildCount = element.childCount
            };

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

            foreach (Image image in element.GetComponentsInChildren<Image>(true))
            {
                if (IsIcon(image, element)) Add(subtree, image);
            }

            return subtree;
        }

        // ---- which images are pictures, and which are the shape of the box -------------------------------
        //
        // Asked for as *"we need to rotate SEs when they get rotated, similar to what we did with the health
        // number"*. Turning the status effect row on its side to run down the edge of the screen is a
        // perfectly reasonable thing to want, and until 0.9.4 it tipped every buff icon onto its corner -
        // the same complaint the health number produced, about pictures instead of about text. An icon is a
        // pictogram: it means what it means the right way up, and nothing at all at 37 degrees.
        //
        // ⚠️ BUT NOT EVERY Image IS AN ICON, AND CANCELLING THE WRONG ONES IS WORSE THAN CANCELLING NONE.
        // A panel background or a bar fill is not something to read, it is the SHAPE OF THE THING - hold one
        // of those upright inside a rotated panel and the panel is wearing its own backdrop at an angle,
        // which reads as a broken element rather than a rotated one. Two tests, each aimed at one of the
        // two ways an Image is geometry:
        //
        // 1. STRETCHED IMAGES ARE BACKGROUNDS. An Image whose anchors are not a single point resizes with
        //    its parent - that is what stretching MEANS - so it exists to fill a box rather than to be
        //    looked at. Live dump, one status effect entry: `Icon` and `Cooldown` are a[(0.5,0.5)..(0.5,0.5)],
        //    a single point, while `TimeBar/bkg` is a[(0,0)..(1,1)], the whole rect. The rule separates them
        //    without either being named.
        //
        // 2. ANYTHING UNDER A GuiBar IS A BAR. That component rewrites its fill's sizeDelta.x every frame
        //    from the value it is showing, and the fill is anchored to one edge and grows from it - so it is
        //    geometry twice over, and it happens to be point-anchored, which is exactly the case test 1
        //    cannot see. This is the same GuiBar the UI dump warns about in capitals and that PanelTheme
        //    refuses to theme for the neighbouring reason.
        //
        // Walking UP to the rotated element rather than checking the parent, because a bar's fill can be
        // more than one level below the component (TimeBar/bar is, and so is healthpanel's).
        private static bool IsIcon(Image image, RectTransform element)
        {
            if (image == null) return false;
            if (!(image.transform is RectTransform rt)) return false;

            if (rt.anchorMin != rt.anchorMax) return false;

            // Bounded at the rotated element, inclusive. Beyond it is somebody else's subtree and none of
            // this element's business - and an unbounded walk would answer "no icons here" for anything the
            // player rotated from inside a bar, which is a stranger rule than it looks.
            for (Transform t = rt; t != null; t = t.parent)
            {
                if (t.GetComponent<GuiBar>() != null) return false;
                if (ReferenceEquals(t, element)) break;
            }

            return true;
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
