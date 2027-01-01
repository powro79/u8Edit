using EditorIntegration;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using ICSharpCode.AvalonEdit.Document;

namespace U8Edit
{
    internal static class CharacterInfo
    {
        sealed class Entry
        {
            internal int First, Last;
            internal string Name;
        }
        static readonly Lazy<List<Entry>> entries = new Lazy<List<Entry>>(Load);

        // Embedded Unicode 17 DerivedName ranges plus NameAliases control names.
        static List<Entry> Load()
        {
            var result = new List<Entry>();
            using (var stream = EmbeddedFiles.Open("assets/unicode-names.gz"))
            using (var gzip = new GZipStream(stream, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    var fields = line.Split(';');
                    string[] bounds = fields[0].Split(new[] { ".." }, StringSplitOptions.None);
                    result.Add(new Entry { First = Convert.ToInt32(bounds[0], 16),
                        Last = Convert.ToInt32(bounds[bounds.Length - 1], 16), Name = fields[1] });
                }
            }
            return result;
        }

        static int Value(string character) => character.Length == 2 ? char.ConvertToUtf32(character, 0) : character[0];
        internal static string CodePoint(string character) => "U+" + Value(character).ToString("X4");

        internal static string Name(string character)
        {
            int value = Value(character);
            if (character.Length == 1 && char.IsSurrogate(character[0]))
                return Ui.Text["Character.Surrogate"];
            var data = entries.Value;
            int low = 0, high = data.Count - 1;
            while (low <= high)
            {
                int mid = low + (high - low) / 2;
                var entry = data[mid];
                if (value < entry.First) high = mid - 1;
                else if (value > entry.Last) low = mid + 1;
                else return entry.Name.Replace("*", value.ToString("X4"));
            }
            return Ui.Text["Character.NoName"] + " (" + CharUnicodeInfo.GetUnicodeCategory(character, 0) + ")";
        }

        internal static string At(TextDocument doc, int offset)
        {
            char ch = doc.GetCharAt(offset);
            if (char.IsLowSurrogate(ch) && offset > 0 && char.IsHighSurrogate(doc.GetCharAt(offset - 1))) offset--;
            int length = char.IsHighSurrogate(doc.GetCharAt(offset)) && offset + 1 < doc.TextLength &&
                         char.IsLowSurrogate(doc.GetCharAt(offset + 1)) ? 2 : 1;
            return doc.GetText(offset, length);
        }

        internal static string Describe(TextDocument doc, int offset, TextFormat format)
        {
            if (offset >= doc.TextLength) return Ui.Text["Character.End"];
            string character = At(doc, offset);
            string bytes;
            try { bytes = BitConverter.ToString(format.Encoding.GetBytes(character)).Replace('-', ' '); }
            catch (EncoderFallbackException) { bytes = Ui.Text["Character.Unsupported"]; }
            return Name(character) + "\n" + CodePoint(character) +
                   "\n\n" + Ui.Text["Character.Bytes"] + " (" + format.Encoding.WebName.ToUpperInvariant() + ")\n" + bytes;
        }
    }
}
