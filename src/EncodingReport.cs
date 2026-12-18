using System.Collections.Generic;
using System.Text;
using ICSharpCode.AvalonEdit.Document;

namespace U8Edit
{
    internal sealed class EncodingReport
    {
        public int Count { get; private set; }
        public readonly List<int> Offsets = new List<int>();

        // Only the scanner's encoder uses replacements. The save encoding
        // keeps its exception fallback, and no bytes reach the file.
        public static EncodingReport Scan(ITextSource source, TextFormat format)
        {
            var report = new EncodingReport();
            var fallback = new ReportingFallback(report);
            var encoder = format.Encoding.GetEncoder();
            encoder.Fallback = fallback;
            var chars = new char[16384];
            var bytes = new byte[format.Encoding.GetMaxByteCount(chars.Length)];
            using (var reader = source.CreateReader())
            {
                int n;
                do
                {
                    n = reader.Read(chars, 0, chars.Length);
                    encoder.GetBytes(chars, 0, n, bytes, 0, n == 0);
                    fallback.Start += n;
                }
                while (n > 0);
            }
            return report;
        }

        sealed class ReportingFallback : EncoderFallback
        {
            readonly EncodingReport report;
            public int Start;
            public ReportingFallback(EncodingReport report) { this.report = report; }
            public override int MaxCharCount => ReplacementFallback.MaxCharCount;
            public override EncoderFallbackBuffer CreateFallbackBuffer() => new Buffer(this);

            void Record(int index)
            {
                report.Count++;
                if (report.Offsets.Count < 2000)
                    report.Offsets.Add(Start + index);
            }

            sealed class Buffer : EncoderFallbackBuffer
            {
                readonly ReportingFallback owner;
                // Some encoders (GB18030) stop at an empty fallback. Supply a
                // placeholder so the encoder continues through the whole buffer.
                readonly EncoderFallbackBuffer replacement = ReplacementFallback.CreateFallbackBuffer();
                public Buffer(ReportingFallback owner) { this.owner = owner; }

                public override bool Fallback(char high, char low, int index)
                {
                    owner.Record(index);
                    return replacement.Fallback(high, low, index);
                }

                public override bool Fallback(char ch, int index)
                {
                    owner.Record(index);
                    return replacement.Fallback(ch, index);
                }

                public override char GetNextChar() => replacement.GetNextChar();
                public override bool MovePrevious() => replacement.MovePrevious();
                public override int Remaining => replacement.Remaining;
            }
        }
    }
}
