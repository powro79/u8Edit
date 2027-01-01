using EditorIntegration;
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Xml;
using System.Xml.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace U8Edit
{
    internal static class Transforms
    {
        public static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        public static readonly string[][] Groups =
        {
            new[]
            {
                "Uppercase",
                "Lowercase",
                "Tabs to spaces",
                "Spaces to tabs",
                "Trim trailing whitespace",
                "Remove empty lines"
            },
            new[]
            {
                "Sort ascending",
                "Sort descending",
                "Remove duplicate lines",
                "Add prefix",
                "Remove prefix",
                "Add suffix",
                "Remove suffix"
            },
            new[]
            {
                "Format JSON",
                "Minify JSON",
                "Escape JSON string",
                "Unescape JSON string",
                "Format XML",
                "Minify XML"
            },
            new[]
            {
                "Base64 encode",
                "Base64 decode",
                "URL encode",
                "URL decode"
            }
        };
        public static string Run(string name, string text, int width, string arg = "", int initialColumn = 0)
        {
            switch (name)
            {
                case "Uppercase":
                    return text.ToUpperInvariant();
                case "Lowercase":
                    return text.ToLowerInvariant();
                case "Format JSON":
                case "Minify JSON":
                    // Preserve number tokens, duplicate keys and string escapes verbatim.
                    return JsonLayout.Format(text, name == "Format JSON");
                case "Escape JSON string":
                    return JsonConvert.ToString(text);
                case "Unescape JSON string":
                    JsonLayout.Format(text, false);
                    if (!text.TrimStart().StartsWith("\"", StringComparison.Ordinal))
                        throw new FormatException(Ui.Text["Transform.Quoted"]);
                    return JsonConvert.DeserializeObject<string>(text);
                case "Format XML":
                case "Minify XML":
                    var options = new XmlReaderSettings
                    {
                        DtdProcessing = DtdProcessing.Prohibit,
                        XmlResolver = null,
                        IgnoreWhitespace = false
                    };
                    using (var reader = XmlReader.Create(new StringReader(text), options))
                    {
                        var doc = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
                        bool indent = name == "Format XML";
                        // Only discard layout between element children. Preserve mixed content and xml:space.
                        foreach (var e in doc.Descendants())
                        {
                            if (!e.Elements().Any())
                                continue;
                            var space = e.AncestorsAndSelf().Select(x => (string)x.Attribute(XNamespace.Xml + "space")).FirstOrDefault(s => s != null);
                            if (space != "preserve" && e.Nodes().OfType<XText>().All(IsXmlLayout))
                                e.Nodes().OfType<XText>().Remove();
                            else if (indent && !(e.FirstNode is XText))
                                // Signal mixed content before the writer can indent the first child.
                                e.AddFirst(new XText(""));
                        }

                        return (doc.Declaration == null ? "" : doc.Declaration + (indent ? Environment.NewLine : "")) + doc.ToString(indent ? SaveOptions.None : SaveOptions.DisableFormatting);
                    }

                case "Base64 encode":
                    return Convert.ToBase64String(Utf8.GetBytes(text));
                case "Base64 decode":
                    return Utf8.GetString(Convert.FromBase64String(text));
                case "URL encode":
                    return System.Web.HttpUtility.UrlEncode(text, Utf8);
                case "URL decode":
                    if (Regex.IsMatch(text, "%(?![0-9a-fA-F]{2})"))
                        throw new FormatException(Ui.Text["Transform.Escape"]);
                    return System.Web.HttpUtility.UrlDecode(text, Utf8);
            }

            var parts = Regex.Split(text, "(\r\n|\r|\n)");
            var lines = new List<string>();
            var breaks = new List<string>();
            for (int i = 0; i < parts.Length; i += 2)
            {
                if (i == parts.Length - 1 && i > 0 && parts[i].Length == 0)
                    break;
                lines.Add(parts[i]);
                breaks.Add(i + 1 < parts.Length ? parts[i + 1] : "");
            }

            bool finalBreak = breaks.Count > 0 && breaks.Last() != "";
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (name == "Sort ascending" || name == "Sort descending")
            {
                lines = (name == "Sort ascending" ? lines.OrderBy(s => s, StringComparer.Ordinal) : lines.OrderByDescending(s => s, StringComparer.Ordinal)).ToList();
            }

            var result = new StringBuilder();
            string trailing = "";
            for (int i = 0; i < lines.Count; i++)
            {
                string s = lines[i];
                switch (name)
                {
                    case "Remove duplicate lines":
                        if (!seen.Add(s))
                            continue;
                        break;
                    case "Remove empty lines":
                        if (s.Length == 0)
                            continue;
                        break;
                    case "Tabs to spaces":
                    case "Spaces to tabs":
                        s = Tabs(s, width, name == "Tabs to spaces", i == 0 ? initialColumn : 0);
                        break;
                    case "Trim trailing whitespace":
                        s = s.TrimEnd(' ', '\t');
                        break;
                    case "Add prefix":
                        s = arg + s;
                        break;
                    case "Add suffix":
                        s += arg;
                        break;
                    case "Remove prefix":
                        if (s.StartsWith(arg, StringComparison.Ordinal))
                            s = s.Substring(arg.Length);
                        break;
                    case "Remove suffix":
                        if (s.EndsWith(arg, StringComparison.Ordinal))
                            s = s.Substring(0, s.Length - arg.Length);
                        break;
                }

                result.Append(s).Append(breaks[i]);
                trailing = breaks[i];
            }

            if (!finalBreak && trailing.Length > 0)
                result.Length -= trailing.Length;
            return result.ToString();
        }

        // Other Unicode spaces, including nonbreaking spaces, are XML character data.
        static bool IsXmlLayout(XText text) => !(text is XCData) &&
            text.Value.All(c => c == ' ' || c == '\t' || c == '\r' || c == '\n');

        static string Tabs(string text, int width, bool expand, int col)
        {
            var b = new StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                int stop = width - col % width;
                if (text[i] == '\t')
                {
                    b.Append(expand ? new string (' ', stop) : "\t");
                    col += stop;
                }
                else if (!expand && text[i] == ' ' && i + stop <= text.Length && string.CompareOrdinal(text, i, new string (' ', stop), 0, stop) == 0)
                {
                    b.Append('\t');
                    col += stop;
                    i += stop - 1;
                }
                else
                {
                    b.Append(text[i]);
                    col++;
                }
            }

            return b.ToString();
        }
    }

    // Validate the JSON grammar and change only whitespace outside strings.
    internal static class JsonLayout
    {
        static readonly Regex Token = new Regex(@"\G(?:[ \t\r\n]+|""(?:[^""\\\x00-\x1f]|\\(?:[""\\/bfnrt]|u[0-9a-fA-F]{4}))*""|-?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?(?:[eE][+-]?[0-9]+)?|true|false|null|[\[\]{},:])", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(3));
        public static string Format(string text, bool pretty)
        {
            var b = new StringBuilder();
            var stack = new Stack<char>();
            char state = 'v';
            int i = 0;
            while (i < text.Length)
            {
                var m = Token.Match(text, i);
                if (!m.Success)
                    throw Invalid(i);
                i += m.Length;
                string t = m.Value;
                char c = t[0];
                if (char.IsWhiteSpace(c))
                    continue;
                bool close = c == '}' || c == ']';
                if (close)
                {
                    if (stack.Count == 0 || stack.Peek() != (c == '}' ? '{' : '[') || !(state == 'd' || state == 'o' || state == 'a'))
                        throw Invalid(m.Index);
                    stack.Pop();
                    if (pretty && state == 'd')
                        Break(b, stack.Count);
                    b.Append(c);
                    state = 'd';
                    continue;
                }

                if (pretty && (state == 'o' || state == 'a' || state == 'k' || state == 'i'))
                    Break(b, stack.Count);
                if (state == 'k' || state == 'o')
                {
                    if (c != '"')
                        throw Invalid(m.Index);
                    state = ':';
                }
                else if (state == ':')
                {
                    if (c != ':')
                        throw Invalid(m.Index);
                    state = 'v';
                }
                else if (state == 'd')
                {
                    if (c != ',' || stack.Count == 0)
                        throw Invalid(m.Index);
                    state = stack.Peek() == '{' ? 'k' : 'i';
                }
                else if (c == '{' || c == '[')
                {
                    stack.Push(c);
                    state = c == '{' ? 'o' : 'a';
                    if (stack.Count > 512)
                        throw new FormatException(Ui.Text["Transform.Depth"]);
                }
                else
                {
                    if (c == ',' || c == ':')
                        throw Invalid(m.Index);
                    state = 'd';
                }

                b.Append(t);
                if (pretty && c == ':')
                    b.Append(' ');
            }

            if (stack.Count != 0 || state != 'd')
                throw Invalid(i);
            return b.ToString();
        }

        static Exception Invalid(int at) => new FormatException(Ui.Text.Format("Transform.Invalid", at + 1));
        static void Break(StringBuilder b, int level)
        {
            b.AppendLine();
            b.Append(' ', level * 2);
        }
    }
}
