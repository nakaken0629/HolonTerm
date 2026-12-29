using HolonTerm.Core;
using UnityEngine;

namespace HolonTerm
{
    static class Palette
    {
        public static readonly Color32 Foreground = new Color32(190, 245, 255, 255);
        public static readonly Color32 Background = new Color32(6, 12, 24, 225);
        public static readonly Color32 Selection = new Color32(60, 95, 190, 255);
        public static readonly Color32 Accent = new Color32(0, 240, 255, 255);

        static readonly uint[] Ansi =
        {
            0x1b2233, 0xff3b6b, 0x3dffa0, 0xffd84a, 0x3a8cff, 0xd65cff, 0x22e4ff, 0xc8d6e5,
            0x5a6680, 0xff6f91, 0x7dffc0, 0xffe680, 0x75adff, 0xe691ff, 0x7df0ff, 0xffffff
        };

        public static Color32 Resolve(int color, Color32 fallback)
        {
            if (color == Style.Default) return fallback;
            if ((color & Style.RgbFlag) != 0) return Rgb((uint)color);
            if (color < 16) return Rgb(Ansi[color]);
            if (color < 232)
            {
                int i = color - 16;
                return new Color32(Level(i / 36), Level(i / 6 % 6), Level(i % 6), 255);
            }
            byte g = (byte)(8 + (color - 232) * 10);
            return new Color32(g, g, g, 255);
        }

        static byte Level(int v) => (byte)(v == 0 ? 0 : 55 + v * 40);
        static Color32 Rgb(uint c) => new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);
    }
}
