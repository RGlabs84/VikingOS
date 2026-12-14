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

    internal sealed class MenuSceneFile
    {
        internal const int ApiVersion = 1;
        internal string Kind = "";   // "scene", "blueprint", "vbuild"
        internal string Name = "";
        internal SceneSpot Camera, CharacterCamera, CharacterPoint;
        internal readonly List<ScenePiece> Pieces = new List<ScenePiece>();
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
            log($"menu scene \"{s.Name}\" ({s.Kind}): {s.Pieces.Count} piece(s){(s.Skipped > 0 ? $", {s.Skipped} line(s) not readable and left out" : "")}; " +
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
            if (j["pieces"] is JArray pieces)
                foreach (JToken t in pieces)
                {
                    if (s.Pieces.Count >= cap) { s.OverCap++; continue; }
                    if (!(t is JObject o)) { s.Skipped++; continue; }
                    string prefab = PrefabName((string)o["prefab"]);
                    float[] p = SceneSpot.Floats(o["position"], 3);
                    if (prefab.Length == 0 || p == null) { s.Skipped++; continue; }
                    var piece = new ScenePiece { Prefab = prefab, Position = p };
                    piece.Rotation = SceneSpot.Floats(o["rotation"], 4) ?? piece.Rotation;
                    piece.Scale = SceneSpot.Floats(o["scale"], 3) ?? piece.Scale;
                    if (o["lit"] != null && o["lit"].Type == JTokenType.Boolean) piece.Lit = (bool)o["lit"];
                    s.Pieces.Add(piece);
                }
            return s;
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
