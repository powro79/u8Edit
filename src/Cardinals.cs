using System;

namespace EditorIntegration
{
    // CLDR 49 cardinal categories for nonnegative integer counts (no compact notation).
    // Only the rule identifier belongs in locales.xml. Do not select by UI culture or LCID.
    internal static class Cardinals
    {
        internal static string Category(string rule, long count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            long last = count % 10, pair = count % 100;
            bool few = last >= 2 && last <= 4 && (pair < 12 || pair > 14);
            bool million = count > 0 && count % 1000000 == 0;
            switch (rule)
            {
                case "other": return "other";
                case "one": return count == 1 ? "one" : "other";
                case "zeroOne": return count <= 1 ? "one" : "other";
                case "oneMillion": return million ? "many" : count == 1 ? "one" : "other";
                case "zeroOneMillion": return million ? "many" : count <= 1 ? "one" : "other";
                case "arabic":
                    if (count == 0) return "zero";
                    if (count == 1) return "one";
                    if (count == 2) return "two";
                    if (pair >= 3 && pair <= 10) return "few";
                    return pair >= 11 ? "many" : "other";
                case "czech":
                    if (count == 1) return "one";
                    return count >= 2 && count <= 4 ? "few" : "other";
                case "irish":
                    if (count == 1) return "one";
                    if (count == 2) return "two";
                    if (count >= 3 && count <= 6) return "few";
                    return count >= 7 && count <= 10 ? "many" : "other";
                case "croatian":
                case "eastSlavic":
                    if (last == 1 && pair != 11) return "one";
                    if (few) return "few";
                    return rule == "croatian" ? "other" : "many";
                case "lithuanian":
                    if (pair >= 11 && pair <= 19) return "other";
                    return last == 1 ? "one" : last >= 2 ? "few" : "other";
                case "latvian":
                    if (last == 0 || (pair >= 11 && pair <= 19)) return "zero";
                    return last == 1 ? "one" : "other";
                case "maltese":
                    if (count == 1) return "one";
                    if (count == 2) return "two";
                    if (count == 0 || (pair >= 3 && pair <= 10)) return "few";
                    return pair >= 11 && pair <= 19 ? "many" : "other";
                case "polish": return count == 1 ? "one" : few ? "few" : "many";
                case "romanian":
                    if (count == 1) return "one";
                    return count == 0 || (pair >= 1 && pair <= 19) ? "few" : "other";
                case "slovenian":
                    if (pair == 1) return "one";
                    if (pair == 2) return "two";
                    return pair == 3 || pair == 4 ? "few" : "other";
                case "tagalog": return last == 4 || last == 6 || last == 9 ? "other" : "one";
                default: throw new InvalidOperationException("Unknown plural rule: " + rule);
            }
        }
    }
}
