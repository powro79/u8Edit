using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using ICSharpCode.AvalonEdit.Folding;

namespace U8Edit
{
    internal sealed class Heading
    {
        public int Line, Level, Start, LineStart;
        public string Title;
        public override string ToString() => new string (' ', (Level - 1) * 2) + Title + "  ·  " + Line;
    }

    internal sealed class Outline
    {
        public readonly List<Heading> Headings = new List<Heading>();
        public readonly List<NewFolding> Folds = new List<NewFolding>();
        static readonly Regex Header = new Regex(@"^ {0,3}(#{1,6})(?:[ \t]+(.*)|$)$");
        static readonly Regex Fence = new Regex(@"^ {0,3}(\x60{3,}|~{3,})(.*)$");
        public static Outline Parse(string text, bool markdown, CancellationToken cancel)
        {
            var result = new Outline();
            var stack = new Stack<Tuple<char, int, int>>();
            char fence = '\0';
            int fenceLength = 0, previousStart = 0;
            string previous = null;
            for (int start = 0, line = 1; start < text.Length; line++)
            {
                cancel.ThrowIfCancellationRequested();
                int end = start;
                while (end < text.Length && text[end] != '\r' && text[end] != '\n')
                    end++;
                if (markdown)
                {
                    string value = text.Substring(start, end - start);
                    var f = Fence.Match(value);
                    if (f.Success && (fence == '\0' || f.Groups[1].Value[0] == fence && f.Groups[1].Length >= fenceLength && f.Groups[2].Value.Trim().Length == 0))
                    {
                        if (fence == '\0')
                        {
                            fence = f.Groups[1].Value[0];
                            fenceLength = f.Groups[1].Length;
                        }
                        else
                            fence = '\0';
                        previous = null;
                    }
                    else if (fence == '\0')
                    {
                        var h = Header.Match(value);
                        string trim = value.Trim();
                        if (h.Success)
                            result.Headings.Add(new Heading { Line = line, Level = h.Groups[1].Length, LineStart = start, Start = end, Title = Regex.Replace(h.Groups[2].Value, @"(?:^|[ \t]+)#+[ \t]*$", "").Trim() });
                        else if (!string.IsNullOrWhiteSpace(previous) && trim.Length > 0 && (trim.All(c => c == '=') || trim.All(c => c == '-')))
                            result.Headings.Add(new Heading { Line = line - 1, Level = trim[0] == '=' ? 1 : 2, LineStart = previousStart, Start = end, Title = previous.Trim() });
                        previous = h.Success ? null : value;
                    }
                }
                else
                {
                    char quote = '\0';
                    bool escape = false;
                    for (int i = start; i < end; i++)
                    {
                        char c = text[i];
                        if (quote != '\0')
                        {
                            if (escape)
                                escape = false;
                            else if (c == '\\')
                                escape = true;
                            else if (c == quote)
                                quote = '\0';
                            continue;
                        }

                        if (c == '"' || c == '\'')
                        {
                            quote = c;
                            continue;
                        }

                        if (c == '/' && i + 1 < end && text[i + 1] == '/')
                            break;
                        if (c == '{' || c == '[')
                            stack.Push(Tuple.Create(c, i, line));
                        else if ((c == '}' || c == ']') && stack.Count > 0 && stack.Peek().Item1 == (c == '}' ? '{' : '['))
                        {
                            var open = stack.Pop();
                            if (open.Item3 != line)
                                result.Folds.Add(new NewFolding(open.Item2 + 1, i + 1));
                        }
                    }
                }

                previousStart = start;
                start = end;
                if (start < text.Length && text[start++] == '\r' && start < text.Length && text[start] == '\n')
                    start++;
            }

            if (markdown)
            {
                var parents = new Stack<Heading>();
                foreach (var h in result.Headings)
                {
                    int boundary = BeforeNewlines(text, h.LineStart);
                    while (parents.Count > 0 && parents.Peek().Level >= h.Level)
                        AddFold(result, parents.Pop(), boundary);
                    parents.Push(h);
                }

                int end = BeforeNewlines(text, text.Length);
                while (parents.Count > 0)
                    AddFold(result, parents.Pop(), end);
            }

            result.Folds.Sort((a, b) => a.StartOffset.CompareTo(b.StartOffset));
            return result;
        }

        static int BeforeNewlines(string text, int p)
        {
            while (p > 0 && (text[p - 1] == '\r' || text[p - 1] == '\n'))
                p--;
            return p;
        }

        static void AddFold(Outline outline, Heading heading, int end)
        {
            if (end > heading.Start)
                outline.Folds.Add(new NewFolding(heading.Start, end));
        }
    }
}
