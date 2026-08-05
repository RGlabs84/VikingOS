using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx.Logging;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BarrkUI
{
    // Writes the LIVE UI tree to disk: every Canvas, its render mode and scaler settings, and every
    // RectTransform under it with its anchors, pivot, position, size and scale.
    //
    // WHY THIS EXISTS. VikingOS's whole purpose is repositioning and rescaling vanilla UI, and the facts
    // that decides are not in the decompiled assembly at all - render mode, CanvasScaler reference
    // resolution, the parent chain an element hangs off, and what its anchors actually are, are Unity
    // SCENE and PREFAB data. They live in resources.assets, not in any method body. Designing a layout
    // engine by inferring them from C# would be guessing.
    //
    // Three questions this answers that nothing else can:
    //   1. Is the HUD canvas ScreenSpaceOverlay or ScreenSpaceCamera? This decides whether
    //      TMP_TextUtilities.FindIntersectingLink needs a camera or null (VikingOS passes null today,
    //      unverified), and how IMGUI screen coordinates map onto canvas coordinates.
    //   2. What does CanvasScaler do with resolution? If it is ScaleWithScreenSize against a fixed
    //      reference resolution, then anchoredPosition is ALREADY resolution-independent and layout
    //      persistence is nearly free. If it is ConstantPixelSize, every stored value needs normalising
    //      ourselves. These two answers imply completely different persistence models.
    //   3. What are each element's existing anchors and pivot? Clamping and "move by a fraction of the
    //      screen" mean nothing until you know whether an element is anchored to a corner, an edge, or
    //      stretched - the same anchoredPosition means a different place under each.
    //
    // Run it in game with `vikingos_dumpui`. Output is plain text, one file per invocation.
    internal static class UiDump
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.UiDump");

        // Deep enough to reach individual bars and slots, shallow enough that the file stays readable.
        private const int MaxDepth = 12;

        public static string Write()
        {
            var sb = new StringBuilder();

            sb.AppendLine("VikingOS live UI dump");
            sb.AppendLine($"generated  : {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"VikingOS   : v{Plugin.PluginVersion}");
            sb.AppendLine($"screen     : {Screen.width}x{Screen.height}  dpi={Screen.dpi}  fullscreen={Screen.fullScreen} ({Screen.fullScreenMode})");
            sb.AppendLine($"session    : {SessionState.Describe()}");
            sb.AppendLine();

            AppendKnownRoots(sb);

            // Inactive included on purpose: several vanilla panels (inventory, piece selection, the map's
            // large root) sit inactive until opened, and those are exactly the ones we need to measure.
            Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            sb.AppendLine($"=== {canvases.Length} Canvas(es) ===");
            sb.AppendLine();

            foreach (Canvas canvas in canvases)
            {
                AppendCanvas(sb, canvas);
            }

            string dir = ModPaths.ConfigDir;
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, $"ui-dump-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
            File.WriteAllText(path, sb.ToString());

            Log.LogInfo($"UI dump written to {path}");
            return path;
        }

        // Every vanilla UI handle, found by REFLECTING over the singletons rather than by naming fields we
        // think exist. Hardcoding a list means guessing at field names, missing ones nobody thought of, and
        // silently losing entries whenever Valheim renames something. Reflection gives the complete set,
        // which is precisely what the layout engine needs: the inventory of things it could offer to move.
        private static readonly Type[] UiRootTypes = { typeof(Hud), typeof(InventoryGui), typeof(Minimap), typeof(Chat) };

        private static void AppendKnownRoots(StringBuilder sb)
        {
            sb.AppendLine("=== Vanilla UI handles (reflected - every UI-typed field on each singleton) ===");
            sb.AppendLine();

            foreach (Type type in UiRootTypes)
            {
                object instance = GetSingleton(type);
                sb.AppendLine($"--- {type.Name} ---");

                if (instance == null)
                {
                    sb.AppendLine("  (no live instance right now)");
                    sb.AppendLine();
                    continue;
                }

                AppendHandle(sb, "  (root)", ((Component)instance).gameObject);

                foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                {
                    if (!IsUiType(field.FieldType)) continue;

                    object value;
                    try { value = field.GetValue(instance); }
                    catch { continue; }

                    // Arrays of UI objects are common (m_foodBars, m_pieceCategoryTabs, ...) and each entry
                    // is independently movable, so they are worth listing individually.
                    if (value is Array array)
                    {
                        for (int i = 0; i < array.Length; i++)
                        {
                            AppendHandle(sb, $"  {field.Name}[{i}]", ResolveGameObject(array.GetValue(i)));
                        }
                        continue;
                    }

                    AppendHandle(sb, "  " + field.Name, ResolveGameObject(value));
                }

                sb.AppendLine();
            }
        }

        private static object GetSingleton(Type type)
        {
            // Valheim is inconsistent: some singletons expose a static `instance` property, others a
            // static m_instance field. Try both rather than special-casing each type.
            PropertyInfo prop = type.GetProperty("instance", BindingFlags.Public | BindingFlags.Static);
            if (prop != null)
            {
                object value = prop.GetValue(null);
                if (value is UnityEngine.Object uo && uo != null) return value;
            }

            FieldInfo field = type.GetField("m_instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (field != null)
            {
                object value = field.GetValue(null);
                if (value is UnityEngine.Object uo2 && uo2 != null) return value;
            }

            return null;
        }

        private static bool IsUiType(Type t)
        {
            if (t.IsArray) t = t.GetElementType();
            if (t == null) return false;

            return typeof(GameObject).IsAssignableFrom(t)
                || typeof(Transform).IsAssignableFrom(t)
                || typeof(Graphic).IsAssignableFrom(t)
                || typeof(Canvas).IsAssignableFrom(t)
                || typeof(Selectable).IsAssignableFrom(t)
                || typeof(TMPro.TMP_Text).IsAssignableFrom(t);
        }

        private static readonly Vector3[] _corners = new Vector3[4];

        // An Animator on a managed element is the reason the layout re-apply has to run in LateUpdate
        // rather than Update: animator write-back happens between the two, so an Update-time re-apply
        // loses to any clip that keys a RectTransform channel.
        //
        // Which channels a clip keys CANNOT be read at runtime - AnimationUtility.GetCurveBindings is
        // editor-only - so this reports the animator and its clip names, and the empirical answer comes
        // from watching whether those elements drift after being positioned.
        private static void AppendAnimator(StringBuilder sb, GameObject go, int pad)
        {
            var animator = go.GetComponent<Animator>();
            if (animator == null) return;

            string clips = "(no controller)";
            if (animator.runtimeAnimatorController != null)
            {
                var names = new List<string>();
                foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
                {
                    if (clip != null) names.Add(clip.name);
                }
                clips = names.Count > 0 ? string.Join(",", names.ToArray()) : "(no clips)";
            }

            sb.AppendLine($"{"",-1}{new string(' ', pad - 1)}   ** ANIMATOR ** enabled={animator.enabled} clips=[{clips}]  <- re-apply must run in LateUpdate");
        }

        private static GameObject ResolveGameObject(object value)
        {
            if (value == null) return null;
            if (value is GameObject go) return go != null ? go : null;
            if (value is Component c) return c != null ? c.gameObject : null;
            return null;
        }

        private static void AppendHandle(StringBuilder sb, string label, GameObject go)
        {
            if (go == null)
            {
                sb.AppendLine($"{label,-36} : (null)");
                return;
            }

            var rt = go.transform as RectTransform;
            string geometry = rt != null
                ? $"  a[{F(rt.anchorMin)}..{F(rt.anchorMax)}] p{F(rt.pivot)} pos{F(rt.anchoredPosition)} size{F(rt.sizeDelta)} scale{F(rt.localScale)}"
                : "";

            sb.AppendLine($"{label,-36} : {HierarchyPath(go.transform)}   active={go.activeInHierarchy}{geometry}");

            // World corners are the screen-pixel AABB with pivot, anchors, parent scale and canvas scale
            // factor already resolved - the thing a clamp should actually be computed against, rather than
            // re-deriving it from anchors by hand. Printing them lets the clamp model be checked against
            // reality at more than one resolution.
            if (rt != null)
            {
                rt.GetWorldCorners(_corners);
                sb.AppendLine($"{"",-36}   worldCorners BL{F(_corners[0])} TL{F(_corners[1])} TR{F(_corners[2])} BR{F(_corners[3])}   lossyScale={rt.lossyScale.x:0.###}");
            }

            var graphic = go.GetComponent<Graphic>();
            if (graphic != null)
            {
                sb.AppendLine($"{"",-36}   graphic={graphic.GetType().Name} raycastTarget={graphic.raycastTarget}");
            }

            foreach (Component c in go.GetComponents<Component>())
            {
                if (c == null) continue;

                string appearance = SafeAppearance(c);
                if (appearance == null) continue;

                sb.AppendLine($"{"",-36}   +{c.GetType().Name}: {appearance}");
            }

            AppendAnimator(sb, go, 36);
        }

        private static void AppendCanvas(StringBuilder sb, Canvas canvas)
        {
            // Only root canvases get walked; nested ones appear inside their parent's tree anyway.
            if (!canvas.isRootCanvas) return;

            sb.AppendLine($"--- Canvas: {HierarchyPath(canvas.transform)} ---");
            sb.AppendLine($"  renderMode        : {canvas.renderMode}");
            sb.AppendLine($"  worldCamera       : {(canvas.worldCamera != null ? canvas.worldCamera.name : "(none)")}");
            sb.AppendLine($"  sortingOrder      : {canvas.sortingOrder}   sortingLayer={canvas.sortingLayerName}");
            sb.AppendLine($"  scaleFactor       : {canvas.scaleFactor}");
            sb.AppendLine($"  referencePixels   : {canvas.referencePixelsPerUnit}");
            sb.AppendLine($"  pixelPerfect      : {canvas.pixelPerfect}");

            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null)
            {
                sb.AppendLine("  CanvasScaler      : (none)");
            }
            else
            {
                sb.AppendLine($"  CanvasScaler.mode : {scaler.uiScaleMode}");
                sb.AppendLine($"    referenceRes    : {scaler.referenceResolution}");
                sb.AppendLine($"    screenMatch     : {scaler.screenMatchMode}  match={scaler.matchWidthOrHeight}");
                sb.AppendLine($"    scaleFactor     : {scaler.scaleFactor}");
                sb.AppendLine($"    refPixelsPerUnit: {scaler.referencePixelsPerUnit}");
            }

            GraphicRaycaster caster = canvas.GetComponent<GraphicRaycaster>();
            sb.AppendLine($"  GraphicRaycaster  : {(caster != null ? $"present (blockingObjects={caster.blockingObjects}, ignoreReversed={caster.ignoreReversedGraphics})" : "ABSENT")}");

            // GuiScaler (assembly_guiutils) overwrites CanvasScaler.scaleFactor every Update with
            //     min(Screen.width/1920, Screen.height/1080) * GuiScale
            // Printing expected-vs-actual proves whether that is really what is driving this canvas, and
            // recovers the player's GuiScale setting, which is otherwise invisible from inside the mod.
            if (canvas.GetComponent<GuiScaler>() != null && scaler != null)
            {
                float geometric = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
                float impliedGuiScale = geometric > 0f ? scaler.scaleFactor / geometric : float.NaN;
                sb.AppendLine($"  GuiScaler         : present   geometricFactor={geometric:0.####}   impliedGuiScale={impliedGuiScale:0.####}");
                sb.AppendLine($"    canvas rect in canvas units = {Screen.width / scaler.scaleFactor:0.#} x {Screen.height / scaler.scaleFactor:0.#}");
            }

            sb.AppendLine();
            sb.AppendLine("  tree (name | components | anchorMin/Max | pivot | anchoredPos | sizeDelta | scale)");
            sb.AppendLine("       followed by one '+Component: key=value ...' line per component with appearance or layout data:");
            AppendTree(sb, canvas.transform, 0);
            sb.AppendLine();
        }

        private static void AppendTree(StringBuilder sb, Transform t, int depth)
        {
            if (depth > MaxDepth) return;

            string indent = new string(' ', 4 + depth * 2);
            var rt = t as RectTransform;

            string geometry = rt != null
                ? $"a[{F(rt.anchorMin)}..{F(rt.anchorMax)}] p{F(rt.pivot)} pos{F(rt.anchoredPosition)} size{F(rt.sizeDelta)} scale{F(rt.localScale)}"
                : "(not a RectTransform)";

            sb.AppendLine($"{indent}{t.name}{(t.gameObject.activeSelf ? "" : " [inactive]")} | {Components(t)} | {geometry}");

            // One continuation line per component that has anything to say about how it LOOKS or what it
            // DRIVES. Emitted only when non-empty, so a plain container node stays a single line and the
            // file does not double in size for nodes with nothing to report.
            foreach (Component c in t.GetComponents<Component>())
            {
                if (c == null) continue;

                string appearance = SafeAppearance(c);
                if (appearance == null) continue;

                sb.AppendLine($"{indent}    +{c.GetType().Name}: {appearance}");
            }

            for (int i = 0; i < t.childCount; i++)
            {
                AppendTree(sb, t.GetChild(i), depth + 1);
            }
        }

        // Component type names are the fastest way to spot what a node actually IS - a LayoutGroup or a
        // ContentSizeFitter on an ancestor means that node's rect is driven and moving it by hand will be
        // fought or ignored, which is exactly the kind of trap the layout engine has to know about.
        private static string Components(Transform t)
        {
            var names = new List<string>();
            foreach (Component c in t.GetComponents<Component>())
            {
                if (c == null) { names.Add("<missing script>"); continue; }
                string n = c.GetType().Name;
                if (n == "RectTransform" || n == "Transform") continue;
                names.Add(n);
            }
            return names.Count == 0 ? "-" : string.Join(",", names.ToArray());
        }

        // ---- appearance --------------------------------------------------------------------------------
        //
        // Everything a reskin needs, and nothing it can be inferred from.
        //
        // The first version of this dumper recorded geometry only. That was enough to design the layout
        // engine and completely useless for theming, for two reasons that are not obvious until you try:
        //
        //   * Without sprite.border you cannot tell whether replacing a sprite will 9-SLICE or STRETCH.
        //     A frame swapped onto a borderless sprite smears into mush at any size but the original.
        //     Worse, Image.type=Sliced on a sprite whose border is all zero silently draws as Simple, so
        //     the type field alone lies. Both are printed, plus an explicit warning when they disagree.
        //
        //   * Without colour you cannot tell that vanilla ships a WHITE sprite and tints it, which Valheim
        //     does constantly. Swap the sprite without reading the tint and the new art comes out stained.
        //
        // Tokens are written as key=value so the file stays greppable: `sprite=`, `color=`, `border=`,
        // `type=` are all searchable, which the geometry-only version was criticised for lacking.
        // Never let one component take the whole dump down.
        //
        // This walks arbitrary components across every mod in the profile and reads properties that were
        // never meant to be touched from outside their own lifecycle. TMP_SubMeshUI is the proof: it is a
        // Graphic, so the blanket `graphic.material` read below reaches it, and its getter dereferences
        // state that does not exist until the submesh has rendered - which on the INACTIVE objects this
        // dumper deliberately includes, it never has. That threw an ArgumentNullException from deep inside
        // TMPro and killed the entire dump at the first inactive text object.
        //
        // A diagnostic that fails completely because one node was awkward is worse than useless, so a throw
        // becomes an annotated line and the walk continues. The annotation is itself a finding.
        private static string SafeAppearance(Component component)
        {
            try
            {
                return Appearance(component);
            }
            catch (Exception ex)
            {
                return $"** reading this component threw {ex.GetType().Name}: {ex.Message} **";
            }
        }

        private static string Appearance(Component component)
        {
            // TMP's auto-generated submesh helpers carry no authored appearance - they exist so a text
            // object can render a second atlas or a fallback font - and they are the one type here whose
            // material getter is known to throw. Nothing about them is themeable, so they are skipped
            // outright rather than merely guarded.
            if (component is TMP_SubMeshUI || component is TMP_SubMesh) return null;

            var parts = new List<string>();

            if (component is Graphic graphic)
            {
                parts.Add("color=" + Hex(graphic.color));

                // Still guarded even after excluding the known offender: any mod's custom Graphic can do
                // the same thing, and a material name is not worth losing a node's other data over.
                try
                {
                    Material material = graphic.material;
                    if (material != null && material.name != "Default UI Material")
                    {
                        parts.Add("material=" + material.name);
                    }
                }
                catch (Exception ex)
                {
                    parts.Add($"material=** threw {ex.GetType().Name} **");
                }
            }

            switch (component)
            {
                case Image image:
                    AppendImage(parts, image);
                    break;

                case RawImage raw:
                    parts.Add("texture=" + (raw.texture != null ? raw.texture.name : "(none)"));
                    parts.Add($"uvRect=({raw.uvRect.x:0.##},{raw.uvRect.y:0.##},{raw.uvRect.width:0.##},{raw.uvRect.height:0.##})");
                    break;

                case TMP_Text tmp:
                    parts.Add("font=" + (tmp.font != null ? tmp.font.name : "(none)"));
                    if (tmp.fontSharedMaterial != null) parts.Add("fontMaterial=" + tmp.fontSharedMaterial.name);
                    parts.Add($"fontSize={tmp.fontSize:0.#}");
                    if (tmp.enableAutoSizing) parts.Add($"autoSize={tmp.fontSizeMin:0.#}-{tmp.fontSizeMax:0.#}");
                    parts.Add($"style={tmp.fontStyle}");
                    parts.Add($"align={tmp.alignment}");
                    parts.Add($"overflow={tmp.overflowMode}");
                    parts.Add("text=" + Sample(tmp.text));
                    break;

                case Text text:
                    parts.Add("font=" + (text.font != null ? text.font.name : "(none)"));
                    parts.Add($"fontSize={text.fontSize}");
                    parts.Add($"style={text.fontStyle}");
                    parts.Add("text=" + Sample(text.text));
                    break;

                // Outline and Shadow are separate components rather than properties, and they are how most
                // vanilla UI text gets its dark edge. A reskin that changes text colour without them looks
                // wrong, so they have to be visible here.
                case Outline outline:
                    parts.Add("effectColor=" + Hex(outline.effectColor));
                    parts.Add($"effectDistance={F(outline.effectDistance)}");
                    break;

                case Shadow shadow:
                    parts.Add("effectColor=" + Hex(shadow.effectColor));
                    parts.Add($"effectDistance={F(shadow.effectDistance)}");
                    break;

                case CanvasGroup group:
                    parts.Add($"alpha={group.alpha:0.##}");
                    parts.Add($"interactable={group.interactable}");
                    parts.Add($"blocksRaycasts={group.blocksRaycasts}");
                    break;

                // Layout DRIVERS. These matter as much to the layout engine as to theming: a node under a
                // LayoutGroup, or carrying a ContentSizeFitter, has its anchoredPosition and sizeDelta
                // rewritten by Unity's layout pass every time the rect is dirtied. Moving such a node by
                // hand is either fought or silently ignored, and until now nothing in this dump said so.
                case LayoutGroup layoutGroup:
                    AppendLayoutGroup(parts, layoutGroup);
                    break;

                case ContentSizeFitter fitter:
                    parts.Add($"horizontalFit={fitter.horizontalFit}");
                    parts.Add($"verticalFit={fitter.verticalFit}");
                    parts.Add("** DRIVES sizeDelta **");
                    break;

                case LayoutElement element:
                    parts.Add($"min=({element.minWidth:0.#},{element.minHeight:0.#})");
                    parts.Add($"preferred=({element.preferredWidth:0.#},{element.preferredHeight:0.#})");
                    parts.Add($"flexible=({element.flexibleWidth:0.#},{element.flexibleHeight:0.#})");
                    parts.Add($"ignoreLayout={element.ignoreLayout}");
                    break;

                case AspectRatioFitter aspect:
                    parts.Add($"aspectMode={aspect.aspectMode}");
                    parts.Add($"aspectRatio={aspect.aspectRatio:0.###}");
                    parts.Add("** DRIVES rect **");
                    break;

                case Selectable selectable:
                    parts.Add($"transition={selectable.transition}");
                    parts.Add($"interactable={selectable.interactable}");
                    if (selectable.transition == Selectable.Transition.ColorTint)
                    {
                        ColorBlock colors = selectable.colors;
                        parts.Add("normal=" + Hex(colors.normalColor));
                        parts.Add("highlighted=" + Hex(colors.highlightedColor));
                        parts.Add("pressed=" + Hex(colors.pressedColor));
                        parts.Add("disabled=" + Hex(colors.disabledColor));
                    }
                    else if (selectable.transition == Selectable.Transition.SpriteSwap)
                    {
                        SpriteState state = selectable.spriteState;
                        parts.Add("highlightedSprite=" + Name(state.highlightedSprite));
                        parts.Add("pressedSprite=" + Name(state.pressedSprite));
                        parts.Add("disabledSprite=" + Name(state.disabledSprite));
                    }
                    break;

                case RectMask2D mask2D:
                    parts.Add($"padding={mask2D.padding}");
                    break;

                case Mask mask:
                    parts.Add($"showMaskGraphic={mask.showMaskGraphic}");
                    break;

                // GuiBar is Valheim's own bar renderer and the reason bars must not be themed: it writes
                // sizeDelta.x on its target every frame, so a Filled sprite does nothing, and its
                // ResetColor() restores a colour cached at Awake, silently reverting any tint.
                case GuiBar bar:
                    parts.Add($"m_width={bar.m_width:0.#}");
                    parts.Add("m_originalColor=" + Hex(bar.m_originalColor));
                    parts.Add($"m_bar={Name(bar.m_bar)}");
                    parts.Add("** writes its bar's sizeDelta.x every frame, and ResetColor() restores m_originalColor - DO NOT THEME **");
                    break;
            }

            return parts.Count == 0 ? null : string.Join(" ", parts.ToArray());
        }

        private static void AppendImage(List<string> parts, Image image)
        {
            Sprite sprite = image.sprite;
            parts.Add("sprite=" + Name(sprite));

            if (image.overrideSprite != null && image.overrideSprite != sprite)
            {
                parts.Add("overrideSprite=" + Name(image.overrideSprite));
            }

            parts.Add($"type={image.type}");

            if (sprite != null)
            {
                Vector4 border = sprite.border;
                parts.Add($"border=({border.x:0.#},{border.y:0.#},{border.z:0.#},{border.w:0.#})");
                parts.Add($"ppu={sprite.pixelsPerUnit:0.#}");
                parts.Add($"spriteRect=({sprite.rect.width:0.#}x{sprite.rect.height:0.#})");
                if (sprite.texture != null) parts.Add("atlas=" + sprite.texture.name);

                // The trap that makes a swapped frame smear: Unity silently downgrades Sliced/Tiled to
                // Simple when the sprite has no border, so `type=Sliced` on its own proves nothing.
                bool wantsBorder = image.type == Image.Type.Sliced || image.type == Image.Type.Tiled;
                if (wantsBorder && border == Vector4.zero)
                {
                    parts.Add("** type wants a border but the sprite has none - draws as Simple **");
                }
            }

            if (image.type == Image.Type.Sliced || image.type == Image.Type.Tiled) parts.Add($"fillCenter={image.fillCenter}");
            if (image.type == Image.Type.Filled) parts.Add($"fillMethod={image.fillMethod} fillAmount={image.fillAmount:0.##}");
            if (image.preserveAspect) parts.Add("preserveAspect=true");
        }

        private static void AppendLayoutGroup(List<string> parts, LayoutGroup group)
        {
            parts.Add($"padding={group.padding.left},{group.padding.bottom},{group.padding.right},{group.padding.top}");
            parts.Add($"childAlignment={group.childAlignment}");

            if (group is HorizontalOrVerticalLayoutGroup hv)
            {
                parts.Add($"spacing={hv.spacing:0.#}");
                parts.Add($"childForceExpand=({hv.childForceExpandWidth},{hv.childForceExpandHeight})");
                parts.Add($"childControlSize=({hv.childControlWidth},{hv.childControlHeight})");
            }
            else if (group is GridLayoutGroup grid)
            {
                parts.Add($"cellSize={F(grid.cellSize)}");
                parts.Add($"spacing={F(grid.spacing)}");
                parts.Add($"constraint={grid.constraint}/{grid.constraintCount}");
            }

            parts.Add("** DRIVES its children's anchoredPosition **");
        }

        // The dump is read as much by grep as by eye, so a colour is one token rather than four floats.
        private static string Hex(Color c)
        {
            Color32 c32 = c;
            return $"#{c32.r:X2}{c32.g:X2}{c32.b:X2}{c32.a:X2}";
        }

        private static string Name(UnityEngine.Object o) => o != null ? o.name : "(none)";

        // Enough of a string to recognise the widget, never enough to bloat the file or leak a whole chat
        // log into a diagnostic someone is about to paste in a bug report.
        private static string Sample(string s)
        {
            if (string.IsNullOrEmpty(s)) return "\"\"";

            s = s.Replace("\n", "\\n").Replace("\r", "");
            if (s.Length > 48) s = s.Substring(0, 48) + "...";
            return "\"" + s + "\"";
        }

        private static string F(Vector2 v) => $"({v.x:0.##},{v.y:0.##})";
        private static string F(Vector3 v) => $"({v.x:0.##},{v.y:0.##},{v.z:0.##})";

        private static string HierarchyPath(Transform t)
        {
            var parts = new List<string>();
            while (t != null)
            {
                parts.Insert(0, t.name);
                t = t.parent;
            }
            return string.Join("/", parts.ToArray());
        }
    }
}
