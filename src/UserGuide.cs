using System.IO;
using System.Text;

namespace EditorIntegration
{
    // The UTF-8 guide in the repository also ships in the portable executable.
    internal sealed class UserGuide
    {
        internal readonly string Title;
        internal readonly string Body;

        internal UserGuide(UiLocale language)
        {
            var assembly = typeof(UserGuide).Assembly;
            using (var stream = assembly.GetManifestResourceStream("help/" + language.Tag + ".md")
                             ?? assembly.GetManifestResourceStream("help/" + UiLocale.Reference.Tag + ".md"))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                string heading = reader.ReadLine();
                if (heading == null || !heading.StartsWith("# ", System.StringComparison.Ordinal))
                    throw new InvalidDataException(language.Tag);
                Title = heading.Substring(2);
                Body = reader.ReadToEnd().Trim().Replace("\r\n", "\n").Replace("\n", System.Environment.NewLine);
            }
        }
    }
}
