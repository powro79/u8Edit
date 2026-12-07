using System;

namespace EditorIntegration
{
    internal sealed class Palette
    {
        internal readonly string Group, Name;
        internal readonly int Paper, Ink, Rail, RailInk, Selection, SelectionInk, Accent;
        internal int Muted { get { return Blend(Paper, Ink, 74); } }
        internal int Surface { get { return Blend(Paper, Rail, 45); } }
        internal int Tabs { get { return Blend(Paper, Rail, 65); } }
        internal int Outline { get { return Blend(Paper, Ink, 35); } }
        internal bool Dark { get { return ((Paper >> 16) * 299 + ((Paper >> 8) & 255) * 587 + (Paper & 255) * 114) < 128000; } }

        private Palette(string group, string name, int paper, int ink, int rail, int railInk,
                        int selection, int selectionInk, int accent)
        {
            Group = group;
            Name = name;
            Paper = paper;
            Ink = ink;
            Rail = rail;
            RailInk = railInk;
            Selection = selection;
            SelectionInk = selectionInk;
            Accent = accent;
        }

        internal static int Blend(int from, int to, int percent)
        {
            int value = 0;
            for (int shift = 0; shift <= 16; shift += 8)
            {
                int a = (from >> shift) & 255, b = (to >> shift) & 255;
                value |= ((a * (100 - percent) + b * percent) / 100) << shift;
            }
            return value;
        }

        internal static readonly Palette[] All = {
            new Palette("Classic", "Black & White", 0xFCFCFC, 0x24242C, 0xEEEEEE, 0x24242C, 0xDCDCDC, 0x24242C, 0x252525),
            new Palette("Classic", "DOS Blue", 0x0000AA, 0xFFFFFF, 0x00AAAA, 0x000000, 0xFFFF55, 0x000000, 0xFFFF55),
            new Palette("Classic", "Green Phosphor", 0x000000, 0x55FF55, 0x000000, 0x55FF55, 0x55FF55, 0x000000, 0x55FF55),
            new Palette("Classic", "Sepia", 0xF5E9D1, 0x493322, 0xE9D6B2, 0x24242C, 0xDEC499, 0x24242C, 0x805735),
            new Palette("Classic", "Midnight", 0x151C30, 0xF3F6FC, 0x283451, 0xF3F6FC, 0xAFC9FF, 0x24242C, 0xA9C6FD),
            new Palette("Seasons", "Spring", 0xF8FAF0, 0x24242C, 0xE6F0D8, 0x24242C, 0xF3D0DF, 0x24242C, 0xAF4F71),
            new Palette("Seasons", "Summer", 0xFFF7DC, 0x24242C, 0xFFE5A8, 0x24242C, 0xC6E6FA, 0x24242C, 0xA75019),
            new Palette("Seasons", "Autumn", 0xFBEEE2, 0x24242C, 0xEDC9AE, 0x24242C, 0xEBC68C, 0x24242C, 0x974E27),
            new Palette("Seasons", "Winter", 0xF1F8FD, 0x24242C, 0xD8EBFA, 0x24242C, 0xC5DDF4, 0x24242C, 0x3E628E),
            new Palette("Holidays", "Christmas", 0x172F28, 0xF3F6FC, 0x2B4B3B, 0xF3F6FC, 0xF1D9A6, 0x24242C, 0xFFAB9C),
            new Palette("Holidays", "Saint Valentine", 0xFDF0F4, 0x24242C, 0xF6D6E4, 0x24242C, 0xF2BCD0, 0x24242C, 0xA84165),
            new Palette("Holidays", "Easter", 0xFCF7EB, 0x24242C, 0xEEE0F6, 0x24242C, 0xD8EBC4, 0x24242C, 0x76518D),
            new Palette("Holidays", "Halloween", 0x221A31, 0xF3F6FC, 0x382744, 0xF3F6FC, 0xF6B36F, 0x24242C, 0xFFA353),
            new Palette("Holidays", "New Year", 0x19223B, 0xF3F6FC, 0x2B3B59, 0xF3F6FC, 0xF0D8A7, 0x24242C, 0xFFD783),
            new Palette("Places", "City", 0x272D3B, 0xF3F6FC, 0x384354, 0xF3F6FC, 0xB6D7EE, 0x24242C, 0x8DD8F4),
            new Palette("Places", "Countryside", 0xF5F6E8, 0x24242C, 0xE2ECD3, 0x24242C, 0xDEE8B2, 0x24242C, 0x52743E),
            new Palette("Places", "Mountain", 0xEDF3F7, 0x24242C, 0xD9E5EC, 0x24242C, 0xB9D2E0, 0x24242C, 0x456678),
            new Palette("Places", "Sea", 0xEAF6F5, 0x24242C, 0xCFEAE7, 0x24242C, 0xB8E0DF, 0x24242C, 0x236B72),
            new Palette("Places", "Forest", 0x1C3027, 0xF3F6FC, 0x304C3C, 0xF3F6FC, 0xD2E9AD, 0x24242C, 0xBBDC94),
            new Palette("Places", "Desert", 0xF9EDDB, 0x24242C, 0xEFD8B8, 0x24242C, 0xEAC5A2, 0x24242C, 0x97502F),
            new Palette("Elements", "Fire", 0x302019, 0xF3F6FC, 0x503228, 0xF3F6FC, 0xFFCA90, 0x24242C, 0xFFB47B),
            new Palette("Elements", "Water", 0xEAF6FE, 0x24242C, 0xD1EAFB, 0x24242C, 0xBEE4F5, 0x24242C, 0x2A668D),
            new Palette("Elements", "Earth", 0xF3E9D9, 0x24242C, 0xE4D2B9, 0x24242C, 0xD9C1A3, 0x24242C, 0x745239),
            new Palette("Elements", "Air", 0xF2F6FB, 0x24242C, 0xE0EAF5, 0x24242C, 0xD5E4F6, 0x24242C, 0x4C6491),
        };

        internal static Palette Find(string name)
        {
            return Array.Find(All, p => p.Name == name);
        }
    }
}
