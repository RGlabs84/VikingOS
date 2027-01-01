// VikingOS's LIVING MENU SCENE (0.14.1, the owner, 1 Jan 2027: "a full 3d scene for the start menu", "a real scene like the game would have, not a
// frozen picture", "should be an in game rendering", "we did it in valtima", "the character on first load, generic viking, second load, its their
// new dawn viking"). What scene.json may hold besides its pieces, all drawn by the game itself:
//   ground   the scene's own land (a .bin beside the file) in Valheim's own terrain shader, as VALtima's MenuScene.BuildGround found it: a mesh with
//            the biomes' vertex colours, a copy of the menu island's Heightmap material, its paint as _ClearedMaskTex, and the tile's own property
//            block (a renderer without _LodHideDistance draws nothing)
//   props    any of the game's own prefabs by name: trees, rocks, birds. The menu has no ZNetScene, but every prefab is a soft-referenced asset;
//            SoftRef/manifest_extended in the game's own folder names each one's id, and the game's own loader loads it with what it needs
//   viking   the game's own Viking (FejdStartup.m_playerPrefab, as the character select makes its preview) in the scene's gear; with "own": true
//            he is the player's own after the first visit to a server with this pack: MenuHero keeps the look, not the character
//   view     the sun, the fog and the wind (the game's own MenuScene component carries them), the menu's blur off, a slow sway of the camera
// A scene carries data, never code: props are stripped like pieces (MenuSceneHost.Strip).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using SoftReferenceableAssets;
using UnityEngine;
using UnityEngine.Rendering;

namespace BarrkUI.MenuPack
{
    internal static class MenuLiveScene
    {
        internal static int Props, PropsMissing, GroundPoints;
        internal static string HeroIs = "none";
        internal static readonly List<string> MissingNames = new List<string>();
        private static void Log(string s) => Plugin.Log.LogInfo("[menu scene] " + s);

        // ---- the game's own prefabs by name -----------------------------------------------------------------------------------------------------

        private static readonly Dictionary<string, SoftReference<GameObject>> Loaded = new Dictionary<string, SoftReference<GameObject>>(StringComparer.Ordinal);

        // Valheim's loader knows only the prefabs the game itself asks for by reference; the rest (every tree and rock) it takes in when told so before
        // it starts, as Jotunn does. Called from the plugin's Awake, only for a player whose menu pack has a scene
        internal static void KnowEverything()
        {
            try
            {
                if (Application.isBatchMode || MainMenuPack.Current()?.Scene == null) return;
                if (Runtime.s_assetLoader != null) { Log("the game's asset loader runs already: props only if another mod opened its list"); return; }
                Runtime.MakeAllAssetsLoadable();
            }
            catch (Exception e) { Plugin.Log.LogWarning("[menu scene] the game's asset list stays closed, no props: " + e.Message); }
        }

        // the ids of these names out of the game's own list ("- asset ID: <hex>", "bundle: <x>", "path in bundle: Assets/.../<name>.prefab")
        private static Dictionary<string, string> Ids(HashSet<string> names)
        {
            var found = new Dictionary<string, string>(StringComparer.Ordinal);
            string list = Path.Combine(Application.streamingAssetsPath, "SoftRef", "manifest_extended");
            if (!File.Exists(list)) { Log("the game's asset list is not there: no props"); return found; }
            string id = "";
            foreach (string raw in File.ReadLines(list))
            {
                string line = raw.Trim();
                if (line.StartsWith("- asset ID: ", StringComparison.Ordinal)) { id = line.Substring(12).Trim(); continue; }
                if (!line.StartsWith("path in bundle: ", StringComparison.Ordinal) || !line.EndsWith(".prefab", StringComparison.Ordinal)) continue;
                int cut = line.LastIndexOf('/');
                string name = line.Substring(cut + 1, line.Length - cut - 8);
                if (names.Contains(name) && !found.ContainsKey(name)) found[name] = id;
                if (found.Count == names.Count) break;
            }
            return found;
        }

        // loads what is asked and keeps it for the session: the menu is built again after every world
        private static void Load(IEnumerable<string> names)
        {
            var want = new HashSet<string>(names.Where(n => !Loaded.ContainsKey(n)), StringComparer.Ordinal);
            if (want.Count == 0) return;
            foreach (KeyValuePair<string, string> k in Ids(want))
            {
                try
                {
                    if (!AssetID.TryParse(k.Value, out AssetID id)) continue;
                    var r = new SoftReference<GameObject>(id);
                    r.Load();
                    if (r.Asset != null) Loaded[k.Key] = r;
                }
                catch (Exception e) { Plugin.Log.LogWarning($"[menu scene] {k.Key}: {e.Message}"); }
            }
        }

        internal static IEnumerator PlaceProps(List<ScenePiece> props, Transform parent, Action<GameObject, ScenePiece, Transform> place)
        {
            Props = PropsMissing = 0;
            MissingNames.Clear();
            Load(props.Select(p => p.Prefab).Distinct());
            yield return null;
            int n = 0;
            foreach (ScenePiece sp in props)
            {
                if (!Loaded.TryGetValue(sp.Prefab, out SoftReference<GameObject> r) || r.Asset == null)
                {
                    PropsMissing++;
                    if (!MissingNames.Contains(sp.Prefab)) MissingNames.Add(sp.Prefab);
                    continue;
                }
                try
                {
                    place(r.Asset, sp, parent);
                    Props++;
                    // the menu looks over a whole valley from one spot: a tree's last, simplest shape stays however small it gets
                    foreach (LODGroup g in parent.GetChild(parent.childCount - 1).GetComponentsInChildren<LODGroup>(true))
                    {
                        LOD[] l = g.GetLODs();
                        if (l.Length == 0) continue;
                        l[l.Length - 1].screenRelativeTransitionHeight = 0.0005f;
                        g.SetLODs(l);
                    }
                }
                catch (Exception e) { PropsMissing++; Plugin.Log.LogWarning($"[menu scene] {sp.Prefab}: {e.Message}"); }
                if (++n % 60 == 0) yield return null;
            }
            Log($"{Props} of the game's own props placed{(PropsMissing > 0 ? $", {PropsMissing} not ({string.Join(", ", MissingNames.ToArray())})" : "")}");
        }

        internal static void PlaceBirds(List<SceneBirds> birds, Transform root, Driver drive)
        {
            if (birds.Count == 0) return;
            Load(birds.Select(b => b.Prefab).Distinct());
            foreach (SceneBirds b in birds)
            {
                if (!Loaded.TryGetValue(b.Prefab, out SoftReference<GameObject> r) || r.Asset == null) { Log($"no bird \"{b.Prefab}\""); continue; }
                for (int i = 0; i < b.Count; i++)
                {
                    var perch = new GameObject("Bird");
                    perch.SetActive(false);
                    perch.transform.SetParent(root, false);
                    GameObject go = UnityEngine.Object.Instantiate(r.Asset, perch.transform, false);
                    go.transform.localPosition = Vector3.zero;
                    go.transform.localRotation = Quaternion.identity;
                    go.transform.localScale = Vector3.one * b.Size;
                    var wings = go.GetComponent<RandomFlyingBird>();
                    if (wings != null) { if (wings.m_flyingModel != null) wings.m_flyingModel.SetActive(true); if (wings.m_landedModel != null) wings.m_landedModel.SetActive(false); }
                    MenuSceneHost.Strip(go);
                    perch.SetActive(true);
                    foreach (Animator a in go.GetComponentsInChildren<Animator>()) { a.cullingMode = AnimatorCullingMode.AlwaysAnimate; foreach (AnimatorControllerParameter p in a.parameters) if (p.name == "flapping") a.SetBool("flapping", true); }
                    drive.Birds.Add(new Driver.Bird { T = perch.transform, Centre = new Vector3(b.Centre[0], b.Centre[1], b.Centre[2]), Radius = b.Radius * (0.6f + 0.8f * i / Math.Max(1, b.Count)), Turn = b.Speed / b.Radius * (i % 2 == 0 ? 1f : 0.8f), Start = i * 2.4f });
                }
            }
            Log($"{drive.Birds.Count} bird(s) in the air");
        }

        // ---- the scene's own land ---------------------------------------------------------------------------------------------------------------
        // "VMG1", int patches; each: int w, int h, then w*h times x y z (float, metres from the scene's origin), w*h times the biome colour (4 bytes),
        // w*h times the paint (1 byte: 0 none, 1 dirt, 2 paved, 3 cultivated). Rows run away from the camera (+z), columns to the right (+x)

        internal static bool BuildGround(string file, Transform parent)
        {
            GroundPoints = 0;
            MeshRenderer tile = null;
            foreach (MeshRenderer r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name == "Custom/Heightmap") { tile = r; break; }
            if (tile == null) { Log("the menu has no terrain to take the ground's look from: no ground"); return false; }
            using (var b = new BinaryReader(File.OpenRead(file)))
            {
                if (new string(b.ReadChars(4)) != "VMG1") { Log($"{Path.GetFileName(file)} is not a VMG1 ground"); return false; }
                int patches = b.ReadInt32();
                if (patches < 1 || patches > 8) { Log("the ground names no patch"); return false; }
                for (int p = 0; p < patches; p++)
                {
                    int w = b.ReadInt32(), h = b.ReadInt32(), n = w * h;
                    if (w < 2 || h < 2 || w > 1024 || h > 1024) { Log($"a ground patch of {w} x {h} is not read"); return p > 0; }
                    var at = new Vector3[n]; var uv = new Vector2[n]; var colour = new Color32[n]; var paint = new Color32[n];
                    for (int i = 0; i < n; i++) { at[i] = new Vector3(b.ReadSingle(), b.ReadSingle(), b.ReadSingle()); uv[i] = new Vector2((i % w) / (float)(w - 1), (i / w) / (float)(h - 1)); }
                    for (int i = 0; i < n; i++) colour[i] = new Color32(b.ReadByte(), b.ReadByte(), b.ReadByte(), b.ReadByte());
                    for (int i = 0; i < n; i++) { byte k = b.ReadByte(); paint[i] = new Color32((byte)(k == 1 ? 255 : 0), (byte)(k == 3 ? 255 : 0), (byte)(k == 2 ? 255 : 0), 255); }
                    var tri = new int[(w - 1) * (h - 1) * 6];
                    int t = 0;
                    for (int j = 0; j < h - 1; j++)
                        for (int i = 0; i < w - 1; i++)
                        {
                            int a = j * w + i, c = a + w;
                            tri[t++] = a; tri[t++] = c; tri[t++] = a + 1;
                            tri[t++] = a + 1; tri[t++] = c; tri[t++] = c + 1;
                        }
                    var mesh = new Mesh { name = "VikingOS menu ground", indexFormat = n > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                    mesh.vertices = at; mesh.uv = uv; mesh.colors32 = colour; mesh.triangles = tri;
                    mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
                    var mask = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "VikingOS menu paint", wrapMode = TextureWrapMode.Clamp };
                    mask.SetPixels32(paint);
                    mask.Apply(false);
                    var mat = new Material(tile.sharedMaterial) { name = "VikingOS menu ground" };
                    mat.SetTexture("_ClearedMaskTex", mask);
                    mat.SetFloatArray("_depth", new float[4]);
                    var go = new GameObject("Ground " + p);
                    go.transform.SetParent(parent, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    var block = new MaterialPropertyBlock();
                    tile.GetPropertyBlock(block);
                    block.SetFloat("_LodHideDistance", 100000f);   // how far off the near terrain gives way to the far one; there is no far one here
                    mr.SetPropertyBlock(block);
                    GroundPoints += n;
                }
            }
            Log($"the scene's own land: {GroundPoints} points in the game's terrain shader");
            return true;
        }

        // ---- the Viking -------------------------------------------------------------------------------------------------------------------------

        internal static GameObject PlaceViking(FejdStartup fs, SceneViking v, MenuPackFile pack, Transform root)
        {
            Vector3 at = root.TransformPoint(new Vector3(v.Position[0], v.Position[1], v.Position[2]));
            Quaternion turn = root.rotation * Quaternion.Euler(0f, v.Yaw, 0f);
            GameObject go;
            ZNetView.m_forceDisableInit = true;   // as FejdStartup.SetupCharacterPreview makes its preview
            try { go = UnityEngine.Object.Instantiate(fs.m_playerPrefab, at, turn); }
            finally { ZNetView.m_forceDisableInit = false; }
            go.name = "VikingOS menu Viking";
            UnityEngine.Object.Destroy(go.GetComponent<Rigidbody>());
            foreach (Animator a in go.GetComponentsInChildren<Animator>()) a.updateMode = AnimatorUpdateMode.Normal;
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            var vis = go.GetComponent<VisEquipment>();
            MenuHero own = v.Own ? MenuHero.Read(pack) : null;
            (own ?? MenuHero.Of(v)).Wear(vis);
            HeroIs = own != null ? "the player's own" : "the scene's";
            Log($"the Viking: {HeroIs}{(own != null && own.Name.Length > 0 ? $" ({own.Name.Length} letters in the name)" : "")}");

            // a weapon that stands on the ground under his hand: the item's own model, no script
            if (v.Plant.Length > 0 && ObjectDB.instance != null)
            {
                GameObject item = ObjectDB.instance.GetItemPrefab(v.Plant);
                Transform look = item != null ? item.transform.Find("attach") ?? item.transform.Find("attach_RightHand") ?? item.transform.Find("model") : null;
                if (look == null) Log($"no weapon \"{v.Plant}\" to set in the ground");
                else
                {
                    var hold = new GameObject("Planted weapon");
                    hold.SetActive(false);
                    hold.transform.SetParent(root, false);
                    hold.transform.localPosition = new Vector3(v.PlantAt[0], v.PlantAt[1], v.PlantAt[2]);
                    hold.transform.localRotation = Quaternion.Euler(v.PlantTurn[0], v.PlantTurn[1], v.PlantTurn[2]);
                    hold.transform.localScale = Vector3.one * v.PlantSize;
                    GameObject w = UnityEngine.Object.Instantiate(look.gameObject, hold.transform, false);
                    w.transform.localPosition = Vector3.zero;
                    w.transform.localRotation = Quaternion.identity;
                    w.SetActive(true);
                    MenuSceneHost.Strip(w);
                    hold.SetActive(true);
                }
            }
            return go;
        }

        // ---- the view, and everything that moves each frame ---------------------------------------------------------------------------------------

        internal sealed class Driver : MonoBehaviour
        {
            internal FejdStartup Fs;
            internal SceneView View;
            internal SceneViking Man;
            internal GameObject Viking;
            internal sealed class Bird { internal Transform T; internal Vector3 Centre; internal float Radius, Turn, Start; }
            internal readonly List<Bird> Birds = new List<Bird>();
            private Vector3 _eye;
            private Quaternion _look;
            private Animator _anim;
            private Transform _upper, _fore, _hand, _head;
            private Renderer[] _preview = new Renderer[0];
            private GameObject _previewOf;
            private bool _choosing;
            private readonly List<GameObject> _offObjects = new List<GameObject>();
            private readonly List<Behaviour> _offBehaviours = new List<Behaviour>();
            private readonly List<CameraEffects> _dof = new List<CameraEffects>();
            private readonly List<KeyValuePair<Transform, Pose>> _moved = new List<KeyValuePair<Transform, Pose>>();
            private global::MenuScene _sky;
            private float _fogWas, _windWas;
            private Color _fogColourWas, _sunFogWas, _ambientWas, _sunColourWas;
            private float _sunWas;
            private Quaternion _sunTurnWas;
            private Vector3 _windDirWas;

            internal void Begin()
            {
                _eye = Fs.m_cameraMarkerMain.position;
                _look = Fs.m_cameraMarkerMain.rotation;
                if (Viking != null)
                {
                    _anim = Viking.GetComponentInChildren<Animator>();
                    if (_anim != null && _anim.isHuman)
                    {
                        _upper = _anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                        _fore = _anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
                        _hand = _anim.GetBoneTransform(HumanBodyBones.RightHand);
                        _head = _anim.GetBoneTransform(HumanBodyBones.Head);
                    }
                }
                if (View == null) return;
                if (View.Clear) SkyAndSea();
                _sky = FindFirstObjectByType<global::MenuScene>();
                if (_sky != null)
                {
                    _fogWas = _sky.m_fogDensity; _fogColourWas = _sky.m_fogColor; _sunFogWas = _sky.m_sunFogColor; _ambientWas = _sky.m_ambientLightColor;
                    _windDirWas = _sky.m_windDir; _windWas = _sky.m_windIntensity;
                    if (View.Fog >= 0f) _sky.m_fogDensity = View.Fog;
                    if (View.FogColour != null) _sky.m_fogColor = C(View.FogColour);
                    if (View.SunFog != null) _sky.m_sunFogColor = C(View.SunFog);
                    if (View.Ambient != null) _sky.m_ambientLightColor = C(View.Ambient);
                    if (View.Wind != null) { _sky.m_windDir = transform.rotation * new Vector3(View.Wind[0], 0f, View.Wind[1]); _sky.m_windIntensity = View.Wind[2]; }
                    Light sun = _sky.m_dirLight;
                    if (sun != null)
                    {
                        _sunTurnWas = sun.transform.rotation; _sunColourWas = sun.color; _sunWas = sun.intensity;
                        if (View.Sun != null) sun.transform.rotation = transform.rotation * Quaternion.Euler(View.Sun[0], View.Sun[1], 0f);
                        if (View.SunColour != null) sun.color = C(View.SunColour);
                        if (View.SunPower > 0f) sun.intensity = View.SunPower;
                    }
                }
                else Log("the menu's own light and fog were not found: they stay as they are");
                if (View.Clear) ClearView();
            }

            // the menu's sky dome and its far sea are centred on Valheim's campfire island, 2 km wide: a scene out at sea takes them along, and the dome
            // turns with the view, so its seam stays behind the camera as it does for Valheim's own
            private void SkyAndSea()
            {
                Transform all = GameObject.Find("Static")?.transform;
                if (all == null) return;
                foreach (MeshRenderer r in all.GetComponentsInChildren<MeshRenderer>(true))
                {
                    string shader = r.sharedMaterial != null && r.sharedMaterial.shader != null ? r.sharedMaterial.shader.name : "";
                    bool sky = shader == "Custom/SkyObject", sea = shader == "Custom/Water" && r.bounds.size.x > 300f;
                    if (!sky && !sea) continue;
                    _moved.Add(new KeyValuePair<Transform, Pose>(r.transform, new Pose(r.transform.position, r.transform.rotation)));
                    Vector3 c = r.bounds.center;
                    r.transform.position += new Vector3(transform.position.x - c.x, 0f, transform.position.z - c.z);
                    if (sky) r.transform.RotateAround(transform.position, Vector3.up, _look.eulerAngles.y - MenuSceneHost.ValheimCameraRot.eulerAngles.y);
                }
                Log($"{_moved.Count} part(s) of the menu's sky and sea brought along");
            }

            private static Color C(float[] f) => new Color(f[0], f[1], f[2], 1f);

            // the fog planes before the menu island and the camera's blur belong to Valheim's campfire (VALtima's MenuScene.ClearView)
            private void ClearView()
            {
                Transform fog = GameObject.Find("Static")?.transform.Find("fogplanes");
                if (fog != null && fog.gameObject.activeSelf) { fog.gameObject.SetActive(false); _offObjects.Add(fog.gameObject); }
                foreach (CameraEffects fx in FindObjectsByType<CameraEffects>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (fx.m_forceDof) { fx.m_forceDof = false; _dof.Add(fx); }
                    foreach (Behaviour b in fx.GetComponents<Behaviour>())
                        if (b != null && b.enabled && b.GetType().Name == "DepthOfField") { b.enabled = false; _offBehaviours.Add(b); }
                }
                Log($"view cleared: fog planes {(_offObjects.Count > 0 ? "off" : "not found")}, blur off on {_offBehaviours.Count} camera(s)");
            }

            // in the character select the player's chosen Viking takes the scene's place, so only one of the two is ever seen
            private void WhoStands()
            {
                bool choosing = Fs.m_characterSelectScreen != null && Fs.m_characterSelectScreen.activeInHierarchy;
                if (Fs.m_playerInstance != _previewOf || choosing != _choosing)
                {
                    _previewOf = Fs.m_playerInstance;
                    _preview = _previewOf != null ? _previewOf.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
                }
                _choosing = choosing;
                if (Viking != null && Viking.activeSelf == choosing) Viking.SetActive(!choosing);
                if (_previewOf == null) return;
                if (_preview.Any(r => r == null)) _preview = _previewOf.GetComponentsInChildren<Renderer>(true);
                foreach (Renderer r in _preview) r.forceRenderingOff = !choosing && Viking != null;
            }

            private void LateUpdate()
            {
                if (Fs == null || Fs.m_cameraMarkerMain == null) return;
                float t = Time.unscaledTime;
                if (View != null && View.Sway > 0f)
                {
                    float w = t * (2f * Mathf.PI / 40f);   // one sway in 40 s
                    Fs.m_cameraMarkerMain.SetPositionAndRotation(_eye + _look * new Vector3(Mathf.Sin(w) * View.Sway, Mathf.Sin(w * 0.5f) * View.Sway * 0.25f, 0f),
                                                                 _look * Quaternion.Euler(Mathf.Sin(w * 0.7f) * View.Sway, Mathf.Sin(w) * -View.Sway, 0f));
                }
                foreach (Bird b in Birds)
                {
                    if (b.T == null) continue;
                    float a = b.Start + t * b.Turn;
                    Vector3 At(float q) => b.Centre + new Vector3(Mathf.Cos(q) * b.Radius, Mathf.Sin(q * 0.7f + b.Start) * b.Radius * 0.12f, Mathf.Sin(q) * b.Radius);
                    Vector3 here = At(a), next = At(a + 0.05f);
                    b.T.localPosition = here;
                    b.T.localRotation = Quaternion.LookRotation(next - here) * Quaternion.Euler(0f, 0f, 14f);
                }
                WhoStands();
                if (Viking == null || !Viking.activeSelf || Man == null) return;
                // he looks about, a little and slowly
                if (_head != null) _head.rotation = Quaternion.AngleAxis(Mathf.Sin(t * 0.23f) * 9f + Mathf.Sin(t * 0.61f) * 3f, Vector3.up) * _head.rotation;
                if (Man.HandAt != null && _hand != null) Reach(transform.TransformPoint(new Vector3(Man.HandAt[0], Man.HandAt[1], Man.HandAt[2])));
            }

            // the right hand on the weapon: the two bones of the arm turned so the hand meets the point, the elbow out and back
            private void Reach(Vector3 goal)
            {
                Vector3 s = _upper.position;
                float a = Vector3.Distance(s, _fore.position), b = Vector3.Distance(_fore.position, _hand.position);
                Vector3 to = goal - s;
                float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.01f, a + b - 0.005f);
                if (a < 0.01f || b < 0.01f || to.sqrMagnitude < 0.0001f) return;
                Vector3 dir = to.normalized, pole = Viking.transform.right * 0.8f - Viking.transform.forward * 0.6f;
                pole = (pole - dir * Vector3.Dot(pole, dir)).normalized;
                float along = (a * a - b * b + d * d) / (2f * d), up = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
                Vector3 elbow = s + dir * along + pole * up;
                Quaternion hand = _hand.rotation;
                _upper.rotation = Quaternion.FromToRotation(_fore.position - s, elbow - s) * _upper.rotation;
                _fore.rotation = Quaternion.FromToRotation(_hand.position - _fore.position, s + dir * d - _fore.position) * _fore.rotation;
                _hand.rotation = Man.HandTurn != null ? transform.rotation * Quaternion.Euler(Man.HandTurn[0], Man.HandTurn[1], Man.HandTurn[2]) : hand;
            }

            private void OnDestroy()
            {
                if (Viking != null) Destroy(Viking);
                foreach (Renderer r in _preview) if (r != null) r.forceRenderingOff = false;
                foreach (KeyValuePair<Transform, Pose> m in _moved) if (m.Key != null) m.Key.SetPositionAndRotation(m.Value.position, m.Value.rotation);
                foreach (GameObject o in _offObjects) if (o != null) o.SetActive(true);
                foreach (Behaviour b in _offBehaviours) if (b != null) b.enabled = true;
                foreach (CameraEffects fx in _dof) if (fx != null) fx.m_forceDof = true;
                if (_sky == null) return;
                _sky.m_fogDensity = _fogWas; _sky.m_fogColor = _fogColourWas; _sky.m_sunFogColor = _sunFogWas; _sky.m_ambientLightColor = _ambientWas;
                _sky.m_windDir = _windDirWas; _sky.m_windIntensity = _windWas;
                if (_sky.m_dirLight != null) { _sky.m_dirLight.transform.rotation = _sunTurnWas; _sky.m_dirLight.color = _sunColourWas; _sky.m_dirLight.intensity = _sunWas; }
            }
        }
    }

    // THE PLAYER'S OWN VIKING: only how he looks (body, hair, colours, the gear he wears), kept in the player's own config folder each time the game
    // saves the character on a server. Not the character: no skills, no items, nothing the server would trust
    internal sealed class MenuHero
    {
        internal string Name = "";
        private int _model;
        private Vector3 _skin = Vector3.one, _hair = Vector3.one;
        private readonly Dictionary<VisSlot, int> _items = new Dictionary<VisSlot, int>();
        private readonly Dictionary<VisSlot, int> _variants = new Dictionary<VisSlot, int>();

        private static string FileOf(MenuPackFile pack)
        {
            string n = new string((pack?.Name ?? "").Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_').ToArray());
            return Path.Combine(BepInEx.Paths.ConfigPath, "VikingOS", $"menu-hero-{(n.Length > 0 ? n : "pack")}.json");
        }

        internal static MenuHero Of(SceneViking v)
        {
            var h = new MenuHero { _model = v.Model, _skin = V(v.Skin), _hair = V(v.HairColour) };
            foreach (KeyValuePair<string, string> g in v.Gear)
                if (Enum.TryParse(g.Key, true, out VisSlot slot) && g.Value.Length > 0) h._items[slot] = g.Value.GetStableHashCode();
            return h;
        }

        private static Vector3 V(float[] f) => f != null ? new Vector3(f[0], f[1], f[2]) : Vector3.one;

        internal void Wear(VisEquipment e)
        {
            e.SetModel(_model);
            e.SetSkinColor(_skin);
            e.SetHairColor(_hair);
            foreach (KeyValuePair<VisSlot, int> k in _items)
                e.SetItem(k.Key, k.Value, _variants.TryGetValue(k.Key, out int variant) ? variant : 0);
        }

        internal static MenuHero Read(MenuPackFile pack)
        {
            try
            {
                string f = FileOf(pack);
                if (!File.Exists(f)) return null;
                JObject j = JObject.Parse(File.ReadAllText(f));
                var h = new MenuHero { Name = (string)j["name"] ?? "", _model = (int?)j["model"] ?? 0, _skin = V(SceneSpot.Floats(j["skin"], 3)), _hair = V(SceneSpot.Floats(j["hair"], 3)) };
                if (!(j["gear"] is JObject gear)) return null;
                foreach (JProperty g in gear.Properties())
                    if (Enum.TryParse(g.Name, true, out VisSlot slot) && g.Value is JArray a && a.Count == 2) { h._items[slot] = (int)a[0]; h._variants[slot] = (int)a[1]; }
                return h;
            }
            catch (Exception e) { Plugin.Log.LogWarning("[menu scene] the kept look could not be read, the scene's Viking stands: " + e.Message); return null; }
        }

        // the weapons go on his back whether he held them or not: on the menu he stands at rest
        private static MenuHero Of(Player p)
        {
            VisEquipment e = p.m_visEquipment;
            var h = new MenuHero { Name = p.GetPlayerName(), _model = e.m_modelIndex, _skin = e.m_skinColor, _hair = e.m_hairColor };
            void Put(VisSlot s, int item, int variant = 0) { if (item != 0) { h._items[s] = item; h._variants[s] = variant; } }
            Put(VisSlot.Chest, e.m_chestItem); Put(VisSlot.Legs, e.m_legItem); Put(VisSlot.Helmet, e.m_helmetItem); Put(VisSlot.Shoulder, e.m_shoulderItem, e.m_shoulderItemVariant);
            Put(VisSlot.Beard, e.m_beardItem); Put(VisSlot.Hair, e.m_hairItem); Put(VisSlot.Utility, e.m_utilityItem);
            bool held = e.m_leftItem != 0 && e.m_leftBackItem == 0;
            Put(VisSlot.BackLeft, held ? e.m_leftItem : e.m_leftBackItem, held ? e.m_leftItemVariant : e.m_leftBackItemVariant);
            return h;
        }

        private void Write(MenuPackFile pack)
        {
            string f = FileOf(pack);
            var gear = new JObject();
            foreach (KeyValuePair<VisSlot, int> k in _items) gear[k.Key.ToString()] = new JArray(k.Value, _variants.TryGetValue(k.Key, out int v) ? v : 0);
            var j = new JObject { ["name"] = Name, ["model"] = _model, ["skin"] = new JArray(_skin.x, _skin.y, _skin.z), ["hair"] = new JArray(_hair.x, _hair.y, _hair.z), ["gear"] = gear };
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            File.WriteAllText(f + ".new", j.ToString());
            if (File.Exists(f)) File.Replace(f + ".new", f, null); else File.Move(f + ".new", f);
        }

        [HarmonyPatch(typeof(Game), nameof(Game.SavePlayerProfile))]
        internal static class KeepLook
        {
            private static void Prefix()
            {
                try
                {
                    Player p = Player.m_localPlayer;
                    if (p == null || p.m_visEquipment == null || ZNet.instance == null || ZNet.instance.IsServer()) return;   // a server's players only, never a world of one's own
                    MenuPackFile pack = MainMenuPack.Current();
                    if (pack?.Scene == null) return;
                    Of(p).Write(pack);
                }
                catch (Exception e) { Plugin.Log.LogWarning("[menu scene] the look was not kept: " + e.Message); }
            }
        }
    }
}
