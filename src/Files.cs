using EditorIntegration;
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;

namespace U8Edit
{
    internal sealed class TextFormat
    {
        public readonly Encoding Encoding;
        public readonly bool Bom;
        public TextFormat(Encoding encoding, bool bom = false)
        {
            Encoding = (Encoding)encoding.Clone();
            Encoding.DecoderFallback = DecoderFallback.ExceptionFallback;
            Encoding.EncoderFallback = EncoderFallback.ExceptionFallback;
            Bom = bom;
        }

        public string Name => Encoding.WebName.ToUpperInvariant() + (Bom ? " BOM" : "");
        public byte[] Prefix => Bom ? Encoding.GetPreamble() : new byte[0];
        public static TextFormat Utf8 => new TextFormat(new UTF8Encoding(true, true));
        public static TextFormat[] Choices => new[]
        {
            Utf8,
            new TextFormat(new UTF8Encoding(true), true),
            new TextFormat(Encoding.Unicode, true),
            new TextFormat(Encoding.BigEndianUnicode, true),
            new TextFormat(Encoding.Unicode),
            new TextFormat(Encoding.BigEndianUnicode),
            new TextFormat(Encoding.UTF32, true),
            new TextFormat(new UTF32Encoding(true, true), true),
            new TextFormat(Encoding.ASCII),
            new TextFormat(Encoding.Default),
            new TextFormat(Encoding.GetEncoding(1252)),
            new TextFormat(Encoding.GetEncoding(28591)),
            new TextFormat(Encoding.GetEncoding(932))
        };

        public override string ToString() => Name;
    }

    internal struct Endings
    {
        public int Windows, Unix, Mac;
        public static Endings Count(string text)
        {
            var result = new Endings();
            for (int i = 0; i < text.Length; i++)
                if (text[i] == '\r')
                {
                    if (i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        result.Windows++;
                        i++;
                    }
                    else
                        result.Mac++;
                }
                else if (text[i] == '\n')
                    result.Unix++;
            return result;
        }

        public void Add(Endings v, int sign)
        {
            Windows += sign * v.Windows;
            Unix += sign * v.Unix;
            Mac += sign * v.Mac;
        }

        public string Preferred => Windows >= Unix && Windows >= Mac ? "\r\n" : Unix >= Mac ? "\n" : "\r";
        public string Label => (Windows > 0 ? 1 : 0) + (Unix > 0 ? 1 : 0) + (Mac > 0 ? 1 : 0) > 1
            ? Ui.Text["Ending.Mixed"] : Windows > 0 ? "CRLF" : Unix > 0 ? "LF" : Mac > 0 ? "CR" : null;

        // A single line has no terminator yet. Show the format used for the next Enter.
        public string StatusLabel(string newline) => Label ?? (newline == "\n" ? "LF" : newline == "\r" ? "CR" : "CRLF");
    }

    internal sealed class DiskFile
    {
        public string Text;
        public TextFormat Format;
        public Endings Endings;
        public DateTime Modified;
        public long Length;
        public byte[] Hash;
        public bool ReadOnly;
        public static byte[] HashFile(string path)
        {
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var sha = SHA256.Create())
                return sha.ComputeHash(file);
        }

        // Verify the previous byte prefix before accepting an append. A rotated or
        // rewritten log takes the normal reload path. Only the new text is allocated.
        public static DiskFile ReadAppend(string path, DiskFile previous)
        {
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var prefix = SHA256.Create())
            using (var complete = SHA256.Create())
            {
                var modified = File.GetLastWriteTimeUtc(path);
                long length = file.Length;
                if (length <= previous.Length || length - previous.Length > int.MaxValue)
                    return null;
                var buffer = new byte[65536];
                for (long left = previous.Length; left > 0;)
                {
                    int n = file.Read(buffer, 0, (int)Math.Min(left, buffer.Length));
                    if (n == 0)
                        return null;
                    prefix.TransformBlock(buffer, 0, n, null, 0);
                    complete.TransformBlock(buffer, 0, n, null, 0);
                    left -= n;
                }

                prefix.TransformFinalBlock(buffer, 0, 0);
                if (!prefix.Hash.SequenceEqual(previous.Hash))
                    return null;
                var suffix = new byte[(int)(length - previous.Length)];
                int offset = 0;
                while (offset < suffix.Length)
                {
                    int n = file.Read(suffix, offset, suffix.Length - offset);
                    if (n == 0)
                        return null;
                    offset += n;
                }

                // A first write after opening or truncating an empty log can establish
                // its encoding. Reload so the BOM is consumed and the editor adopts it.
                if (previous.Length == 0 && DetectBom(suffix) != null)
                    return null;

                complete.TransformBlock(suffix, 0, suffix.Length, null, 0);
                complete.TransformFinalBlock(buffer, 0, 0);
                return new DiskFile
                {
                    Text = previous.Format.Encoding.GetString(suffix),
                    Format = previous.Format,
                    Length = length,
                    Modified = modified,
                    Hash = complete.Hash,
                    ReadOnly = (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0
                };
            }
        }

        public static DiskFile Read(string path, TextFormat chosen = null)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                var modified = File.GetLastWriteTimeUtc(path);
                if (stream.Length > int.MaxValue)
                    throw new IOException(Ui.Text["File.Max"]);
                byte[] bytes = new byte[(int)stream.Length];
                int pos = 0;
                while (pos < bytes.Length)
                {
                    int n = stream.Read(bytes, pos, bytes.Length - pos);
                    if (n == 0)
                        throw new EndOfStreamException();
                    pos += n;
                }

                int skip = 0;
                var format = chosen ?? Detect(bytes);
                var prefix = format.Encoding.GetPreamble();
                if (prefix.Length > 0 && Starts(bytes, prefix))
                {
                    skip = prefix.Length;
                    format = new TextFormat(format.Encoding, true);
                }
                else if (format.Bom)
                    format = new TextFormat(format.Encoding);
                string text = format.Encoding.GetString(bytes, skip, bytes.Length - skip);
                using (var hash = SHA256.Create())
                    return new DiskFile
                    {
                        Text = text,
                        Format = format,
                        Endings = Endings.Count(text),
                        Modified = modified,
                        Length = bytes.Length,
                        Hash = hash.ComputeHash(bytes),
                        ReadOnly = (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0
                    };
            }
        }

        static bool Starts(byte[] bytes, byte[] prefix) => bytes.Length >= prefix.Length && prefix.SequenceEqual(bytes.Take(prefix.Length));
        static Encoding DetectBom(byte[] bytes)
        {
            foreach (var e in new Encoding[]
            {
                new UTF32Encoding(true, true),
                Encoding.UTF32,
                Encoding.UTF8,
                Encoding.BigEndianUnicode,
                Encoding.Unicode
            })
                if (Starts(bytes, e.GetPreamble()))
                    return e;
            return null;
        }

        static TextFormat Detect(byte[] bytes)
        {
            var bom = DetectBom(bytes);
            if (bom != null)
                return new TextFormat(bom, true);
            int sample = Math.Min(4096, bytes.Length) / 2, even = 0, odd = 0;
            for (int i = 0; i < sample; i++)
            {
                if (bytes[2 * i] == 0)
                    even++;
                if (bytes[2 * i + 1] == 0)
                    odd++;
            }

            if (bytes.Length % 2 == 0 && sample >= 2)
            {
                if (odd > sample * .6 && even == 0)
                    return new TextFormat(Encoding.Unicode);
                if (even > sample * .6 && odd == 0)
                    return new TextFormat(Encoding.BigEndianUnicode);
            }

            var utf = TextFormat.Utf8;
            try
            {
                utf.Encoding.GetCharCount(bytes);
                return utf;
            }
            catch (DecoderFallbackException)
            {
                return new TextFormat(Encoding.Default);
            }
        }

        // Encode into a sibling first. A failed conversion or a changed destination leaves the original intact.
        public static DiskFile Save(string path, ICSharpCode.AvalonEdit.Document.ITextSource source, TextFormat format, byte[] expected)
        {
            string temp = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)), ".u8edit-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                byte[] digest;
                long length;
                using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                {
                    byte[] prefix = format.Prefix;
                    file.Write(prefix, 0, prefix.Length);
                    using (var reader = source.CreateReader())
                    {
                        char[] chars = new char[16384];
                        byte[] bytes = new byte[format.Encoding.GetMaxByteCount(chars.Length)];
                        var encoder = format.Encoding.GetEncoder();
                        int n;
                        do
                        {
                            n = reader.Read(chars, 0, chars.Length);
                            int count = encoder.GetBytes(chars, 0, n, bytes, 0, n == 0);
                            file.Write(bytes, 0, count);
                        }
                        while (n > 0);
                    }

                    file.Flush(true);
                    length = file.Length;
                    file.Position = 0;
                    using (var sha = SHA256.Create())
                        digest = sha.ComputeHash(file);
                }

                Commit(temp, path, expected);

                return new DiskFile
                {
                    Hash = digest,
                    Length = length,
                    Modified = File.GetLastWriteTimeUtc(path),
                    Format = format
                };
            }
            finally
            {
                if (File.Exists(temp))
                    File.Delete(temp);
            }
        }

        public static void Commit(string temp, string path, byte[] expected)
        {
            string id;
            using (var sha = SHA256.Create())
                id = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(path).ToUpperInvariant())));
            using (var mutex = new System.Threading.Mutex(false, @"Local\u8Edit-file-" + id))
            {
                try { mutex.WaitOne(); }
                catch (System.Threading.AbandonedMutexException) { }
                try
                {
                    if (expected == null) { File.Move(temp, path); return; }
                    using (var existing = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                    using (var sha = SHA256.Create())
                    {
                        if (!sha.ComputeHash(existing).SequenceEqual(expected))
                            throw new IOException(Ui.Text["File.Destination"]);
                        File.Replace(temp, path, null);
                    }
                }
                finally { mutex.ReleaseMutex(); }
            }
        }
    }
}
