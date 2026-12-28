using System;

namespace Holoterm.Core
{
    [Flags]
    public enum CellFlags : byte { None = 0, Bold = 1, Underline = 2, Inverse = 4 }

    /// <summary>色は -1 が既定色、0-255 がパレット、RgbFlag 付きが 24bit 色。</summary>
    public struct Style
    {
        public const int Default = -1;
        public const int RgbFlag = 1 << 24;
        public int Fg, Bg;
        public CellFlags Flags;
        public static Style Plain => new Style { Fg = Default, Bg = Default };
    }

    public struct Cell
    {
        public const int Continuation = 0; // 全角文字の右半分
        public int Ch;
        public Style Style;
    }

    public sealed class Screen
    {
        public int Cols { get; }
        public int Rows { get; }
        Cell[][] lines;

        public Screen(int cols, int rows)
        {
            Cols = cols;
            Rows = rows;
            lines = new Cell[rows][];
            for (int y = 0; y < rows; y++) lines[y] = NewLine(Style.Plain);
        }

        public Cell this[int x, int y]
        {
            get => lines[y][x];
            set => lines[y][x] = value;
        }

        Cell[] NewLine(Style style)
        {
            var line = new Cell[Cols];
            Fill(line, 0, Cols, style);
            return line;
        }

        static Cell Blank(Style s) => new Cell { Ch = ' ', Style = new Style { Fg = Style.Default, Bg = s.Bg } };

        static void Fill(Cell[] line, int from, int to, Style s)
        {
            for (int x = from; x < to; x++) line[x] = Blank(s);
        }

        public void Erase(int y, int from, int to, Style s) =>
            Fill(lines[y], Math.Max(0, from), Math.Min(Cols, to), s);

        /// <summary>[top, bottom] を n 行ずらす。正で上へ、負で下へ。</summary>
        public void Scroll(int top, int bottom, int n, Style s)
        {
            int height = bottom - top + 1;
            n = Math.Max(-height, Math.Min(height, n));
            for (; n > 0; n--)
            {
                Array.Copy(lines, top + 1, lines, top, height - 1);
                lines[bottom] = NewLine(s);
            }
            for (; n < 0; n++)
            {
                Array.Copy(lines, top, lines, top + 1, height - 1);
                lines[top] = NewLine(s);
            }
        }

        /// <summary>正で挿入、負で削除。</summary>
        public void ShiftChars(int y, int x, int n, Style s)
        {
            var line = lines[y];
            int count = Math.Min(Math.Abs(n), Cols - x);
            if (n > 0)
            {
                Array.Copy(line, x, line, x + count, Cols - x - count);
                Fill(line, x, x + count, s);
            }
            else
            {
                Array.Copy(line, x + count, line, x, Cols - x - count);
                Fill(line, Cols - count, Cols, s);
            }
        }

        public string LineText(int y)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var c in lines[y])
                if (c.Ch != Cell.Continuation) sb.Append(char.ConvertFromUtf32(c.Ch));
            return sb.ToString().TrimEnd();
        }
    }
}
