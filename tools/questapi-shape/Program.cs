using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using BarrkUI.Quests;

// The quest mod's API as VikingOS reads it: a given QuestMod.dll against the frozen contract and against what VikingOS binds.
// One PASS/FAIL line per check, then a VERDICT line with its denominator. See QuestApiShape.csproj for how to run it.
internal static class Program
{
    private static int _pass, _fail;

    private static void Check(bool ok, string id, string what, string detail)
    {
        if (ok) _pass++; else _fail++;
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {id}  {what}: {detail}");
    }

    // Written exactly as the quest mod's own rig writes the contract (QuestieMcTreasure tools\quest-offline\Program.cs, Contract()).
    private static List<string> Shape(Type t)
    {
        var lines = new List<string> { "type " + t.FullName };
        foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.Static).OrderBy(f => f.Name, StringComparer.Ordinal))
            if (f.IsLiteral) lines.Add($"const {f.FieldType.FullName} {f.Name} = {f.GetRawConstantValue()}");
        foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly).OrderBy(m => m.Name, StringComparer.Ordinal).ThenBy(m => m.ToString(), StringComparer.Ordinal))
            lines.Add("method " + m.ToString());
        return lines;
    }

    private static int Main(string[] args)
    {
        string here = AppDomain.CurrentDomain.BaseDirectory;
        string contractPath = Path.Combine(here, "QUESTINGQUEST-API.contract.txt");
        List<string> frozen = File.ReadAllLines(contractPath).Select(l => l.TrimEnd('\r')).Where(l => l.Trim().Length > 0).ToList();

        // Offline part first: VikingOS's list against the frozen copy (needs no DLL).
        var missingFromContract = QuestApiShape.Used.Where(u => !frozen.Contains(u)).ToList();
        Check(missingFromContract.Count == 0, "Q1", "every member VikingOS binds is in the frozen contract",
            missingFromContract.Count == 0 ? $"{QuestApiShape.Used.Length} of {QuestApiShape.Used.Length}" : $"{missingFromContract.Count} not in it: " + string.Join(" || ", missingFromContract));
        Check(frozen.Contains("const System.Int32 ApiVersion = " + QuestApiShape.ApiVersion), "Q2", "the frozen contract is the ApiVersion this build reads",
            "ApiVersion " + QuestApiShape.ApiVersion);

        string dll = args.Length > 0 ? args[0] : null;
        if (string.IsNullOrEmpty(dll) || !File.Exists(dll))
        {
            Console.WriteLine($"NOT ASSESSED  Q3-Q5  the given QuestMod.dll against the contract: {(string.IsNullOrEmpty(dll) ? "no DLL given" : "no file at the path given")}");
            Console.WriteLine($"==== VERDICT: {(_fail > 0 ? "FAIL" : "NOT ASSESSED")}  ({_pass} pass, {_fail} fail, 3 not assessed of {_pass + _fail + 3} checks)");
            return _fail > 0 ? 1 : 4;
        }
        dll = Path.GetFullPath(dll);
        using (var sha = SHA256.Create())
            Console.WriteLine($"QuestMod.dll: sha256 {BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(dll))).Replace("-", "").ToLowerInvariant()}");

        // UnityEngine and the rest resolve from the DLL's own folder first, then libs-Tools.
        string libs = Path.GetFullPath(Path.Combine(here, "..", "..", "..", "..", "..", "..", "libs-Tools"));
        string[] folders = { Path.GetDirectoryName(dll), libs, Path.Combine(libs, "1.0") };
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string name = new AssemblyName(e.Name).Name + ".dll";
            foreach (string f in folders)
            {
                string p = Path.Combine(f, name);
                if (File.Exists(p)) return Assembly.LoadFrom(p);
            }
            return null;
        };

        List<string> built;
        try
        {
            Type api = Assembly.LoadFrom(dll).GetType(QuestApiShape.TypeName, true);
            built = Shape(api);
        }
        catch (Exception ex)
        {
            Check(false, "Q3", "the given DLL has the type " + QuestApiShape.TypeName, ex.GetType().Name + ": " + ex.Message);
            Console.WriteLine($"==== VERDICT: FAIL  ({_pass} pass, {_fail} fail of {_pass + _fail} checks)");
            return 1;
        }

        var missing = frozen.Where(l => !built.Contains(l)).ToList();
        var added = built.Where(l => !frozen.Contains(l)).ToList();
        Check(missing.Count == 0, "Q3", "the given DLL has every line of the frozen contract, unchanged",
            missing.Count == 0 ? $"{frozen.Count} of {frozen.Count} lines" : $"{missing.Count} of {frozen.Count} missing or changed: " + string.Join(" || ", missing.Take(5)));
        Check(added.Count == 0, "Q4", "the given DLL adds nothing the frozen contract does not list",
            added.Count == 0 ? $"{built.Count} members, none unlisted" : $"{added.Count} not in the contract: " + string.Join(" || ", added.Take(5)));
        var unbound = QuestApiShape.Used.Where(u => !built.Contains(u)).ToList();
        Check(unbound.Count == 0, "Q5", "every member VikingOS binds is in the given DLL",
            unbound.Count == 0 ? $"{QuestApiShape.Used.Length} of {QuestApiShape.Used.Length}" : $"{unbound.Count} missing: " + string.Join(" || ", unbound));

        Console.WriteLine($"==== VERDICT: {(_fail == 0 ? "PASS" : "FAIL")}  ({_pass} pass, {_fail} fail of {_pass + _fail} checks)");
        return _fail == 0 ? 0 : 1;
    }
}
