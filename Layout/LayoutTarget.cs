using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BarrkUI.Layout
{
    // One movable/scalable vanilla UI element.
    //
    // Id is a hierarchy path relative to the discovery root ("HUD/hudroot/healthpanel"). Paths rather than
    // field names because VikingOS now adjusts EVERY vanilla element, not the handful that happen to have a
    // public field pointing at them - and because a path is meaningful in the saved layout file, which a
    // player may open, read and share.
    internal sealed class LayoutTarget
    {
        public string Id;
        public string Leaf;           // the object's own name, not its path: the paperdoll skin recognises its objects by it
        public string Label;          // friendly name where we have one, otherwise the object's own name
        public string Category;
        public int Depth;             // 0 = a discovery root's direct child
        public Func<RectTransform> Resolve;
        public bool CanScale = true;

        // A container: something with enough inside it that a player thinks of it as "the panel" rather
        // than as one of the pieces. The editor gives these a red border you can grab to move the WHOLE
        // thing - children included, since moving a parent RectTransform carries its subtree with it -
        // while clicking the interior still picks the individual piece under the cursor.
        //
        // Without this the "smallest box under the cursor wins" rule makes a panel nearly ungrabbable: its
        // interior is wall-to-wall children, so every click lands on a part instead of the whole.
        public bool IsGroup;
    }

    // Finds everything adjustable, rather than being told about it.
    //
    // v0.0.1 shipped a hand-written list of 17 elements. The instruction that replaced it was "i want all",
    // and hand-enumerating all of Valheim's UI is both enormous and permanently out of date - the live dump
    // of a modded profile runs to 1.7MB across 65 canvases. So we walk instead.
    //
    // WHAT COUNTS AS ADJUSTABLE. Walking to the leaves would register thousands of nodes, most of them a
    // single glyph or a bar fill whose position is meaningless on its own. Walking only the top level would
    // miss the things people most want to move. The rule here is a depth-limited walk from a set of known
    // UI roots, which lands on the granularity players actually think in: "the health panel", "the crafting
    // list", "the hotbar" - and one level below that for the pieces inside them.
    internal static class LayoutDiscovery
    {
        // Depth 2 gives, for example, hudroot -> healthpanel -> Health/Food/foodicon. Depth 3 starts
        // producing individual bar fills and text glyphs, which bury the useful entries - so 2 remains the
        // DEFAULT, but it is no longer the ceiling. "Not independently movable in any meaningful sense" was
        // this file deciding on the player's behalf what was worth moving, which is the one judgement a
        // layout mod does not get to make. Element Depth in the config opens it up to 5.
        private static int MaxDepth =>
            Configuration.ConfigManager.layoutDepth != null ? Configuration.ConfigManager.layoutDepth.Value : 2;

        // Objects we must never offer, because moving them does something other than move a panel.
        private static readonly HashSet<string> Excluded = new HashSet<string>
        {
            // Valheim hides the HUD by parking this at x=10000 (Hud.s_notVisiblePosition) and answers
            // IsVisible() by testing that same position. Adjusting it would fight the hide/show system, and
            // Hud.SetVisible drags the pause menu and join-code roots along with it.
            "hudroot",

            // Full-screen effect overlays. They are meant to cover the screen exactly; an offset one is
            // just a broken screen effect.
            "Damaged", "LavaWarning", "LoadingBlack", "Loading", "Sleeping", "Teleporting",

            // VikingOS's own overlay must never appear in its own element list.
            //
            // MUST MATCH the prefix every GameObject/texture we create is named with - PanelTheme's
            // sprites, EmoteRenderer's atlas pages, ItemIconSprites' page. That is what the StartsWith
            // test in Walk() below is filtering on, so the two move together or our own objects turn up
            // in the player's element list.
            ObjectPrefix
        };

        // The name every Unity object this mod creates begins with. One constant, because the exclusion
        // above and the StartsWith test in Walk() both depend on agreeing with those names exactly.
        public const string ObjectPrefix = "VikingOS";

        // Friendlier names for the elements a player is most likely to go looking for. Everything not
        // listed here falls back to its own GameObject name, which is usually descriptive enough
        // ("staminapanel", "GuardianPower", "EventBar").
        private static readonly Dictionary<string, string> FriendlyNames = new Dictionary<string, string>
        {
            { "healthpanel", "Health panel" },
            { "staminapanel", "Stamina bar" },
            { "eitrpanel", "Eitr bar" },
            { "adrenalinepanel", "Adrenaline bar" },
            { "StatusEffects", "Status effects" },
            { "HotKeyBar", "Hotbar" },
            { "MiniMap", "Minimap (both)" },
            { "small", "Minimap (small)" },
            { "large", "Minimap (large)" },
            { "crosshair", "Crosshair group" },
            { "GuardianPower", "Guardian power" },
            { "EventBar", "Event bar" },
            { "action_progress", "Action progress bar" },
            { "BuildHud", "Build menu" },
            { "ShipHud", "Ship HUD" },
            { "MountHud", "Mount panel" },
            { "Player", "Inventory panel" },
            { "Crafting", "Crafting panel" },
            { "Info", "Item info panel" },
            { "Container", "Container panel" },
            { "root", "Chat box" }
        };

        // Every screen VikingOS lives under - IngameGui, the parent of HUD, Inventory_screen, Chat_box and
        // a dozen others. Resolved through Hud.instance rather than by name from the scene root because it
        // is the one handle guaranteed to exist whenever any of this is askable.
        private static Transform IngameGui()
        {
            return Hud.instance != null && Hud.instance.transform.parent != null
                ? Hud.instance.transform.parent
                : null;
        }

        private static Transform InGui(string child)
        {
            Transform gui = IngameGui();
            return gui != null ? gui.Find(child) : null;
        }

        // Each root is a subtree we walk, with the category its elements are filed under. Resolved live,
        // because none of these singletons exist when the plugin loads.
        //
        // THE FIRST THREE ARE FROZEN, AND NOT FOR TIDINESS. An element's id is its PATH from its root, and
        // layout.json and every saved preset are keyed by that id. Re-rooting HUD, Inventory or Chat - even
        // onto a parent that contains them - rewrites every id under it and silently orphans every position
        // the player has ever set. New screens are therefore ADDED as their own roots rather than folded in
        // under a common ancestor.
        //
        // Everything below the line was previously unreachable: three hand-picked subtrees out of the ~65
        // canvases this game puts on screen, so "move any UI element" quietly meant "any element of the
        // three we thought of". A root that is not present in a given session simply resolves to null and
        // is skipped, so listing a screen that only exists while a trader is open costs nothing.
        private static readonly (string Category, Func<Transform> Root)[] Roots =
        {
            ("HUD", () => Hud.instance != null ? Hud.instance.transform.Find("hudroot") : null),
            ("Inventory", () => InventoryGui.instance != null ? InventoryGui.instance.transform.Find("root") : null),
            ("Chat", () => Chat.instance != null && Chat.instance.m_chatWindow != null ? Chat.instance.m_chatWindow : null),

            // ---- opened up in 0.8.0 ----

            // The Chat COMPONENT's own canvas, which is a different object from the chat window: it carries
            // the floating world-text box and both NPC dialogue panels. Asked for as "chat objects".
            ("Dialogue", () => Chat.instance != null ? Chat.instance.transform : null),

            // Everything that talks to you without being a panel.
            ("Messages", () => InGui("TopLeftMessage")),
            ("Messages", () => InGui("ClosedCaptions")),
            ("Messages", () => InGui("Tutorial")),
            ("Messages", () => InGui("JoinCodeOverlay")),

            // Screens that only exist while something is open. Null the rest of the time, which Discover
            // skips - so they appear in the list exactly when they are on screen and can be arranged.
            ("Trader", () => StoreGui.instance != null ? StoreGui.instance.transform : null),

            // ⚠️ NO ENTRY HERE FOR THE SKILLS OR COMPENDIUM DIALOGS, AND THAT IS DELIBERATE.
            //
            // 0.8.1 listed them as `InGui("SkillsDialog")` and `InGui("TextsDialog")`, which never resolved
            // to anything: those are the COMPONENT names. The GameObjects are called `Skills` and `Texts`,
            // and they are not children of IngameGui at all - they hang off `Inventory_screen/root`, which
            // means the Inventory root above has been walking them the whole time as `root/Skills` and
            // `root/Texts`. Two dead lambdas, silently resolving to null on every discovery pass.
            //
            // Re-pointing them at the real objects would be worse than deleting them: an element's id is
            // its PATH FROM ITS ROOT, so the same Compendium would be registered twice under two different
            // ids, and whichever one the player happened to drag is the only one their layout.json would
            // remember. Deleted instead. (0.9.2.)
            ("Texts", () => InGui("TextViewer")),
            ("Barber", () => InGui("BarberGui")),
            ("Menus", () => InGui("Menu")),
            ("Menus", () => InGui("UnifiedPopup")),
            ("Menus", () => InGui("ConnectionPanel"))
        };

        private static readonly List<LayoutTarget> _found = new List<LayoutTarget>();
        private static bool _discovered;

        public static IReadOnlyList<LayoutTarget> All => _found;
        public static bool HasRun => _discovered;

        // Discovery has to happen in-world, because none of the roots exist before then. It is re-run when
        // the element count would change - joining a world, or another mod adding a panel - and is cheap
        // enough (a bounded walk over three subtrees) that re-running it costs nothing.
        public static void Discover()
        {
            _found.Clear();

            foreach ((string category, Func<Transform> resolveRoot) in Roots)
            {
                Transform root;
                try
                {
                    root = resolveRoot();
                }
                catch
                {
                    continue;   // a singleton mid-teardown - just skip this root for now
                }

                if (root == null) continue;

                Walk(root, category, root.name, 0, resolveRoot);
            }

            _discovered = true;
            Diagnostics.Trace(() => $"layout: discovered {_found.Count} adjustable elements");
        }

        private static void Walk(Transform parent, string category, string pathSoFar, int depth, Func<Transform> rootResolver)
        {
            if (depth > MaxDepth) return;

            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);

                if (!(child is RectTransform rect)) continue;
                if (Excluded.Contains(child.name)) continue;
                if (child.name.StartsWith(ObjectPrefix, StringComparison.Ordinal)) continue;

                string path = pathSoFar + "/" + child.name;

                // Capturing `rect` directly would hand out a reference that goes stale the moment the world
                // reloads, so the resolver re-walks from the live root by path instead. Cheap: it runs once
                // per element and is then cached by LayoutEngine until Unity reports it destroyed.
                string localPath = path.Substring(path.IndexOf('/') + 1);
                // rootResolver is the resolver of the root this walk started from. It used to be looked up by
                // category and returned the FIRST root of that category, so anything under the second or later
                // root of a shared category ("Messages", "Menus") was searched for under the wrong root.

                _found.Add(new LayoutTarget
                {
                    Id = path,
                    Leaf = child.name,
                    Label = FriendlyNames.TryGetValue(child.name, out string friendly) ? friendly : child.name,
                    Category = category,
                    Depth = depth,
                    IsGroup = IsGroup(child, depth),
                    Resolve = () =>
                    {
                        Transform root = rootResolver();
                        return root == null ? null : root.Find(localPath) as RectTransform;
                    }
                });

                Walk(child, category, path, depth + 1, rootResolver);
            }
        }

        // Two or more child rects, or an explicit layout group. The two-child threshold deliberately skips
        // pass-through wrappers - a node with a single child is not a "group" a player would recognise, it
        // is just a level of nesting, and treating it as one would put a red grab border around something
        // indistinguishable from the thing inside it.
        //
        // Gated on depth because a node at MaxDepth has no registered children: nothing under it is
        // adjustable, so there is no "whole group" to move that moving the node itself would not already do.
        private static bool IsGroup(Transform t, int depth)
        {
            if (depth >= MaxDepth) return false;
            if (t.GetComponent<LayoutGroup>() != null) return true;

            int rectChildren = 0;
            for (int i = 0; i < t.childCount; i++)
            {
                if (t.GetChild(i) is RectTransform) rectChildren++;
                if (rectChildren >= 2) return true;
            }

            return false;
        }
    }
}
