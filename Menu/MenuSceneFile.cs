// VikingOS's MENU SCENE files (0.13.0): a replacement 3D scene behind the main menu and the character select, from the owner's answers on
// the scene-API page (2026-12-13): BOTH a list of Valheim's own build pieces and a Unity asset bundle; the list from VikingOS's save command
// OR a blueprint file; Valheim's ground, sea and sky stay; a piece cap in the config (10,000).
// This file reads and writes the PIECE LISTS only, with no Unity types (the offline test, tools/menupack-test, runs it without the game):
//   - scene.json, VikingOS's own (written by vikingos_menuscene save);
//   - .blueprint and .vbuild, PlanBuild's two formats, as PlanBuild 0.20.0 reads them (PieceEntry.cs:38-121, Blueprint.cs:255-330):
//       .blueprint  "#Name:" "#Creator:" "#Description:" "#Category:" header lines; sections "#Pieces", "#SnapPoints", "#Terrain"
//                   (any other "#..." line starts a section that is skipped; lines before any section are pieces); a piece line is
//                   name;category;x;y;z;qx;qy;qz;qw;info[;sx;sy;sz]
//       .vbuild     name qx qy qz qw x y z
//     PlanBuild reads a ',' as a '.', and a name up to its first '('; so does this.
// Positions are relative to the scene's ORIGIN (the player's feet at a save; a blueprint's own centre), which the pack places in the menu.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace BarrkUI.MenuPack
{
    // a place and a facing: Rotation (a quaternion x,y,z,w) or LookAt (a point), both relative to the scene's origin
    internal sealed class SceneSpot
    {
        internal float[] Position, Rotation, LookAt;

        internal static SceneSpot Parse(JToken t)
        {
            if (!(t is JObject o)) return null;
            float[] p = Floats(o["position"], 3);
            if (p == null) return null;
            return new SceneSpot { Position = p, Rotation = Floats(o["rotation"], 4), LookAt = Floats(o["lookAt"], 3) };
        }

        internal JObject ToJson()
        {
            var o = new JObject { ["position"] = new JArray(Position.Select(Round).ToArray()) };
            if (Rotation != null) o["rotation"] = new JArray(Rotation.Select(Round).ToArray());
            if (LookAt != null) o["lookAt"] = new JArray(LookAt.Select(Round).ToArray());
            return o;
        }

        internal static float[] Floats(JToken t, int n)
        {
            if (!(t is JArray a) || a.Count != n) return null;
            var f = new float[n];
            for (int i = 0; i < n; i++)
            {
                if (a[i].Type != JTokenType.Float && a[i].Type != JTokenType.Integer) return null;
                f[i] = (float)a[i];
                if (float.IsNaN(f[i]) || float.IsInfinity(f[i]) || Math.Abs(f[i]) > 100000f) return null;
            }
            return f;
        }

        internal static double Round(float f) => Math.Round(f, 4);
    }

    internal sealed class ScenePiece
    {
        internal string Prefab;
        internal float[] Position = new float[3], Rotation = { 0f, 0f, 0f, 1f }, Scale = { 1f, 1f, 1f };
        internal bool Lit = true;
    }

    // 0.14.1, the living scene (MenuLiveScene.cs): the Viking who stands in it
    internal sealed class SceneViking
    {
        internal float[] Position = new float[3], Skin, HairColour, PlantAt = new float[3], PlantTurn = new float[3], HandAt, HandTurn;
        internal float Yaw, PlantSize = 1f;
        internal bool Own;           // after the first visit to a server he is the player's own
        internal int Model;          // 0 or 1, the game's two bodies
        internal string Plant = "";  // an item that stands on the ground under his right hand
        internal readonly Dictionary<string, string> Gear = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);   // slot (VisSlot) -> item

        internal static SceneViking Parse(JToken t)
        {
            if (!(t is JObject o) || SceneSpot.Floats(o["position"], 3) == null) return null;
            var v = new SceneViking { Position = SceneSpot.Floats(o["position"], 3), Yaw = MenuSceneFile.Number(o["yaw"], 0f), Own = MenuSceneFile.Flag(o["own"], false),
                Model = (int)MenuSceneFile.Number(o["body"], 0f) == 1 ? 1 : 0, Skin = SceneSpot.Floats(o["skin"], 3), HairColour = SceneSpot.Floats(o["hairColour"], 3),
                Plant = MenuSceneFile.PrefabName((string)o["planted"]), HandAt = SceneSpot.Floats(o["handAt"], 3), HandTurn = SceneSpot.Floats(o["handTurn"], 3) };
            v.PlantAt = SceneSpot.Floats(o["plantedAt"], 3) ?? v.PlantAt;
            v.PlantTurn = SceneSpot.Floats(o["plantedTurn"], 3) ?? v.PlantTurn;
            v.PlantSize = Math.Max(0.2f, Math.Min(3f, MenuSceneFile.Number(o["plantedSize"], 1f)));
            if (o["gear"] is JObject g) foreach (JProperty q in g.Properties().Take(16)) if (q.Value.Type == JTokenType.String) v.Gear[q.Name] = MenuSceneFile.PrefabName((string)q.Value);
            return v;
        }
    }

    // birds that circle: the game's own, round a point, each on a ring of its own
    internal sealed class SceneBirds
    {
        internal string Prefab = "";
        internal float[] Centre = new float[3];
        internal float Radius = 20f, Speed = 7f, Size = 1f;
        internal int Count = 1;

        internal static SceneBirds Parse(JToken t)
        {
            if (!(t is JObject o) || SceneSpot.Floats(o["centre"], 3) == null) return null;
            var b = new SceneBirds { Prefab = MenuSceneFile.PrefabName((string)o["prefab"]), Centre = SceneSpot.Floats(o["centre"], 3), Radius = Math.Max(2f, Math.Min(500f, MenuSceneFile.Number(o["radius"], 20f))),
                Speed = Math.Max(1f, Math.Min(40f, MenuSceneFile.Number(o["speed"], 7f))), Size = Math.Max(0.1f, Math.Min(10f, MenuSceneFile.Number(o["size"], 1f))), Count = Math.Max(1, Math.Min(20, (int)MenuSceneFile.Number(o["count"], 1f))) };
            return b.Prefab.Length > 0 ? b : null;
        }
    }

    // the scene's light and air; what it leaves out stays Valheim's
    internal sealed class SceneView
    {
        internal float Fog = -1f, SunPower, Sway;
        internal float[] FogColour, SunFog, Ambient, Sun, SunColour, Wind;   // colours 0..1; sun: height and bearing in degrees; wind: x, z, strength 0..1
        internal bool Clear;                                                 // the menu's fog planes and blur off

        internal static SceneView Parse(JToken t)
        {
            if (!(t is JObject o)) return null;
            return new SceneView { Fog = MenuSceneFile.Number(o["fog"], -1f), FogColour = SceneSpot.Floats(o["fogColour"], 3), SunFog = SceneSpot.Floats(o["sunFogColour"], 3),
                Ambient = SceneSpot.Floats(o["ambient"], 3), Sun = SceneSpot.Floats(o["sun"], 2), SunColour = SceneSpot.Floats(o["sunColour"], 3), SunPower = Math.Min(8f, MenuSceneFile.Number(o["sunPower"], 0f)),
                Wind = SceneSpot.Floats(o["wind"], 3), Sway = Math.Max(0f, Math.Min(3f, MenuSceneFile.Number(o["sway"], 0f))), Clear = MenuSceneFile.Flag(o["clear"], false) };
        }
    }

    internal sealed class MenuSceneFile
    {
        internal const int ApiVersion = 1;
        internal string Kind = "";   // "scene", "blueprint", "vbuild"
        internal string Name = "";
        internal SceneSpot Camera, CharacterCamera, CharacterPoint;
        internal readonly List<ScenePiece> Pieces = new List<ScenePiece>();
        internal readonly List<ScenePiece> Props = new List<ScenePiece>();   // 0.14.1: the game's own prefabs by name (trees, rocks, birds)
        internal readonly List<SceneBirds> Birds = new List<SceneBirds>();
        internal string Ground;      // 0.14.1: the scene's own land, a VMG1 file beside this one
        internal SceneViking Viking;
        internal SceneView View;
        internal bool Living => Props.Count > 0 || Ground != null || Viking != null;
        internal int Skipped;        // lines or entries that could not be read
        internal int OverCap;        // pieces past the cap: counted, never parsed or placed

        internal static MenuSceneFile Read(string path, int cap, Action<string> log)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            MenuSceneFile s;
            try
            {
                // the cap is applied WHILE reading: a piece past it is counted and never parsed, so a huge file cannot stall the menu (the
                // file itself is at most 32 MB, MenuPackFile.MaxScene)
                if (ext == ".json") s = ReadJson(path, cap, log);
                else if (ext == ".blueprint" || ext == ".vbuild") s = ReadPlanBuild(File.ReadLines(path), ext == ".vbuild", cap, log);
                else { log($"menu scene: {Path.GetFileName(path)} is not .json, .blueprint or .vbuild: no scene"); return null; }
            }
            catch (Exception e) { log($"menu scene: {Path.GetFileName(path)} could not be read ({e.Message}): no scene"); return null; }
            if (s == null) return null;
            if (s.OverCap > 0)
                log($"menu scene: {s.Pieces.Count + s.OverCap} pieces, over the cap of {cap} (9 - Main Menu / Menu Scene Piece Cap): the first {cap} are placed, {s.OverCap} left out unread");
            log($"menu scene \"{s.Name}\" ({s.Kind}): {s.Pieces.Count} piece(s){(s.Living ? $", {s.Props.Count} prop(s), own land {(s.Ground != null ? "yes" : "no")}, a Viking {(s.Viking != null ? "yes" : "no")}" : "")}{(s.Skipped > 0 ? $", {s.Skipped} line(s) not readable and left out" : "")}; " +
                $"camera {(s.Camera != null ? "set" : "not set")}, character camera {(s.CharacterCamera != null ? "set" : "Valheim's")}, character spot {(s.CharacterPoint != null ? "set" : "Valheim's")}");
            return s;
        }

        private static MenuSceneFile ReadJson(string path, int cap, Action<string> log)
        {
            JObject j = JObject.Parse(File.ReadAllText(path));
            int version = (int?)j["apiVersion"] ?? 0;
            if (version != ApiVersion) { log($"menu scene: {Path.GetFileName(path)} says apiVersion {version}; this VikingOS reads {ApiVersion}: no scene"); return null; }
            var s = new MenuSceneFile { Kind = "scene", Name = (string)j["name"] ?? Path.GetFileNameWithoutExtension(path) };
            s.Camera = SceneSpot.Parse(j["camera"]);
            s.CharacterCamera = SceneSpot.Parse(j["characterCamera"]);
            s.CharacterPoint = SceneSpot.Parse(j["characterPoint"]);
            s.Viking = SceneViking.Parse(j["viking"]);
            if (j["birds"] is JArray birds) s.Birds.AddRange(birds.Take(8).Select(SceneBirds.Parse).Where(b => b != null));
            s.View = SceneView.Parse(j["view"]);
            string ground = (string)j["ground"];
            if (!string.IsNullOrEmpty(ground))
            {
                // a plain file name beside the scene, never a path out of the pack
                string at = ground == Path.GetFileName(ground) && ground.EndsWith(".bin", StringComparison.OrdinalIgnoreCase) ? Path.Combine(Path.GetDirectoryName(path) ?? "", ground) : null;
                if (at != null && File.Exists(at) && new FileInfo(at).Length <= 32L << 20) s.Ground = at;
                else log($"menu scene: the ground \"{ground}\" is not a .bin of at most 32 MB beside the scene: no ground");
            }
            Entries(j["props"] as JArray, s, s.Props, cap);
            Entries(j["pieces"] as JArray, s, s.Pieces, cap);
            return s;
        }

        internal static float Number(JToken t, float other) => t != null && (t.Type == JTokenType.Float || t.Type == JTokenType.Integer) && Math.Abs((double)t) < 100000.0 ? (float)t : other;
        internal static bool Flag(JToken t, bool other) => t != null && t.Type == JTokenType.Boolean ? (bool)t : other;

        private static void Entries(JArray list, MenuSceneFile s, List<ScenePiece> into, int cap)
        {
            if (list != null)
                foreach (JToken t in list)
                {
                    if (into.Count >= cap) { s.OverCap++; continue; }
                    if (!(t is JObject o)) { s.Skipped++; continue; }
                    string prefab = PrefabName((string)o["prefab"]);
                    float[] p = SceneSpot.Floats(o["position"], 3);
                    if (prefab.Length == 0 || p == null) { s.Skipped++; continue; }
                    var piece = new ScenePiece { Prefab = prefab, Position = p };
                    piece.Rotation = SceneSpot.Floats(o["rotation"], 4) ?? piece.Rotation;
                    piece.Scale = SceneSpot.Floats(o["scale"], 3) ?? piece.Scale;
                    if (o["lit"] != null && o["lit"].Type == JTokenType.Boolean) piece.Lit = (bool)o["lit"];
                    into.Add(piece);
                }
        }

        internal static MenuSceneFile ReadPlanBuild(IEnumerable<string> lines, bool vbuild, int cap, Action<string> log)
        {
            var s = new MenuSceneFile { Kind = vbuild ? "vbuild" : "blueprint" };
            bool pieces = true;
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("#Name:")) { s.Name = line.Substring(6).Trim(); continue; }
                if (line.StartsWith("#Creator:") || line.StartsWith("#Description:") || line.StartsWith("#Category:")) continue;
                if (line == "#Pieces") { pieces = true; continue; }
                if (line.StartsWith("#")) { pieces = false; continue; }
                if (!pieces) continue;
                if (s.Pieces.Count >= cap) { s.OverCap++; continue; }
                string[] f = line.Replace(',', '.').Split(vbuild ? ' ' : ';');
                try
                {
                    ScenePiece p;
                    if (vbuild)
                    {
                        if (f.Length < 8) { s.Skipped++; continue; }
                        p = new ScenePiece { Prefab = PrefabName(f[0]), Rotation = Nums(f, 1, 4), Position = Nums(f, 5, 3) };
                    }
                    else
                    {
                        if (f.Length < 9) { s.Skipped++; continue; }
                        p = new ScenePiece { Prefab = PrefabName(f[0]), Position = Nums(f, 2, 3), Rotation = Nums(f, 5, 4) };
                        if (f.Length >= 13) p.Scale = Nums(f, 10, 3);
                    }
                    if (p.Prefab.Length == 0) { s.Skipped++; continue; }
                    s.Pieces.Add(p);
                }
                catch (FormatException) { s.Skipped++; }
            }
            if (s.Name.Length == 0) s.Name = s.Kind;
            return s;
        }

        private static float[] Nums(string[] f, int at, int n)
        {
            var r = new float[n];
            for (int i = 0; i < n; i++)
            {
                r[i] = f[at + i].Trim().Length == 0 ? 0f : float.Parse(f[at + i], NumberStyles.Float, CultureInfo.InvariantCulture);
                if (float.IsNaN(r[i]) || float.IsInfinity(r[i]) || Math.Abs(r[i]) > 100000f) throw new FormatException("out of range");
            }
            return r;
        }

        internal static string PrefabName(string s)
        {
            s = (s ?? "").Trim();
            int paren = s.IndexOf('(');
            if (paren >= 0) s = s.Substring(0, paren).Trim();
            return s.Length <= 100 && s.All(c => !char.IsControl(c) && c != '/' && c != '\\') ? s : "";
        }

        // VikingOS's own format, as vikingos_menuscene save writes it
        internal static string ToJson(string name, SceneSpot camera, SceneSpot characterCamera, SceneSpot characterPoint, IEnumerable<ScenePiece> pieces)
        {
            var j = new JObject { ["apiVersion"] = ApiVersion, ["name"] = name };
            if (camera != null) j["camera"] = camera.ToJson();
            if (characterCamera != null) j["characterCamera"] = characterCamera.ToJson();
            if (characterPoint != null) j["characterPoint"] = characterPoint.ToJson();
            var a = new JArray();
            foreach (ScenePiece p in pieces)
            {
                var o = new JObject { ["prefab"] = p.Prefab, ["position"] = new JArray(p.Position.Select(SceneSpot.Round).ToArray()),
                                      ["rotation"] = new JArray(p.Rotation.Select(SceneSpot.Round).ToArray()) };
                if (p.Scale.Any(x => Math.Abs(x - 1f) > 0.0001f)) o["scale"] = new JArray(p.Scale.Select(SceneSpot.Round).ToArray());
                if (!p.Lit) o["lit"] = false;
                a.Add(o);
            }
            j["pieces"] = a;
            return j.ToString(Newtonsoft.Json.Formatting.Indented);
        }
    }
}
