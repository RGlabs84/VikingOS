// VikingOS's MENU SCENE in the game (0.13.0): builds a menu pack's replacement scene behind the main menu and the character select, from the
// owner's answers on the scene-API page (2026-12-13). The piece lists are MenuSceneFile.cs; the pack's other pieces are MainMenuPack.cs.
//
// HOW A PIECE IS PLACED WITH NO WORLD. The menu has no ZNetScene (1.0.32): its ObjectDB holds the build tools, whose piece tables reach every
// build piece, vanilla and modded (VALtima's menu scene found the same, 2026-10). Valheim's own placement ghost (Player.SetupPlacementGhost,
// Player.cs:3467-3600) instantiates a piece with ZNetView.m_forceDisableInit and then strips joints, rigidbodies, lights and scripts. This is
// stricter: each piece is instantiated under an INACTIVE parent, so no game script's Awake ever runs, and before the parent is switched on
// every MonoBehaviour that is not Unity's own is destroyed (the game's, a mod's), with every Joint and Rigidbody, and every Collider is
// switched off. What stays is Unity's: renderers, LOD groups, lights, particles, animators. A fireplace is lit as its own children show it
// (Fireplace.m_enabledObject and the high/low flames). The same strip runs on an asset bundle's prefab, so a bundle carries data, never code.
//
// WHERE. The scene's origin goes at Valheim's character spot (FejdStartup.m_characterPreviewPoint), moved by the pack's sceneOffset and turned
// by its sceneYaw; Valheim's ground, sea and sky stay (the owner's answer). Valheim's own props whose bounds meet the scene's are hidden (named
// in the log). The camera follows FejdStartup.m_cameraMarkerMain (FejdStartup.UpdateCamera, :2624-2646), so the scene moves that marker, and the
// character select's (m_cameraMarkerCharacter, m_characterPreviewPoint) when the scene names them. FejdStartup.Start calls SetupGui before
// SetupObjectDB (:429-432), so the scene is built from a Start postfix, a frame later.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BarrkUI.Configuration;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BarrkUI.MenuPack
{
    internal static class MenuSceneHost
    {
        internal const string RootName = "VikingOS menu scene";
        internal const string MarkerCamera = "VikingOS Camera", MarkerCharacterCamera = "VikingOS Character Camera", MarkerCharacterPoint = "VikingOS Character Point";
        private const int PerFrame = 150;

        // what was done, for the log and the client test's phase MS
        internal static GameObject Root;
        internal static int Placed, Missing, Stripped, MissingScripts;
        // for the client test's comparison picture of Valheim's own menu: what was hidden, and where Valheim's camera stood
        internal static readonly List<Behaviour> HiddenBehaviours = new List<Behaviour>();
        internal static readonly List<Renderer> HiddenRenderers = new List<Renderer>();
        internal static Vector3 ValheimCameraAt;
        internal static Quaternion ValheimCameraRot;
        internal static bool BundlePlaced, Done, CameraMoved, CharacterMoved;
        internal static readonly List<string> MissingNames = new List<string>(), HiddenProps = new List<string>();
        internal static Bounds SceneBounds;
        // what the scene takes up: each piece's own meshes, each of the bundle's meshes (never particles, trails or lights, whose bounds can
        // reach far past the scene: the first example run's one box over everything was 176 x 241 m for an 18 m yard)
        internal static readonly List<Bounds> Footprints = new List<Bounds>();
        private static readonly Dictionary<string, AssetBundle> Bundles = new Dictionary<string, AssetBundle>(StringComparer.OrdinalIgnoreCase);

        private static void Log(string s) => Plugin.Log.LogInfo("[menu scene] " + s);

        [HarmonyPatch(typeof(FejdStartup), "Start")]
        internal static class StartPatch
        {
            private static void Postfix(FejdStartup __instance)
            {
                MenuPackFile p = MainMenuPack.Current();
                if (p == null || (p.Scene == null && p.SceneBundle == null) || __instance == null || Root != null) return;
                __instance.StartCoroutine(Build(__instance, p));
            }
        }

        private static IEnumerator Build(FejdStartup fs, MenuPackFile p)
        {
            yield return null;   // after SetupObjectDB and every mod's piece registration on it
            float began = Time.realtimeSinceStartup;
            // each menu visit builds its own (the start scene is loaded again after a world, and the old scene went with it)
            Placed = Missing = Stripped = MissingScripts = 0;
            BundlePlaced = Done = CameraMoved = CharacterMoved = false;
            MissingNames.Clear(); HiddenProps.Clear(); HiddenRenderers.Clear(); HiddenBehaviours.Clear(); Footprints.Clear();
            int cap = ConfigManager.menuSceneCap != null ? Mathf.Max(0, ConfigManager.menuSceneCap.Value) : 10000;
            MenuSceneFile scene = p.Scene != null ? MenuSceneFile.Read(p.Scene, cap, Log) : null;
            Quaternion yaw = Quaternion.Euler(0f, p.SceneYaw, 0f);
            Vector3 origin = fs.m_characterPreviewPoint.position + new Vector3(p.SceneOffset[0], p.SceneOffset[1], p.SceneOffset[2]);
            Root = new GameObject(RootName);
            Root.SetActive(false);
            Root.transform.SetPositionAndRotation(origin, yaw);
            var pieces = new GameObject("Pieces");
            pieces.transform.SetParent(Root.transform, false);

            if (scene != null && scene.Pieces.Count > 0)
            {
                Dictionary<string, GameObject> index = PieceIndex();
                Log($"{index.Count} build piece(s) can be placed at the menu (the build tools' piece tables)");
                int n = 0;
                foreach (ScenePiece sp in scene.Pieces)
                {
                    if (!index.TryGetValue(sp.Prefab, out GameObject prefab))
                    {
                        Missing++;
                        if (!MissingNames.Contains(sp.Prefab) && MissingNames.Count < 20) MissingNames.Add(sp.Prefab);
                        continue;
                    }
                    try { Place(prefab, sp, pieces.transform); Placed++; }
                    catch (Exception e) { Missing++; Plugin.Log.LogWarning($"[menu scene] {sp.Prefab}: {e.Message}"); }
                    if (++n % PerFrame == 0) yield return null;
                }
                if (Missing > 0) Log($"{Missing} piece(s) not placed: no such build piece here (a mod not installed?): {string.Join(", ", MissingNames.ToArray())}");
            }

            GameObject bundleRoot = null;
            if (p.SceneBundle != null)
            {
                // a bundle is loaded once per session and kept: the menu is built again after every world (the start scene loads again),
                // and Unity refuses a second load of a bundle still loaded (the new-features run 20261213-212753's one error line)
                if (!Bundles.TryGetValue(p.SceneBundle, out AssetBundle loaded) || loaded == null)
                {
                    AssetBundleCreateRequest req = AssetBundle.LoadFromFileAsync(p.SceneBundle);
                    yield return req;
                    loaded = req.assetBundle;
                    if (loaded != null) Bundles[p.SceneBundle] = loaded;
                }
                try { bundleRoot = PlaceBundle(loaded, p, Root.transform); }
                catch (Exception e) { Plugin.Log.LogWarning($"[menu scene] the bundle {Path.GetFileName(p.SceneBundle)} failed, no bundle: {e.Message}"); }
            }

            // 0.14.1, the living scene: its own land, the game's own trees and rocks
            bool land = false;
            GameObject props = null;
            if (scene != null && scene.Living)
            {
                if (scene.Ground != null)
                    try { land = MenuLiveScene.BuildGround(scene.Ground, Root.transform); }
                    catch (Exception e) { Plugin.Log.LogWarning($"[menu scene] the land: {e.Message}"); }
                props = new GameObject("Props");
                props.transform.SetParent(Root.transform, false);
                yield return MenuLiveScene.PlaceProps(scene.Props, props.transform, Place);
            }

            if (Placed == 0 && bundleRoot == null && !land && MenuLiveScene.Props == 0)
            {
                Log("nothing to show: Valheim's own scene stays");
                UnityEngine.Object.Destroy(Root);
                Root = null;
                yield break;
            }

            try
            {
                Root.SetActive(true);
                if (Placed > 0) StaticBatchingUtility.Combine(pieces);   // pieces never move: fewer draw calls (never the bundle: it may animate)
                SceneBounds = Footprint(pieces, bundleRoot != null ? bundleRoot : props);
                HideValheimProps(fs);
                Markers(fs, p, scene, bundleRoot, yaw, origin);
                if (scene != null && (scene.Living || scene.View != null))
                {
                    var drive = Root.AddComponent<MenuLiveScene.Driver>();
                    drive.Fs = fs; drive.View = scene.View; drive.Man = scene.Viking;
                    MenuLiveScene.PlaceBirds(scene.Birds, Root.transform, drive);
                    if (scene.Viking != null)
                        try { drive.Viking = MenuLiveScene.PlaceViking(fs, scene.Viking, p, Root.transform); }
                        catch (Exception e) { Plugin.Log.LogWarning($"[menu scene] the Viking: {e}"); }
                    drive.Begin();
                }
                if (!p.SceneOcclusion)
                {
                    // the start screen's own camera only: the game in a world has another one, and the player's setting is not touched
                    var corner = fs.m_mainCamera.GetComponentInChildren<AmplifyOcclusionEffect>(true);
                    if (corner != null) corner.enabled = false;
                    Log($"corner shadows (ambient occlusion) {(corner != null ? "off for this scene" : "not found on the menu's camera")}");
                }
                Done = true;
                if (MissingScripts > 0) Log($"{MissingScripts} component(s) name a script this game does not have (left inert: a missing script never runs)");
                Log($"built in {Time.realtimeSinceStartup - began:0.00} s: {Placed} piece(s), bundle {(BundlePlaced ? "yes" : "no")}, {Stripped} script(s) removed, " +
                    $"bounds centre {SceneBounds.center} size {SceneBounds.size}; Valheim's props hidden: {(HiddenProps.Count > 0 ? string.Join(", ", HiddenProps.Distinct().ToArray()) : "none")}");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[menu scene] failed, Valheim's own scene stays: {e}");
                if (Root != null) UnityEngine.Object.Destroy(Root);
                Root = null;
            }
        }

        // every build piece the menu's ObjectDB can reach: each item's piece table (hammer, hoe, cultivator, and the modded tools)
        internal static Dictionary<string, GameObject> PieceIndex()
        {
            var index = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            if (ObjectDB.instance == null) return index;
            foreach (GameObject item in ObjectDB.instance.m_items)
            {
                PieceTable table = item != null ? item.GetComponent<ItemDrop>()?.m_itemData?.m_shared?.m_buildPieces : null;
                if (table == null) continue;
                foreach (GameObject piece in table.m_pieces)
                    if (piece != null && !index.ContainsKey(piece.name)) index[piece.name] = piece;
            }
            return index;
        }

        private static void Place(GameObject prefab, ScenePiece sp, Transform parent)
        {
            GameObject go = UnityEngine.Object.Instantiate(prefab, parent, false);   // the parent is inactive: no Awake runs
            go.name = prefab.name;
            go.transform.localPosition = new Vector3(sp.Position[0], sp.Position[1], sp.Position[2]);
            go.transform.localRotation = Normal(sp.Rotation);
            go.transform.localScale = new Vector3(sp.Scale[0], sp.Scale[1], sp.Scale[2]);
            foreach (Fireplace f in go.GetComponentsInChildren<Fireplace>(true)) LightFire(f, sp.Lit);
            Strip(go);
        }

        private static Quaternion Normal(float[] q)
        {
            var r = new Quaternion(q[0], q[1], q[2], q[3]);
            float m = Mathf.Sqrt(r.x * r.x + r.y * r.y + r.z * r.z + r.w * r.w);
            return m < 0.0001f ? Quaternion.identity : new Quaternion(r.x / m, r.y / m, r.z / m, r.w / m);
        }

        // a fire as its own children show it, the way Fireplace.UpdateFireplace sets them when it burns (dry, full)
        private static void LightFire(Fireplace f, bool lit)
        {
            if (f.m_enabledObject != null) f.m_enabledObject.SetActive(lit);
            if (f.m_enabledObjectHigh != null) f.m_enabledObjectHigh.SetActive(lit);
            if (f.m_enabledObjectLow != null) f.m_enabledObjectLow.SetActive(false);
            if (f.m_fullObject != null) f.m_fullObject.SetActive(lit);
            if (f.m_halfObject != null) f.m_halfObject.SetActive(false);
            if (f.m_emptyObject != null) f.m_emptyObject.SetActive(!lit);
        }

        internal static bool IsUnity(Type t)
        {
            string a = t.Assembly.GetName().Name;
            return a.StartsWith("UnityEngine", StringComparison.Ordinal) || a.StartsWith("Unity.", StringComparison.Ordinal);
        }

        // data only: every script that is not Unity's own goes (the game's, a mod's, a bundle's), and nothing moves by physics or blocks
        internal static void Strip(GameObject go)
        {
            foreach (Joint j in go.GetComponentsInChildren<Joint>(true)) UnityEngine.Object.DestroyImmediate(j);
            foreach (Rigidbody r in go.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(r);
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (Camera c in go.GetComponentsInChildren<Camera>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (AudioListener l in go.GetComponentsInChildren<AudioListener>(true)) UnityEngine.Object.DestroyImmediate(l);
            // a component whose script is missing (a bundle naming a type the game does not have) is a null MonoBehaviour: Unity never runs
            // it, it holds no code; it is left as it is, counted, and named in one log line for the whole scene
            foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true)) if (mb == null) MissingScripts++;
            for (int pass = 0; pass < 3; pass++)   // a script another one requires goes on a later pass
            {
                bool left = false;
                foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null || IsUnity(mb.GetType())) continue;
                    try { UnityEngine.Object.DestroyImmediate(mb); Stripped++; }
                    catch { left = true; }
                }
                if (!left) break;
            }
        }

        // the bundle's prefab: scenePrefab, or the bundle's only (first) GameObject; placed at the origin, stripped like a piece
        private static GameObject PlaceBundle(AssetBundle bundle, MenuPackFile p, Transform parent)
        {
            if (bundle == null) { Log($"{Path.GetFileName(p.SceneBundle)} is not an asset bundle this game can read (built with Unity 6000.0.x? see the log above): no bundle"); return null; }
            GameObject prefab = p.ScenePrefab.Length > 0 ? bundle.LoadAsset<GameObject>(p.ScenePrefab) : bundle.LoadAllAssets<GameObject>().FirstOrDefault();
            if (prefab == null)
            {
                Log($"the bundle has no prefab {(p.ScenePrefab.Length > 0 ? "\"" + p.ScenePrefab + "\"" : "at all")} (it holds: {string.Join(", ", bundle.GetAllAssetNames().Take(10).ToArray())}): no bundle");
                return null;
            }
            GameObject go = UnityEngine.Object.Instantiate(prefab, parent, false);
            go.name = "Bundle " + prefab.name;
            if (p.SceneTextures.Count + p.SceneValues.Count > 0) Textures(go, p);
            int before = Stripped;
            Strip(go);
            BundlePlaced = true;
            Log($"bundle {Path.GetFileName(p.SceneBundle)}: \"{prefab.name}\" placed ({go.GetComponentsInChildren<Renderer>(true).Length} renderer(s), " +
                $"{go.GetComponentsInChildren<Animator>(true).Length} animator(s), {Stripped - before} script(s) removed: a bundle carries data, never code)");
            return go;
        }

        // the pack's own pictures in the bundle's materials (0.14.0): each named slot (_MainTex, a shader's own) of every material that has it, with
        // the wrap and filter settings of the picture it takes the place of. So one bundle can serve several scenes.
        internal static int TexturesSet;
        private static void Textures(GameObject go, MenuPackFile p)
        {
            TexturesSet = 0;
            var own = new Dictionary<Material, Material>();                 // a copy each: the bundle's own materials stay as they are
            var pictures = p.SceneTextures.ToDictionary(t => t.Key, t => MenuPackFile.LoadTexture(t.Value, Log));
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    if (!own.TryGetValue(mats[i], out Material copy)) own[mats[i]] = copy = new Material(mats[i]);
                    foreach (KeyValuePair<string, Texture2D> t in pictures)
                    {
                        if (t.Value == null || !copy.HasTexture(t.Key)) continue;
                        Texture old = copy.GetTexture(t.Key);
                        if (old != null && old != t.Value) { t.Value.wrapModeU = old.wrapModeU; t.Value.wrapModeV = old.wrapModeV; t.Value.filterMode = old.filterMode; }
                        copy.SetTexture(t.Key, t.Value);
                        TexturesSet++;
                    }
                    foreach (KeyValuePair<string, float> v in p.SceneValues) if (copy.HasFloat(v.Key)) copy.SetFloat(v.Key, v.Value);
                    mats[i] = copy;
                }
                r.sharedMaterials = mats;
            }
            string[] unused = pictures.Keys.Where(k => !own.Keys.Any(m => m.HasTexture(k))).Concat(p.SceneValues.Keys.Where(k => !own.Keys.Any(m => m.HasFloat(k)))).ToArray();
            Log($"{pictures.Count(t => t.Value != null)} of the pack's pictures in the bundle's materials ({TexturesSet} place(s)), {p.SceneValues.Count} number(s)" + (unused.Length > 0 ? $"; no material has {string.Join(", ", unused)}" : ""));
        }

        private static bool IsMesh(Renderer r) => r is MeshRenderer || r is SkinnedMeshRenderer;

        // the footprints (one per piece, one per bundle mesh) and the box round them all, from meshes only
        private static Bounds Footprint(GameObject pieces, GameObject bundle)
        {
            foreach (Transform piece in pieces.transform)
            {
                Renderer[] rs = piece.GetComponentsInChildren<Renderer>().Where(IsMesh).ToArray();
                if (rs.Length == 0) continue;
                Bounds b = rs[0].bounds;
                foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                Footprints.Add(b);
            }
            if (bundle != null) foreach (Renderer r in bundle.GetComponentsInChildren<Renderer>().Where(IsMesh)) Footprints.Add(r.bounds);
            if (Footprints.Count == 0) return new Bounds(Root.transform.position, Vector3.one * 4f);
            Bounds all = Footprints[0];
            foreach (Bounds b in Footprints) all.Encapsulate(b);
            return all;
        }

        // Valheim's own props inside the scene's area (its campfire, its stones; the owner's answer: "its own props ... are hidden") are hidden:
        // the area is the box round the scene's MESHES (never particles or lights: run 20261213-203719's box over every renderer was 176 x 241 m
        // for an 18 m yard), 2 m round it; hiding only under each piece (run 20261213-204543) left Valheim's campfire burning in the open yard.
        // Its ground, sea and sky stay (anything larger than 80 m, or named like ground, water or sky), and so does a character (the menu's
        // preview character stands at Valheim's spot, which is the scene's origin)
        private static void HideValheimProps(FejdStartup fs)
        {
            Bounds near = SceneBounds;
            near.Expand(4f);   // 2 m on every side
            bool Meets(Bounds b) => near.Intersects(b);
            bool Spared(Transform t) => t.GetComponentInParent<Character>(true) != null || (fs.m_playerInstance != null && t.IsChildOf(fs.m_playerInstance.transform));
            foreach (GameObject top in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (top == Root || top == fs.gameObject || top.GetComponentInChildren<Canvas>(true) != null && top.GetComponentInChildren<Renderer>(true) == null) continue;
                foreach (Renderer r in top.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled || r.transform.IsChildOf(Root.transform) || r.transform.IsChildOf(fs.m_mainCamera.transform)) continue;
                    if (r.bounds.size.x > 80f || r.bounds.size.z > 80f || Ground(r.transform) || Spared(r.transform)) continue;
                    if (!Meets(r.bounds)) continue;
                    r.enabled = false;
                    HiddenRenderers.Add(r);
                    HiddenProps.Add(top.name + "/" + r.name);
                }
                foreach (Light l in top.GetComponentsInChildren<Light>())
                    if (l.type != LightType.Directional && Meets(new Bounds(l.transform.position, Vector3.one)) && !l.transform.IsChildOf(Root.transform) && !Spared(l.transform)) { l.enabled = false; HiddenBehaviours.Add(l); HiddenProps.Add(top.name + "/" + l.name + " (light)"); }
                foreach (AudioSource a in top.GetComponentsInChildren<AudioSource>())
                    if (Meets(new Bounds(a.transform.position, Vector3.one)) && !a.transform.IsChildOf(Root.transform) && !Spared(a.transform)) { a.enabled = false; HiddenBehaviours.Add(a); }
            }
        }

        private static bool Ground(Transform t)
        {
            for (; t != null; t = t.parent)
            {
                string n = t.name.ToLowerInvariant();
                if (n.Contains("terrain") || n.Contains("ground") || n.Contains("water") || n.Contains("ocean") || n.Contains("sea") || n.Contains("sky") || n.Contains("cloud")) return true;
            }
            return false;
        }

        // the camera spots: the pack's own, else the bundle's marker objects, else the scene file's, else a view of the whole scene
        private static void Markers(FejdStartup fs, MenuPackFile p, MenuSceneFile scene, GameObject bundle, Quaternion yaw, Vector3 origin)
        {
            ValheimCameraAt = fs.m_cameraMarkerMain.position;
            ValheimCameraRot = fs.m_cameraMarkerMain.rotation;
            Transform Marker(string name) => bundle != null ? bundle.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name) : null;
            bool main = Spot(fs.m_cameraMarkerMain, p.Camera ?? scene?.Camera, Marker(MarkerCamera), yaw, origin);
            if (!main)
            {
                // nothing named: look at the scene's middle from in front of it and a little above
                Vector3 c = SceneBounds.center, e = SceneBounds.extents;
                Vector3 at = c + yaw * new Vector3(0f, Mathf.Max(2f, e.y * 0.6f), -Mathf.Max(8f, Mathf.Max(e.x, e.z) * 2.2f));
                fs.m_cameraMarkerMain.SetPositionAndRotation(at, Quaternion.LookRotation(c - at));
                Log("no camera named: looking at the scene from in front of it");
            }
            CameraMoved = true;
            fs.m_mainCamera.transform.SetPositionAndRotation(fs.m_cameraMarkerMain.position, fs.m_cameraMarkerMain.rotation);   // no flight from Valheim's spot
            bool cam = Spot(fs.m_cameraMarkerCharacter, p.CharacterCamera ?? scene?.CharacterCamera, Marker(MarkerCharacterCamera), yaw, origin);
            bool point = Spot(fs.m_characterPreviewPoint, p.CharacterPoint ?? scene?.CharacterPoint, Marker(MarkerCharacterPoint), yaw, origin);
            CharacterMoved = cam || point;
            // the menu's preview character was made before the scene (it stands on the main menu too): it goes to the new spot
            if (point && fs.m_playerInstance != null)
                fs.m_playerInstance.transform.SetPositionAndRotation(fs.m_characterPreviewPoint.position, fs.m_characterPreviewPoint.rotation);
            Log($"camera at {fs.m_cameraMarkerMain.position}; the character select {(CharacterMoved ? $"moved (camera {(cam ? "set" : "Valheim's")}, spot {(point ? "set" : "Valheim's")})" : "keeps Valheim's spot")}");
        }

        private static bool Spot(Transform marker, SceneSpot spot, Transform bundleMarker, Quaternion yaw, Vector3 origin)
        {
            if (marker == null) return false;
            if (spot != null)
            {
                Vector3 pos = origin + yaw * new Vector3(spot.Position[0], spot.Position[1], spot.Position[2]);
                Quaternion rot = spot.Rotation != null ? yaw * Normal(spot.Rotation)
                    : spot.LookAt != null ? Quaternion.LookRotation((origin + yaw * new Vector3(spot.LookAt[0], spot.LookAt[1], spot.LookAt[2])) - pos)
                    : marker.rotation;
                marker.SetPositionAndRotation(pos, rot);
                return true;
            }
            if (bundleMarker != null) { marker.SetPositionAndRotation(bundleMarker.position, bundleMarker.rotation); return true; }
            return false;
        }

        // ---- vikingos_menuscene: build in a world, then save what stands around you as a menu scene

        internal static void RegisterCommand()
        {
            new Terminal.ConsoleCommand("vikingos_menuscene",
                "[save <radius> | character] - VikingOS: save the build pieces around you, and your view, as the menu pack's scene; 'character' saves where the character select stands and looks",
                args =>
                {
                    try { args.Context.AddString(Command(args.Args)); }
                    catch (Exception e) { args.Context.AddString("vikingos_menuscene: " + e.Message); }
                });
        }

        private static string Command(string[] a)
        {
            Player me = Player.m_localPlayer;
            if (me == null || GameCamera.instance == null) return "vikingos_menuscene: in a world only.";
            if (!ZNet.IsSinglePlayer && (ZNet.instance == null || !ZNet.instance.LocalPlayerIsAdminOrHost())) return "vikingos_menuscene: single-player, or an admin on a server.";
            string folder = Path.Combine(Path.Combine(BepInEx.Paths.ConfigPath, "VikingOS"), "MenuPack");
            string file = Path.Combine(folder, "scene.json");
            Directory.CreateDirectory(folder);
            string verb = a.Length > 1 ? a[1].ToLowerInvariant() : "";
            Transform cam = GameCamera.instance.transform;
            if (verb == "save")
            {
                float radius = 30f;
                if (a.Length > 2 && !float.TryParse(a[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out radius)) return "vikingos_menuscene save <radius in metres, 5 to 200>";
                radius = Mathf.Clamp(radius, 5f, 200f);
                Vector3 at = me.transform.position;
                var list = new List<ScenePiece>();
                foreach (Piece piece in Piece.s_allPieces)
                {
                    if (piece == null) continue;
                    Vector3 d = piece.transform.position - at;
                    if (new Vector2(d.x, d.z).magnitude > radius) continue;
                    Fireplace f = piece.GetComponent<Fireplace>();
                    Quaternion r = piece.transform.rotation;
                    Vector3 s = piece.transform.localScale;
                    list.Add(new ScenePiece
                    {
                        Prefab = MenuSceneFile.PrefabName(piece.gameObject.name), Position = new[] { d.x, d.y, d.z },
                        Rotation = new[] { r.x, r.y, r.z, r.w }, Scale = new[] { s.x, s.y, s.z }, Lit = f == null || f.IsBurning()
                    });
                }
                JObject old = File.Exists(file) ? JObject.Parse(File.ReadAllText(file)) : null;
                string json = MenuSceneFile.ToJson("Saved " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"), Rel(cam, at), SceneSpot.Parse(old?["characterCamera"]), SceneSpot.Parse(old?["characterPoint"]), list);
                JObject j = JObject.Parse(json);
                j["savedAt"] = new JArray(at.x, at.y, at.z);   // where the origin was, for 'character' later
                File.WriteAllText(file, j.ToString(Newtonsoft.Json.Formatting.Indented));
                string pack = EnsurePack(folder);
                return $"vikingos_menuscene: {list.Count} piece(s) within {radius:0} m and your view saved to {file}{pack}. The menu shows it at the next start.";
            }
            if (verb == "character")
            {
                if (!File.Exists(file)) return "vikingos_menuscene: save a scene first (vikingos_menuscene save).";
                JObject j = JObject.Parse(File.ReadAllText(file));
                float[] o = SceneSpot.Floats(j["savedAt"], 3);
                if (o == null) return "vikingos_menuscene: this scene.json has no savedAt (it was not saved by this command).";
                Vector3 at = new Vector3(o[0], o[1], o[2]);
                j["characterCamera"] = Rel(cam, at).ToJson();
                Vector3 p = me.transform.position - at; Quaternion r = me.transform.rotation;
                j["characterPoint"] = new SceneSpot { Position = new[] { p.x, p.y, p.z }, Rotation = new[] { r.x, r.y, r.z, r.w } }.ToJson();
                File.WriteAllText(file, j.ToString(Newtonsoft.Json.Formatting.Indented));
                return "vikingos_menuscene: the character select's spot (where you stand) and view (your camera) saved.";
            }
            return "vikingos_menuscene save [radius]: the build pieces within the radius (30 m) and your view become the menu's scene; vikingos_menuscene character: where you stand and look becomes the character select's.";
        }

        private static SceneSpot Rel(Transform t, Vector3 at)
        {
            Vector3 p = t.position - at; Quaternion r = t.rotation;
            return new SceneSpot { Position = new[] { p.x, p.y, p.z }, Rotation = new[] { r.x, r.y, r.z, r.w } };
        }

        // a pack file beside the scene: made when there is none, given "scene" when it has none; nothing else in it is changed
        private static string EnsurePack(string folder)
        {
            string path = Path.Combine(folder, MenuPackFile.FileName);
            if (!File.Exists(path))
            {
                File.WriteAllText(path, new JObject { ["apiVersion"] = MenuPackFile.ApiVersion, ["name"] = "My menu scene", ["scene"] = "scene.json" }.ToString(Newtonsoft.Json.Formatting.Indented));
                return " (and a vikingos-menu.json naming it)";
            }
            JObject j = JObject.Parse(File.ReadAllText(path));
            if (j["scene"] != null) return "";
            j["scene"] = "scene.json";
            File.WriteAllText(path, j.ToString(Newtonsoft.Json.Formatting.Indented));
            return " (and \"scene\": \"scene.json\" added to your vikingos-menu.json)";
        }
    }
}
