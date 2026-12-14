// Azumatt FastLink's servers file (BepInEx/config/Azumatt.FastLink_servers.yml), read as it is: a YAML map of server name to fields.
// The Start button joins from it (Menu/StartJoin.cs); FastLink need not be installed, and nothing in the file is VikingOS's own.
// A reader of exactly the YAML such a file is made of, so VikingOS takes no YAML library: block mappings, plain and quoted text,
// comments, | and > blocks, text carried over several lines. Anything else (flow lists, anchors, tags) refuses the WHOLE file with the
// line number: a password read wrongly is worse than a Start button left as Valheim's. No line's text is ever put in a message: the
// file holds passwords. tools/fastlink-test compiles this file and holds it against YamlDotNet. No game types here.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BarrkUI.MenuPack
{
    internal sealed class FastLinkServer
    {
        internal string Name = "", Address = "", Password = "", Character = "";
        internal int Port = FastLinkFile.DefaultPort;   // 0: the file gives a port that is not one
    }

    internal static class FastLinkFile
    {
        internal const string FileName = "Azumatt.FastLink_servers.yml";
        internal const int DefaultPort = 2456;

        // FastLink writes these into a new file when there is none (FastLink 1.5.3, Patches/Servers.Init): placeholders, not anyone's
        // server. A player who only installed FastLink has exactly these, so they never count.
        private static readonly string[] Examples =
        {
            "example.com:1234", "2606:2800:220:1:248:1893:25c8:1946:4023", "93.184.216.34:9999", "192.0.2.146:9999", "92.183.211.42:9999",
        };

        internal static bool IsExample(FastLinkServer s) => Array.IndexOf(Examples, s.Address.Trim().ToLowerInvariant() + ":" + s.Port) >= 0;

        // the entries Start may join, in the file's order: named, with an address and a port, and not one of FastLink's examples
        internal static List<FastLinkServer> Usable(IEnumerable<FastLinkServer> servers)
        {
            var list = new List<FastLinkServer>();
            foreach (FastLinkServer s in servers)
                if (s.Name.Trim().Length > 0 && s.Address.Trim().Length > 0 && s.Port > 0 && !IsExample(s))
                    list.Add(s);
            return list;
        }

        // a server's name as the Start button shows it: the file's colours, bold and italic stay; other tags and line breaks go; a very
        // long name is cut
        internal static string Label(string name)
        {
            string s = System.Text.RegularExpressions.Regex.Replace(name ?? "", "[\\r\\n\\t]+", " ");
            s = System.Text.RegularExpressions.Regex.Replace(s, "<(?!/?(color|b|i)(=[^<>]*)?>)[^<>]*>", "",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
            string plain = PlainName(s).Trim();
            return plain.Length > 40 ? plain.Substring(0, 39).TrimEnd() + "\u2026" : s;
        }

        // a server's name without its rich-text tags (for a log line)
        internal static string PlainName(string name) => System.Text.RegularExpressions.Regex.Replace(name, "<[^<>]*>", "");

        // Every entry of the file, in its order. False: badLine is the line (from 1) where reading stopped, and there are no entries.
        internal static bool TryParse(string text, out List<FastLinkServer> servers, out int badLine)
        {
            var reader = new Reader(text);
            try
            {
                servers = reader.Read();
                badLine = 0;
                return true;
            }
            catch (Unreadable)
            {
                servers = new List<FastLinkServer>();
                badLine = reader.At + 1;
                return false;
            }
        }

        private sealed class Unreadable : Exception { }

        private sealed class Reader
        {
            private readonly string[] _lines;
            internal int At;   // the line being read, from 0

            internal Reader(string text)
            {
                _lines = (text ?? "").TrimStart('\uFEFF').Split('\n');
                for (int i = 0; i < _lines.Length; i++) _lines[i] = _lines[i].TrimEnd('\r');
            }

            private static Exception Bad() => new Unreadable();

            private static int Indent(string line)
            {
                int n = 0;
                while (n < line.Length && line[n] == ' ') n++;
                if (n < line.Length && line[n] == '\t' && line.Trim().Length > 0) throw Bad();   // YAML: no tabs in the indent
                return n;
            }

            private static bool Empty(string line)
            {
                string t = line.TrimStart(' ', '\t');
                return t.Length == 0 || t[0] == '#';
            }

            internal List<FastLinkServer> Read()
            {
                var servers = new List<FastLinkServer>();
                var names = new HashSet<string>(StringComparer.Ordinal);
                for (At = 0; At < _lines.Length;)
                {
                    string line = _lines[At];
                    if (Empty(line) || line.TrimEnd() == "---") { At++; continue; }
                    if (line.TrimEnd() == "...") break;
                    if (Indent(line) != 0) throw Bad();
                    int colon;
                    string name = Key(line, 0, out colon);
                    if (!names.Add(name)) throw Bad();   // the same name twice: not YAML
                    string rest = line.Substring(colon + 1).Trim();
                    var server = new FastLinkServer { Name = name };
                    if (rest.Length > 0 && rest[0] != '#' && rest != "{}" && rest != "~" && rest != "null") throw Bad();
                    At++;
                    Fields(server);
                    servers.Add(server);
                }
                return servers;
            }

            // the indented "key: value" lines under a server's name
            private void Fields(FastLinkServer server)
            {
                int indent = -1;
                var keys = new HashSet<string>(StringComparer.Ordinal);
                while (At < _lines.Length)
                {
                    string line = _lines[At];
                    if (Empty(line)) { At++; continue; }
                    int here = Indent(line);
                    if (here == 0) return;
                    if (indent < 0) indent = here;
                    if (here != indent) throw Bad();
                    int colon;
                    string key = Key(line, here, out colon);
                    if (!keys.Add(key)) throw Bad();
                    string value = Value(line, colon + 1, indent);
                    switch (key)
                    {
                        case "address": server.Address = value; break;
                        case "password": server.Password = value; break;
                        case "character": server.Character = value; break;
                        case "port":
                            int port;
                            server.Port = value.Length == 0 ? DefaultPort
                                : int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out port) && port > 0 && port <= 65535 ? port : 0;
                            break;
                    }
                }
            }

            // the key that starts at column `from`, and the column of its ':' (which a space or the line's end must follow)
            private string Key(string line, int from, out int colon)
            {
                char first = line[from];
                if (first == '"' || first == '\'')
                {
                    int i = from;
                    string key = Quoted(line, ref i, false);
                    while (i < line.Length && line[i] == ' ') i++;
                    if (i >= line.Length || line[i] != ':' || (i + 1 < line.Length && line[i + 1] != ' ')) throw Bad();
                    colon = i;
                    return key;
                }
                if ("[]{}&*!|>%@`,#?:-".IndexOf(first) >= 0 && (first != '-' && first != '?' && first != ':' || from + 1 >= line.Length || line[from + 1] == ' ')) throw Bad();
                for (int i = from; i < line.Length; i++)
                {
                    if (line[i] == '#' && i > from && (line[i - 1] == ' ' || line[i - 1] == '\t')) break;
                    if (line[i] == ':' && (i + 1 == line.Length || line[i + 1] == ' ' || line[i + 1] == '\t'))
                    {
                        colon = i;
                        return line.Substring(from, i - from).TrimEnd();
                    }
                }
                throw Bad();
            }

            // the value after a field's ':', which may carry over to deeper-indented lines; At is left on the line after it
            private string Value(string line, int from, int indent)
            {
                int i = from;
                while (i < line.Length && (line[i] == ' ' || line[i] == '\t')) i++;
                if (i >= line.Length || line[i] == '#')
                {
                    At++;
                    // nothing on the key's line: no value, or one that starts on the next, deeper lines
                    int next = At;
                    while (next < _lines.Length && Empty(_lines[next])) next++;
                    if (next >= _lines.Length || Indent(_lines[next]) <= indent) return "";
                    At = next;
                    string start = _lines[At].Substring(Indent(_lines[At]));
                    return Value(_lines[At], _lines[At].Length - start.Length, indent);
                }
                char first = line[i];
                if (first == '"' || first == '\'')
                {
                    string quoted = Quoted(line, ref i, true);
                    string tail = _lines[At].Substring(i).Trim();   // Quoted may have moved At to the closing line
                    if (tail.Length > 0 && tail[0] != '#') throw Bad();
                    At++;
                    return quoted;
                }
                if (first == '|' || first == '>') return Block(line.Substring(i), indent);
                if ("[]{}&*!%@`,".IndexOf(first) >= 0 || ((first == '-' || first == '?' || first == ':') && (i + 1 >= line.Length || line[i + 1] == ' '))) throw Bad();
                return Plain(line.Substring(i), indent);
            }

            // unquoted text: up to a comment, and on over deeper-indented lines (folded)
            private string Plain(string first, int indent)
            {
                var text = new StringBuilder();
                bool ended = false;
                string part = Cut(first, out ended);
                text.Append(part);
                At++;
                int blanks = 0;
                while (!ended && At < _lines.Length)
                {
                    string line = _lines[At];
                    if (line.Trim().Length == 0) { blanks++; At++; continue; }
                    if (Indent(line) <= indent || line.TrimStart()[0] == '#') break;
                    part = Cut(line.Trim(), out ended);
                    text.Append(blanks > 0 ? new string('\n', blanks) : " ").Append(part);
                    blanks = 0;
                    At++;
                }
                string value = text.ToString();
                return value == "~" || value == "null" || value == "Null" || value == "NULL" ? "" : value;
            }

            private static string Cut(string s, out bool comment)
            {
                comment = false;
                for (int i = 1; i < s.Length; i++)
                    if (s[i] == '#' && (s[i - 1] == ' ' || s[i - 1] == '\t')) { s = s.Substring(0, i); comment = true; break; }
                s = s.TrimEnd();
                // "key: value" inside unquoted text is a YAML error, not text
                if (s.IndexOf(": ", StringComparison.Ordinal) >= 0 || s.EndsWith(":", StringComparison.Ordinal)) throw Bad();
                return s;
            }

            // text in quotes from column i of this line; it may close on a later line. i ends on the column after the closing quote.
            private string Quoted(string line, ref int i, bool mayRunOn)
            {
                int opened = At;   // a quote never closed is reported where it opened
                char quote = line[i++];
                var text = new StringBuilder();
                int kept = 0;   // text before this is not to be trimmed at a line break (it came from an escape)
                while (true)
                {
                    if (i >= line.Length)
                    {
                        if (!mayRunOn) throw Bad();
                        // a line break inside quotes: trailing spaces go, one break folds to a space, each empty line to a newline
                        while (text.Length > kept && (text[text.Length - 1] == ' ' || text[text.Length - 1] == '\t')) text.Length--;
                        int empties = 0;
                        do
                        {
                            if (++At >= _lines.Length) { At = opened; throw Bad(); }
                            line = _lines[At];
                            if (line.Trim().Length == 0) empties++;
                        } while (line.Trim().Length == 0);
                        text.Append(empties > 0 ? new string('\n', empties) : " ");
                        i = 0;
                        while (i < line.Length && (line[i] == ' ' || line[i] == '\t')) i++;
                        continue;
                    }
                    char c = line[i++];
                    if (c == quote)
                    {
                        if (quote == '\'' && i < line.Length && line[i] == '\'') { text.Append('\''); i++; continue; }
                        return text.ToString();
                    }
                    if (c != '\\' || quote != '"') { text.Append(c); continue; }
                    if (i >= line.Length)
                    {
                        // a backslash at the line's end: the break is not there at all
                        if (!mayRunOn || ++At >= _lines.Length) { At = opened; throw Bad(); }
                        line = _lines[At];
                        i = 0;
                        while (i < line.Length && (line[i] == ' ' || line[i] == '\t')) i++;
                        kept = text.Length;
                        continue;
                    }
                    char e = line[i++];
                    switch (e)
                    {
                        case '0': text.Append('\0'); break;
                        case 'a': text.Append('\a'); break;
                        case 'b': text.Append('\b'); break;
                        case 't': case '\t': text.Append('\t'); break;
                        case 'n': text.Append('\n'); break;
                        case 'v': text.Append('\v'); break;
                        case 'f': text.Append('\f'); break;
                        case 'r': text.Append('\r'); break;
                        case 'e': text.Append('\u001b'); break;
                        case ' ': case '"': case '/': case '\\': case '\'': text.Append(e); break;
                        case 'N': text.Append('\u0085'); break;
                        case '_': text.Append('\u00A0'); break;
                        case 'L': text.Append('\u2028'); break;
                        case 'P': text.Append('\u2029'); break;
                        case 'x': text.Append(Code(line, ref i, 2)); break;
                        case 'u': text.Append(Code(line, ref i, 4)); break;
                        case 'U': text.Append(Code(line, ref i, 8)); break;
                        default: throw Bad();
                    }
                    kept = text.Length;
                }
            }

            private static string Code(string line, ref int i, int digits)
            {
                int code;
                if (i + digits > line.Length || !int.TryParse(line.Substring(i, digits), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out code)) throw Bad();
                i += digits;
                if (code >= 0xD800 && code <= 0xDFFF) return ((char)code).ToString();   // half of a surrogate pair, as written
                if (code < 0 || code > 0x10FFFF) throw Bad();
                return char.ConvertFromUtf32(code);
            }

            // a | (kept lines) or > (folded lines) block under a field
            private string Block(string header, int indent)
            {
                bool folded = header[0] == '>';
                char chomp = ' ';
                int given = 0;
                for (int i = 1; i < header.Length; i++)
                {
                    char c = header[i];
                    if (c == '-' || c == '+') chomp = c;
                    else if (c >= '1' && c <= '9') given = c - '0';
                    else if (c == ' ' || c == '\t') { string rest = header.Substring(i).Trim(); if (rest.Length > 0 && rest[0] != '#') throw Bad(); break; }
                    else throw Bad();
                }
                At++;
                var lines = new List<string>();
                int content = given > 0 ? indent + given : -1;
                for (; At < _lines.Length; At++)
                {
                    string line = _lines[At];
                    int spaces = 0;
                    while (spaces < line.Length && line[spaces] == ' ') spaces++;
                    if (spaces == line.Length) { lines.Add(content > 0 && spaces > content ? line.Substring(content) : ""); continue; }
                    if (spaces <= indent) break;
                    if (content < 0) content = spaces;
                    if (spaces < content) throw Bad();
                    lines.Add(line.Substring(content));
                }
                int last = lines.Count;
                while (last > 0 && lines[last - 1].Length == 0) last--;
                var text = new StringBuilder();
                for (int i = 0; i < last; i++)
                {
                    if (i > 0)
                    {
                        // folded: a break between two ordinary lines is a space; around empty or deeper-indented lines it stays
                        bool fold = folded && lines[i].Length > 0 && lines[i][0] != ' ' && lines[i][0] != '\t';
                        int before = i - 1;
                        while (before >= 0 && lines[before].Length == 0) before--;
                        bool plainBefore = before >= 0 && lines[before][0] != ' ' && lines[before][0] != '\t';
                        if (fold && plainBefore) text.Append(lines[i - 1].Length == 0 ? "" : " ");
                        else text.Append('\n');
                    }
                    text.Append(lines[i]);
                }
                if (chomp != '-' && last > 0) text.Append('\n');
                if (chomp == '+') for (int i = last; i < lines.Count; i++) text.Append('\n');
                return text.ToString();
            }
        }
    }
}
