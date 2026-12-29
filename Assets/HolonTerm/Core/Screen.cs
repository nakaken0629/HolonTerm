using System;
using System.Collections.Generic;

namespace HolonTerm.Core
{
    [Flags]
    public enum CellFlags : byte { None = 0, Bold = 1, Underline = 2, Inverse = 4, Wrapped = 8 } // Wrapped: the line continues on the next one after this character

    /// <summary>Color: -1 is the default, 0-255 the palette, and RgbFlag marks 24-bit color.</summary>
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
        public const int Continuation = 0; // right half of a wide character
        public int Ch;
        public Style Style;
    }

    public sealed class Screen
    {
        public int Cols { get; private set; }
        public int Rows { get; private set; }
        Cell[][] lines;

        public Screen(int cols, int rows)
        {
            Cols = cols;
            Rows = rows;
            lines = new Cell[rows][];
            for (int y = 0; y < rows; y++) lines[y] = NewLine(Style.Plain);
        }

        /// <summary>Takes a line before it is pushed off the screen.</summary>
        public Cell[] Line(int y) => lines[y];

        /// <summary>
        /// Drops the first drop lines, puts prepend on top, then cuts or pads with blank lines to rows lines.
        /// Line contents are kept when the width shrinks, so they come back when it grows again.
        /// </summary>
        public void Resize(int cols, int rows, int drop, IList<Cell[]> prepend)
        {
            var next = new List<Cell[]>(prepend);
            for (int y = drop; y < Rows; y++) next.Add(lines[y]);
            Cols = cols;
            Rows = rows;
            lines = new Cell[rows][];
            for (int y = 0; y < rows; y++)
                lines[y] = y < next.Count ? Widen(next[y], cols) : NewLine(Style.Plain);
        }

        static Cell[] Widen(Cell[] line, int cols)
        {
            int old = line.Length;
            if (old >= cols) return line;
            Array.Resize(ref line, cols);
            Fill(line, old, cols, Style.Plain);
            return line;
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
            Fill(lines[y], Math.Max(0, from), to >= Cols ? lines[y].Length : to, s);

        /// <summary>Shifts [top, bottom] by n lines. Positive is up, negative is down.</summary>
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

        /// <summary>Positive inserts, negative deletes.</summary>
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
            for (int x = 0; x < Cols; x++)
                if (lines[y][x].Ch != Cell.Continuation) sb.Append(char.ConvertFromUtf32(lines[y][x].Ch));
            return sb.ToString().TrimEnd();
        }
    }
}
