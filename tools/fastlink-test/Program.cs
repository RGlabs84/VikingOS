using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using BarrkUI.MenuPack;
using HarmonyLib;
using Mono.Cecil;
using Mono.Cecil.Cil;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;
using YamlDotNet.Serialization;

// The offline checks of VikingOS's reader of Azumatt FastLink's servers file (Menu/FastLinkFile.cs), with YamlDotNet (what FastLink
// reads it with) as the reference. Arguments, all optional: a FastLink.dll (its own example file is read out of it, nothing of it runs)
// and any number of real servers files. No password is ever printed. One PASS/FAIL line per check, then a VERDICT with its denominator.
internal static class Program
{
    private static int _pass, _fail, _skipped;

    private static void Check(bool ok, string what, string detail = "")
    {
        if (ok) _pass++; else _fail++;
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {what}{(detail.Length > 0 ? ": " + detail : "")}");
    }

    private static void Skip(string what)
    {
        _skipped++;
        Console.WriteLine("NOT ASSESSED  " + what);
    }

    // ---- the reference: YamlDotNet, the way FastLink's fields come out of it; null when it cannot read the text
    private static List<FastLinkServer> Reference(string text)
    {
        try
        {
            var yaml = new YamlStream();
            yaml.Load(new StringReader(text.TrimStart('\uFEFF')));
            var list = new List<FastLinkServer>();
            if (yaml.Documents.Count == 0 || yaml.Documents[0].RootNode is YamlScalarNode) return list;
            foreach (KeyValuePair<YamlNode, YamlNode> pair in ((YamlMappingNode)yaml.Documents[0].RootNode).Children)
            {
                var server = new FastLinkServer { Name = ((YamlScalarNode)pair.Key).Value };
                if (pair.Value is YamlMappingNode fields)
                    foreach (KeyValuePair<YamlNode, YamlNode> field in fields.Children)
                    {
                        var node = field.Value as YamlScalarNode;
                        string v = node == null ? "" : node.Value ?? "";
                        if (node != null && node.Style == ScalarStyle.Plain && (v == "~" || v == "null" || v == "Null" || v == "NULL")) v = "";
                        switch (((YamlScalarNode)field.Key).Value)
                        {
                            case "address": server.Address = v; break;
                            case "password": server.Password = v; break;
                            case "character": server.Character = v; break;
                            case "port":
                                server.Port = v.Length == 0 ? FastLinkFile.DefaultPort
                                    : int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out int p) && p > 0 && p <= 65535 ? p : 0;
                                break;
                        }
                    }
                list.Add(server);
            }
            return list;
        }
        catch (Exception) { return null; }
    }

    // the first difference, by field name only (values may be passwords); "" when the same
    private static string Differ(List<FastLinkServer> ours, List<FastLinkServer> reference)
    {
        if (ours.Count != reference.Count) return $"{ours.Count} entries, the reference {reference.Count}";
        for (int i = 0; i < ours.Count; i++)
        {
            if (ours[i].Name != reference[i].Name) return $"entry {i + 1}: name";
            if (ours[i].Address != reference[i].Address) return $"entry {i + 1}: address";
            if (ours[i].Port != reference[i].Port) return $"entry {i + 1}: port";
            if (ours[i].Password != reference[i].Password) return $"entry {i + 1}: password";
            if (ours[i].Character != reference[i].Character) return $"entry {i + 1}: character";
        }
        return "";
    }

    private static void Same(string what, string text)
    {
        List<FastLinkServer> reference = Reference(text);
        bool ok = FastLinkFile.TryParse(text, out List<FastLinkServer> ours, out int line);
        if (reference == null) { Check(false, what, "the reference itself cannot read this case"); return; }
        string differ = ok ? Differ(ours, reference) : "refused at line " + line;
        Check(differ.Length == 0, what, differ);
    }

    private static void Refuses(string what, int atLine, string text)
    {
        bool ok = FastLinkFile.TryParse(text, out List<FastLinkServer> ours, out int line);
        Check(!ok && ours.Count == 0 && line == atLine, "refused: " + what, ok ? "it was read" : $"line {line}, expected {atLine}");
    }

    private static FastLinkServer S(string name, string address, int port) => new FastLinkServer { Name = name, Address = address, Port = port };

    private static string Names(IEnumerable<FastLinkServer> l) => string.Join(", ", l.Select(e => e.Name).ToArray());

    private static int Main(string[] args)
    {
        Usable();
        Hand();
        Refusals();
        Serialized();
        StartScreen();

        string dll = args.FirstOrDefault(a => a.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) && File.Exists(a));
        if (dll == null) Skip("FastLink's own example file: no FastLink.dll given");
        else Stock(dll);

        string[] files = args.Where(a => a.EndsWith(".yml", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (files.Length == 0) Skip("real servers files: none given");
        foreach (string file in files)
        {
            string label = Path.GetFileName(Path.GetDirectoryName(Path.GetFullPath(file))) + "/" + Path.GetFileName(file);
            if (!File.Exists(file)) { Skip(label + ": not there"); continue; }
            string text = File.ReadAllText(file);
            Same(label + " reads as the reference reads it", text);
            FastLinkFile.TryParse(text, out List<FastLinkServer> read, out _);
            Check(FastLinkFile.Usable(read).Count == 1, label + " holds one server to join", FastLinkFile.Usable(read).Count + " usable of " + read.Count);
        }

        string verdict = _fail > 0 ? "FAIL" : _skipped > 0 ? "NOT ASSESSED" : "PASS";
        Console.WriteLine($"==== VERDICT: {verdict}  ({_pass} pass, {_fail} fail, {_skipped} not assessed of {_pass + _fail + _skipped} checks)");
        return _fail > 0 ? 1 : _skipped > 0 ? 4 : 0;
    }

    private static void Usable()
    {
        var examples = new[]
        {
            S("Example Server", "example.com", 1234), S("Some IPv6 Server", "2606:2800:220:1:248:1893:25c8:1946", 4023),
            S("Passwordless IPv4 Server", "93.184.216.34", 9999), S("<color=red>Another IPv4 Server</color>", "192.0.2.146", 9999),
            S("Crossplay Server", "92.183.211.42", 9999),
        };
        Check(FastLinkFile.Usable(examples).Count == 0, "FastLink's examples are never joined", Names(FastLinkFile.Usable(examples)));
        var own = S("<color=#FFB347>My Server</color>", "203.0.113.7", 2456);
        List<FastLinkServer> mixed = FastLinkFile.Usable(examples.Concat(new[] { own }));
        Check(mixed.Count == 1 && mixed[0] == own, "one real server beside the examples: only it", Names(mixed));
        Check(!FastLinkFile.IsExample(S("Mine", "example.com", 2456)), "an example's address on another port is not the example");
        Check(FastLinkFile.IsExample(S("Example Server", " EXAMPLE.com ", 1234)), "case and spaces do not hide an example");
        List<FastLinkServer> broken = FastLinkFile.Usable(new[] { S("", "203.0.113.7", 2456), S("No address", "", 2456), S("Bad port", "203.0.113.7", 0), S("Good", "play.example.net", 2456) });
        Check(broken.Count == 1 && broken[0].Name == "Good", "no name, no address or a port that is not one: left out", Names(broken));
        Check(FastLinkFile.PlainName("<color=#FFB347>Wubarrks <b>New</b> Dawn</color>") == "Wubarrks New Dawn", "a name's tags are left out of the log");
        string coloured = "<color=#FFB347>Wubarrks <b>New</b> <i>Dawn</i></color>";
        Check(FastLinkFile.Label(coloured) == coloured, "the button keeps the name's colour, bold and italic");
        Check(FastLinkFile.Label("<size=300>Big</size><br><sprite=1>\nTwo") == "Big Two", "the button drops other tags and line breaks", FastLinkFile.Label("<size=300>Big</size><br><sprite=1>\nTwo"));
        string cut = FastLinkFile.Label("<color=red>" + new string('a', 90) + "</color>");
        Check(cut.Length == 40 && cut.EndsWith("\u2026"), "a very long name is cut on the button", cut.Length + " characters");
    }

    private static void Hand()
    {
        Same("comments, a tagged name, the fields FastLink documents",
            "# my servers\n#! a build note\n<color=#FFB347>New Dawn</color>:   # the main one\n  address: 203.0.113.7   # here\n  port: 2456\n  password: pa#ss\n" +
            "  description: Long-term world, twice the size. Needs the pack.\n  joindelay: 30s\n  discord: https://discord.gg/example\n  ispvp: true\n");
        Same("CRLF, a byte-order mark, a document start", "\uFEFF---\r\nOne:\r\n  address: example.net\r\n  port: 4456\r\n  password: secret phrase\r\n\r\nTwo:\r\n  address: 2001:db8::7\r\n  character: Ragnar\r\n");
        Same("no port given: 2456", "A:\n  address: example.net\n");
        Same("quoted names and values", "'It''s here':\n  address: \"example.net\"\n  password: 'a''b # c: d'\n\"Say \\\"hi\\\"\":\n  address: example.org\n  password: \"x\\ty\\\\z\\u00e9\"\n  port: '4456'\n");
        Same("quoted text over several lines", "A:\n  address: example.net\n  description: \"one\n    two\n\n    three \\\n    four\"\n  password: 'five\n\n\n    six'\n");
        Same("block text", "A:\n  description: |\n    kept line\n      deeper\n\n    after a gap\n  address: example.net\nB:\n  description: >-\n    folded\n    into one\n\n    second\n  address: example.org\n  password: |-\n    blockpass\n");
        Same("unquoted text over several lines", "A:\n  description: one\n    two\n\n    three\n  address:\n    example.net\n");
        Same("an empty entry, empty and null values", "Nothing:\nA:\n  address: example.net\n  password:\n  character: ~\n");
        Same("an empty file", "");
        Same("only comments", "# nothing here yet\n\n");
        Same("an indent of four", "A:\n    address: example.net\n    port: 9\n");
    }

    private static void Refusals()
    {
        Refuses("a flow mapping", 1, "A: {address: example.net, port: 1}\n");
        Refuses("a flow list", 2, "A:\n  address: [a, b]\n");
        Refuses("an anchor", 2, "A:\n  password: &p secret\n");
        Refuses("an alias", 3, "A:\n  address: x\n  password: *p\n");
        Refuses("a tag", 2, "A:\n  port: !!int 5\n");
        Refuses("a tab in the indent", 2, "A:\n\taddress: x\n");
        Refuses("the same name twice", 3, "A:\n  address: x\nA:\n  address: y\n");
        Refuses("the same field twice", 3, "A:\n  address: x\n  address: y\n");
        Refuses("': ' inside unquoted text", 2, "A:\n  description: PvE: weekly\n");
        Refuses("a quote never closed", 2, "A:\n  password: \"open\n");
        Refuses("a list instead of servers", 1, "- address: x\n");
        Refuses("a line that is not a key", 1, "just words\n");
        Refuses("an indent that steps back", 4, "A:\n    address: x\n    port: 1\n  password: y\n");
    }

    // what FastLink's own editor writes: YamlDotNet's serializer, on values that need quoting
    private static void Serialized()
    {
        ISerializer serializer = new SerializerBuilder().Build();
        string[] values =
        {
            "simple", "with space", "with # hash", "#lead", "a: b", "ends:", "quote'single", "dq\"uote", "back\\slash", "{braces}", "[x]", "*star", "&amp",
            "!bang", "|pipe", ">gt", "%pct", "@at", "`tick", "true", "null", "~", "123", "0x1F", " lead", "trail ", "tab\there", "two\nlines",
            "\u16B1 \u00DCn\u00EFcode", "emoji \U0001F600", "-dash", "- item", "?q", ":colon", ",comma", "all ' \" \\ # : {", "",
            string.Join(" ", Enumerable.Repeat("a long description of a server that keeps going", 6).ToArray()), "para one\n\npara two\n", "  indented\n    more",
        };
        int same = 0;
        var wrong = new List<int>();
        for (int i = 0; i < values.Length; i++)
        {
            string v = values[i];
            var file = new Dictionary<string, Dictionary<string, object>>
            {
                [i % 3 == 0 ? "<color=#FFB347>Server " + i + "</color>" : i % 3 == 1 ? "Name: with colon " + i : "plain " + i] = new Dictionary<string, object>
                {
                    ["address"] = "203.0.113.7", ["port"] = (ushort)2456, ["password"] = v, ["description"] = v, ["character"] = v,
                },
                ["second"] = new Dictionary<string, object> { ["address"] = "example.net", ["port"] = (ushort)4456 },
            };
            string text = serializer.Serialize(file);
            List<FastLinkServer> reference = Reference(text);
            if (reference != null && FastLinkFile.TryParse(text, out List<FastLinkServer> ours, out _) && Differ(ours, reference).Length == 0) same++;
            else wrong.Add(i);
        }
        Check(same == values.Length, "values as FastLink's editor writes them read as the reference reads them",
            $"{same} of {values.Length}" + (wrong.Count > 0 ? ", differing: value " + string.Join(", ", wrong.Select(x => x.ToString()).ToArray()) : ""));
    }

    // ---- a start screen under Harmony: Start() calls SetupGui() and then does the rest of the start-up
    private static bool _rest, _ours;
    private static string _logged = "";

    private sealed class StandInStartup
    {
        [MethodImpl(MethodImplOptions.NoInlining)] internal void Start() { SetupGui(); _rest = true; }
        [MethodImpl(MethodImplOptions.NoInlining)] private void SetupGui() { }
    }

    private static void OtherModsPostfix() => throw new NullReferenceException("another mod's");
    private static void OurPostfix() => _ours = true;
    private static Exception OurFinalizer(Exception __exception) { _ours = true; return StartScreenGuard.Contain(__exception, s => _logged = s); }

    private static Exception RunStart()
    {
        _rest = _ours = false;
        _logged = "";
        try { new StandInStartup().Start(); return null; }
        catch (Exception e) { return e; }
    }

    private static void StartScreen()
    {
        var harmony = new Harmony("vos.fastlink.test");
        var setupGui = AccessTools.Method(typeof(StandInStartup), "SetupGui");
        HarmonyMethod Ours(string name, int priority = -1) => new HarmonyMethod(typeof(Program), name) { priority = priority };
        var fastLinks = new HarmonyMethod(AccessTools.Method(typeof(FastLink.Util.StandInTooltip), "Postfix"));

        harmony.Patch(setupGui, postfix: fastLinks);
        harmony.Patch(setupGui, postfix: Ours(nameof(OurPostfix), Priority.Last));
        Exception thrown = RunStart();
        Check(thrown is NullReferenceException && !_ours && !_rest, "the fault: FastLink's error skips a later postfix and cuts Start short",
            $"thrown {thrown?.GetType().Name ?? "nothing"}, postfix ran {_ours}, rest of Start ran {_rest}");

        harmony.UnpatchSelf();
        harmony.Patch(setupGui, postfix: fastLinks);
        harmony.Patch(setupGui, finalizer: Ours(nameof(OurFinalizer)));
        thrown = RunStart();
        Check(thrown == null && _ours && _rest, "VikingOS's finalizer: its work runs, the error ends there, the rest of Start runs",
            $"thrown {thrown?.GetType().Name ?? "nothing"}, ours ran {_ours}, rest of Start ran {_rest}");
        Check(_logged.Contains("StandInTooltip"), "the ended error is written to the log with its stack");

        harmony.UnpatchSelf();
        harmony.Patch(setupGui, postfix: Ours(nameof(OtherModsPostfix)));
        harmony.Patch(setupGui, finalizer: Ours(nameof(OurFinalizer)));
        thrown = RunStart();
        Check(thrown is NullReferenceException && _ours && !_rest && _logged.Length == 0, "an error that is not FastLink's is left to travel",
            $"thrown {thrown?.GetType().Name ?? "nothing"}, ours ran {_ours}");
        harmony.UnpatchSelf();
    }

    // FastLink's example file: the lines its Servers.Init appends to a new file
    private static void Stock(string dll)
    {
        using (var sha = SHA256.Create())
            Console.WriteLine($"FastLink.dll: sha256 {BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(dll))).Replace("-", "").ToLowerInvariant()}");
        var text = new StringBuilder();
        using (AssemblyDefinition asm = AssemblyDefinition.ReadAssembly(dll))
        {
            MethodDefinition init = asm.MainModule.GetType("FastLink.Patches.Servers")?.Methods.FirstOrDefault(m => m.Name == "Init");
            foreach (Instruction i in init?.Body.Instructions ?? new Mono.Collections.Generic.Collection<Instruction>())
                if (i.OpCode == OpCodes.Ldstr && i.Next?.Operand is MethodReference next && next.Name == "AppendLine")
                    text.Append((string)i.Operand).Append("\r\n");
        }
        if (text.Length == 0) { Skip("FastLink's own example file: this FastLink.dll does not write one the way VikingOS knows"); return; }
        Same("FastLink's own example file reads as the reference reads it", text.ToString());
        FastLinkFile.TryParse(text.ToString(), out List<FastLinkServer> read, out _);
        Check(read.Count > 0 && FastLinkFile.Usable(read).Count == 0, "none of its example servers is joined", $"{FastLinkFile.Usable(read).Count} usable of {read.Count}");
    }
}

namespace FastLink.Util
{
    // throws from a FastLink namespace, as FastLink's ServerTooltip.Build did
    internal static class StandInTooltip
    {
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void Postfix() => throw new System.NullReferenceException("a stand-in for FastLink's");
    }
}
