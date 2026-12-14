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
