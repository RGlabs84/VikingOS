using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BarrkUI.MenuPack;

static class MenuPackTest
{
    static int pass, fail;
    static void Check(bool ok, string what, string why = "")
    {
        if (ok) pass++; else fail++;
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {what}{(why.Length > 0 ? ": " + why : "")}");
    }

    static string Dir(params string[] parts) { string d = Path.Combine(parts); Directory.CreateDirectory(d); return d; }
    static void Pack(string dir, string json, params string[] files)
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, MenuPackFile.FileName), json);
        foreach (string f in files) File.WriteAllBytes(Path.Combine(dir, f), new byte[] { 1, 2, 3 });
    }

    static int Main()
    {
        string root = Path.Combine(Path.GetTempPath(), "vos-menupack-test-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        var log = new List<string>();
        Action<string> L = s => log.Add(s);
        try
        {
            string cfg = Dir(root, "config"), plugins = Dir(root, "plugins");
            Check(MenuPackFile.Find(cfg, plugins, L) == null, "no pack anywhere: none (Valheim's own menu)");

            // a modpack's pack in plugins, and VikingOS's own example beside it (never picked up)
            Pack(Path.Combine(plugins, "Server-Pack", "look"), "{\"apiVersion\":1,\"name\":\"From plugins\",\"titleText\":\"Hi\"}");
            File.WriteAllText(Path.Combine(Dir(plugins, "Wubarrk-VikingOS", "MenuPack-Example"), "vikingos-menu.example.json"), "{\"apiVersion\":1,\"name\":\"Example\"}");
            MenuPackFile p = MenuPackFile.Find(cfg, plugins, L);
            Check(p != null && p.Name == "From plugins", "a modpack's vikingos-menu.json in plugins is found (nested folders)", p?.Name ?? "none");
            Check(p != null && p.Name != "Example", "VikingOS's example (vikingos-menu.example.json) is never used by itself");

            // the config's own pack wins over a plugin's
            string own = Path.Combine(cfg, "VikingOS", "MenuPack");
            Pack(own, "{\"apiVersion\":1,\"name\":\"Own\",\"titleImage\":\"t.png\",\"background\":\"b.jpg\",\"loadingScreen\":\"l.jpeg\",\"music\":\"m.ogg\"," +
                      "\"hideButtons\":[\"credits\",\"MERCH\",\"start\",\"settings\",\"quit\",\"credits\"],\"splashCards\":[\"c1.png\",\"c2.jpg\",\"c3.png\",\"c4.png\",\"c5.png\"]}",
                 "t.png", "b.jpg", "l.jpeg", "m.ogg", "c1.png", "c2.jpg", "c3.png", "c4.png", "c5.png");
            log.Clear();
            p = MenuPackFile.Find(cfg, plugins, L);
            Check(p != null && p.Name == "Own", "BepInEx/config/VikingOS/MenuPack wins over a modpack's pack", p?.Name ?? "none");
            Check(log.Any(x => x.Contains("2 found") && x.Contains("not used")), "when two are found the log names the one not used", string.Join(" | ", log.Take(1).ToArray()));
            Check(p.TitleImage != null && p.Background != null && p.LoadingScreen != null && p.Music != null, "every named file in the pack's folder is taken");
            Check(p.HideButtons.SequenceEqual(new[] { "credits", "merch" }), "hideButtons: known names taken once, case ignored", string.Join(",", p.HideButtons.ToArray()));
            foreach (string never in new[] { "start", "settings", "quit" })
                Check(log.Any(x => x.Contains($"hideButtons \"{never}\" is not one VikingOS hides")), $"hideButtons \"{never}\" is refused with a log line");
            Check(p.SplashCards.Count == 4, "at most four splash cards", p.SplashCards.Count + " taken");

            // refusals, one piece at a time; the rest of the pack stands
            string bad = Dir(root, "bad");
            File.WriteAllBytes(Path.Combine(bad, "big.png"), new byte[MenuPackFile.MaxPicture + 1]);
            File.WriteAllBytes(Path.Combine(bad, "ok.png"), new byte[] { 1 });
            File.WriteAllBytes(Path.Combine(bad, "pic.gif"), new byte[] { 1 });
            File.WriteAllBytes(Path.Combine(bad, "song.mp3"), new byte[] { 1 });
            File.WriteAllBytes(Path.Combine(root, "outside.png"), new byte[] { 1 });
            File.WriteAllText(Path.Combine(bad, MenuPackFile.FileName), "{\"apiVersion\":1,\"name\":\"<b>Bad</b>\\u0007 name that is far too long for a menu pack, more than sixty characters\"," +
                "\"titleImage\":\"../outside.png\",\"background\":\"sub/ok.png\",\"loadingScreen\":\"pic.gif\",\"music\":\"song.mp3\",\"splashCards\":[\"big.png\",\"missing.png\",\"C:ok.png\",\"ok.png\"]}");
            log.Clear();
            p = MenuPackFile.Read(Path.Combine(bad, MenuPackFile.FileName), L);
            Check(p != null && p.TitleImage == null && log.Any(x => x.Contains("titleImage \"../outside.png\" must be a file name")), "a path out of the pack's folder (..) is refused");
            Check(p.Background == null && log.Any(x => x.Contains("background \"sub/ok.png\" must be a file name")), "a path into a sub-folder is refused");
            Check(p.LoadingScreen == null && log.Any(x => x.Contains("loadingScreen \"pic.gif\" must be")), "a picture of another kind (.gif) is refused");
            Check(p.Music == null && log.Any(x => x.Contains("music \"song.mp3\" must be .ogg")), "music other than .ogg is refused");
            Check(log.Any(x => x.Contains("\"big.png\" is") && x.Contains("over 8 MB")), "a picture over 8 MB is refused");
            Check(log.Any(x => x.Contains("\"missing.png\" is not in")), "a file that is not there is refused");
            Check(log.Any(x => x.Contains("\"C:ok.png\" must be a file name")), "a drive-relative name is refused");
            Check(p.SplashCards.Count == 1 && p.SplashCards[0].EndsWith("ok.png"), "the good card beside the bad ones stays", p.SplashCards.Count + " card(s)");
            Check(p.Name.Length == 60 && !p.Name.Contains("<") && !p.Name.Contains("\u0007"), "the name: no tags, no control characters, at most 60", "\"" + p.Name + "\"");

            File.WriteAllText(Path.Combine(bad, MenuPackFile.FileName), "{\"apiVersion\":2,\"name\":\"Future\"}");
            log.Clear();
            Check(MenuPackFile.Read(Path.Combine(bad, MenuPackFile.FileName), L) == null && log.Any(x => x.Contains("apiVersion 2")), "another apiVersion: the whole pack is ignored, with a log line");
            File.WriteAllText(Path.Combine(bad, MenuPackFile.FileName), "{ not json");
            log.Clear();
            Check(MenuPackFile.Read(Path.Combine(bad, MenuPackFile.FileName), L) == null && log.Any(x => x.Contains("not valid JSON")), "a file that is not JSON: ignored, with a log line");

            // ---- the scene files (MenuSceneFile.cs)
            string sc = Dir(root, "scenes");
            File.WriteAllText(Path.Combine(sc, "a.blueprint"), string.Join("\n", new[] {
                "#Name:Longhouse", "#Creator:someone", "#Description:\"a house\"", "#Category:Misc",
                "#Pieces",
                "woodwall;Building;1.5;0;-2;0;0.7071068;0;0.7071068;;1;1;1",
                "fire_pit(Clone);Furniture;0,0;0,0;0,0;0;0;0;1;\"\"",
                "wood_floor;Building;2;0;2;0;0;0;1;;2;1;2",
                "too;few;fields",
                "huge;Building;999999;0;0;0;0;0;1;",
                "#SnapPoints", "0;0;0",
                "#Terrain", "Square;0;0;0;4;0",
                "#SomethingNew", "ignored;line;1;2;3;4;5;6;7;8" }));
            log.Clear();
            MenuSceneFile s = MenuSceneFile.Read(Path.Combine(sc, "a.blueprint"), 10000, L);
            Check(s != null && s.Kind == "blueprint" && s.Name == "Longhouse", "a PlanBuild .blueprint is read, with its #Name", s?.Name ?? "none");
            Check(s.Pieces.Count == 3 && s.Skipped == 2, "its #Pieces lines are pieces; #SnapPoints, #Terrain and unknown sections are skipped; bad lines left out",
                $"{s.Pieces.Count} pieces, {s.Skipped} skipped");
            Check(s.Pieces[0].Position[0] == 1.5f && Math.Abs(s.Pieces[0].Rotation[1] - 0.7071068f) < 1e-6, "blueprint fields: x;y;z then qx;qy;qz;qw");
            Check(s.Pieces[1].Prefab == "fire_pit" && s.Pieces[1].Position[0] == 0f, "a name is read up to its '(' and a ',' is a decimal point, as PlanBuild reads them", s.Pieces[1].Prefab);
            Check(s.Pieces[2].Scale[0] == 2f && s.Pieces[0].Scale[0] == 1f, "the optional scale fields are read; none means 1");

            File.WriteAllText(Path.Combine(sc, "b.vbuild"), "woodwall 0 0.7071068 0 0.7071068 1.5 0 -2\nwood_floor 0 0 0 1 2 0 2\nbroken 1 2\n");
            s = MenuSceneFile.Read(Path.Combine(sc, "b.vbuild"), 10000, L);
            Check(s != null && s.Kind == "vbuild" && s.Pieces.Count == 2 && s.Skipped == 1 && s.Pieces[0].Position[2] == -2f && Math.Abs(s.Pieces[0].Rotation[3] - 0.7071068f) < 1e-6,
                "a .vbuild is read: name qx qy qz qw x y z", $"{s?.Pieces.Count} pieces, {s?.Skipped} skipped");

            var pieces = new List<ScenePiece> {
                new ScenePiece { Prefab = "woodwall", Position = new[] { 1f, 2f, 3f }, Rotation = new[] { 0f, 0.5f, 0f, 0.8660254f } },
                new ScenePiece { Prefab = "fire_pit", Position = new[] { 0f, 0f, 0f }, Lit = false, Scale = new[] { 2f, 2f, 2f } } };
            File.WriteAllText(Path.Combine(sc, "c.json"), MenuSceneFile.ToJson("Saved", new SceneSpot { Position = new[] { 0f, 4f, -10f }, LookAt = new[] { 0f, 1f, 0f } }, null, null, pieces));
            s = MenuSceneFile.Read(Path.Combine(sc, "c.json"), 10000, L);
            Check(s != null && s.Kind == "scene" && s.Pieces.Count == 2 && s.Pieces[0].Position[2] == 3f && !s.Pieces[1].Lit && s.Pieces[1].Scale[1] == 2f && s.Pieces[0].Lit,
                "VikingOS's own scene.json, as the save command writes it, reads back the same (position, rotation, scale, lit)");
            Check(s.Camera != null && s.Camera.LookAt != null && s.Camera.Position[2] == -10f && s.CharacterPoint == null, "its camera spot reads back; a spot not saved stays unset");
            s = MenuSceneFile.Read(Path.Combine(sc, "c.json"), 1, L);
            Check(s.Pieces.Count == 1 && log.Any(x => x.Contains("over the cap of 1") && x.Contains("1 left out unread")) && s.OverCap == 1, "past the piece cap the rest are left out unread (counted, never parsed), with a log line");
            var big = new System.Text.StringBuilder("#Pieces\n");
            for (int i = 0; i < 50000; i++) big.Append("woodwall;Building;").Append(i % 100).Append(";0;0;0;0;0;1;\n");
            File.WriteAllText(Path.Combine(sc, "big.blueprint"), big.ToString());
            var clock = System.Diagnostics.Stopwatch.StartNew();
            s = MenuSceneFile.Read(Path.Combine(sc, "big.blueprint"), 10000, L);
            Check(s.Pieces.Count == 10000 && s.OverCap == 40000, "a 50,000-piece blueprint: 10,000 parsed, 40,000 counted and left out", $"{s.Pieces.Count} parsed, {s.OverCap} left out, {clock.ElapsedMilliseconds} ms");
            File.WriteAllText(Path.Combine(sc, "d.json"), "{\"apiVersion\":2,\"pieces\":[]}");
            log.Clear();
            Check(MenuSceneFile.Read(Path.Combine(sc, "d.json"), 10000, L) == null && log.Any(x => x.Contains("apiVersion 2")), "a scene.json of another apiVersion: no scene, with a log line");
            File.WriteAllText(Path.Combine(sc, "e.json"), "{\"apiVersion\":1,\"pieces\":[{\"prefab\":\"a/b\",\"position\":[0,0,0]},{\"prefab\":\"ok\",\"position\":[0,\"x\",0]},{\"prefab\":\"ok\",\"position\":[1,2,3]}]}");
            s = MenuSceneFile.Read(Path.Combine(sc, "e.json"), 10000, L);
            Check(s.Pieces.Count == 1 && s.Skipped == 2, "a piece with a path in its name, or a position that is not three numbers, is left out", $"{s.Pieces.Count} kept, {s.Skipped} left out");

            // the pack's scene fields
            string sp = Dir(root, "scenepack");
            Pack(sp, "{\"apiVersion\":1,\"name\":\"S\",\"scene\":\"a.blueprint\",\"sceneBundle\":\"guards\",\"scenePrefab\":\"Town\",\"sceneOffset\":[1,2,3],\"sceneYaw\":90," +
                     "\"camera\":{\"position\":[0,4,-10],\"lookAt\":[0,1,0]},\"characterPoint\":{\"position\":[3,0,3],\"rotation\":[0,0,0,1]}}", "a.blueprint", "guards");
            log.Clear();
            p = MenuPackFile.Read(Path.Combine(sp, MenuPackFile.FileName), L);
            Check(p.Scene != null && p.Scene.EndsWith("a.blueprint") && p.SceneBundle != null && p.ScenePrefab == "Town", "a pack names a blueprint as its scene, and a bundle file with no extension");
            Check(p.SceneOffset[1] == 2f && p.SceneYaw == 90f && p.Camera?.LookAt != null && p.CharacterPoint?.Rotation != null && p.CharacterCamera == null, "the pack's offset, turn and camera spots are read");
            Pack(sp, "{\"apiVersion\":1,\"scene\":\"town.txt\",\"sceneOffset\":[1,2]}", "town.txt");
            log.Clear();
            p = MenuPackFile.Read(Path.Combine(sp, MenuPackFile.FileName), L);
            Check(p.Scene == null && log.Any(x => x.Contains("scene \"town.txt\" must be")) && p.SceneOffset[0] == 0f, "a scene of another kind is refused; an offset that is not three numbers is ignored");

            // the example pack as it ships (its scene approved by the owner, Menu/PICKS.md): read from the repository
            string repo = AppDomain.CurrentDomain.BaseDirectory;
            while (repo != null && !Directory.Exists(Path.Combine(repo, "Menu", "ExamplePack"))) repo = Path.GetDirectoryName(repo.TrimEnd(Path.DirectorySeparatorChar));
            Check(repo != null, "the repository's Menu/ExamplePack is found", repo ?? "not found");
            if (repo != null)
            {
                string ex = Path.Combine(repo, "Menu", "ExamplePack");
                log.Clear();
                p = MenuPackFile.Read(Path.Combine(ex, "vikingos-menu.example.json"), L);
                Check(p != null && p.Name == "Example: Modded Server" && p.Scene != null && p.SplashCards.Count == 1 && p.HideButtons.Count == 2 && !log.Any(x => x.Contains("ignored")),
                    "the shipped example pack reads with nothing refused: its title, card, two hidden buttons and its scene", string.Join(" | ", log.ToArray()));
                s = p?.Scene != null ? MenuSceneFile.Read(p.Scene, 10000, L) : null;
                Check(s != null && s.Pieces.Count == 24 && s.Skipped == 0 && s.Camera != null && s.CharacterCamera != null && s.CharacterPoint != null,
                    "its scene has the 24 approved pieces and all three spots", s != null ? $"{s.Pieces.Count} pieces, {s.Skipped} skipped" : "no scene");
                Check(!File.Exists(Path.Combine(ex, MenuPackFile.FileName)), "the example is never active by itself (no vikingos-menu.json in it)");
            }

            // the .cfg reader the patcher uses
            string file = Path.Combine(cfg, "wubarrk.VikingOS.cfg");
            File.WriteAllText(file, "[9 - Main Menu]\r\n\r\n## Shows a server's menu pack\r\n# Setting type: Boolean\r\n# Default value: true\r\nUse Menu Pack = false\r\nStudio Card On Start = true\r\n");
            Check(MenuPackFile.CfgValue(file, MenuPackFile.KeyUse, "true") == "false" && MenuPackFile.CfgValue(file, MenuPackFile.KeyCard, "x") == "true", "the patcher reads both settings from the .cfg text");
            Check(MenuPackFile.CfgValue(Path.Combine(cfg, "missing.cfg"), MenuPackFile.KeyCard, "true") == "true", "no .cfg yet (a first start): the defaults");
        }
        catch (Exception e) { Check(false, "the test ran to its end", e.ToString()); }
        finally { try { Directory.Delete(root, true); } catch { } }
        Console.WriteLine($"menupack-test: {pass} pass, {fail} fail of {pass + fail} checks -> {(fail == 0 ? "PASS" : "FAIL")}");
        return fail == 0 ? 0 : 1;
    }
}
